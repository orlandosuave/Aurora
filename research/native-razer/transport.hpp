// SPDX-License-Identifier: GPL-2.0-or-later
#pragma once
#include "frame.hpp"
#include <chrono>
#include <memory>
#include <mutex>
#include <string>
#include <thread>

namespace native_razer {
struct Endpoint {
    unsigned vid, pid, interface_number, usage_page, usage;
    std::string path;
};

// Enumeration is read-only. Never select by VID/PID alone.
inline bool matches(const Endpoint& endpoint) {
    try {
        const auto device = lookup(endpoint.vid, endpoint.pid);
        return !endpoint.path.empty() && endpoint.interface_number == device.interface_number
            && endpoint.usage_page == 1 && endpoint.usage == 2;
    } catch (const std::invalid_argument&) { return false; }
}

inline Endpoint select(const std::vector<Endpoint>& endpoints, unsigned pid,
                       const std::string& requested_path = {}) {
    const Endpoint* match = nullptr;
    for (const auto& endpoint : endpoints) {
        if (!matches(endpoint) || endpoint.pid != pid ||
            (!requested_path.empty() && endpoint.path != requested_path)) continue;
        if (match) throw std::runtime_error("Ambiguous Razer HID selection");
        match = &endpoint;
    }
    if (!match) throw std::runtime_error("No matching Razer HID endpoint");
    return *match;
}

// Implementations must acquire exclusive hardware ownership before returning a
// transport. No real HID implementation is enabled by this research module.
class ExclusiveTransport {
public:
    virtual ~ExclusiveTransport() = default;
    virtual const Endpoint& endpoint() const noexcept = 0;
    virtual bool owns_device() const noexcept = 0;
    virtual int send_feature(const Report& report) = 0;
};

class FrameSession {
    std::unique_ptr<ExclusiveTransport> transport_;
    Endpoint endpoint_;
    std::mutex lock_;
    bool faulted_ = false;
public:
    explicit FrameSession(std::unique_ptr<ExclusiveTransport> transport)
        : transport_(std::move(transport)) {
        if (!transport_ || !transport_->owns_device() || !matches(transport_->endpoint()))
            throw std::runtime_error("Razer endpoint ownership or identity not established");
        endpoint_ = transport_->endpoint();
    }
    FrameSession(const FrameSession&) = delete;
    FrameSession& operator=(const FrameSession&) = delete;

    void update(const std::vector<Rgb>& colors) {
        const auto reports = encode(endpoint_.vid, endpoint_.pid, colors);
        std::lock_guard<std::mutex> lock(lock_);
        if (faulted_) throw std::runtime_error("Razer transport faulted; reopen required");
        try {
            for (const auto& report : reports) {
                if (!transport_->owns_device())
                    throw std::runtime_error("Razer device ownership lost");
                // Upstream SetLEDs paces every row and the final apply report.
                std::this_thread::sleep_for(std::chrono::milliseconds(1));
                if (!transport_->owns_device() ||
                    transport_->send_feature(report) != static_cast<int>(report.size()))
                    throw std::runtime_error("Razer feature report failed or was short");
            }
        } catch (...) {
            faulted_ = true;
            // Immediately release the transport after a write/ownership fault.
            transport_.reset();
            throw;
        }
    }
};
}
