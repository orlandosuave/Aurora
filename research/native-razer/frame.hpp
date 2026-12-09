// SPDX-License-Identifier: GPL-2.0-or-later
// Protocol implementation adapted from OpenRGB RazerController.cpp:
// Copyright Adam Honse (CalcProgrammer1), 2021.
// See README.md for exact upstream revision.
#pragma once
#include <array>
#include <cstdint>
#include <stdexcept>
#include <vector>
#include <algorithm>

namespace native_razer {
using Byte = std::uint8_t;
using Report = std::array<Byte,91>;
struct Rgb { Byte r,g,b; };
struct Device { unsigned rows, cols, interface_number; bool extended; };

inline Device lookup(unsigned vid, unsigned pid) {
    if (vid == 0x1532 && pid == 0x0203) return {6,22,2,false};
    if (vid == 0x1532 && pid == 0x0067) return {1,3,0,true};
    throw std::invalid_argument("Unsupported USB device");
}
inline Report report(Byte cls, Byte cmd, Byte size) {
    Report p{};
    p[2]=0x3f; p[6]=size; p[7]=cls; p[8]=cmd;
    return p;
}
inline Report checksum(Report p) {
    for (unsigned i=3;i<89;++i) p[89]^=p[i];
    return p;
}
// Full RGB matrix in physical row-major order, including unused slots.
// Caller is responsible for mapping Aurora keys to that matrix.
inline std::vector<Report> encode(unsigned vid, unsigned pid, const std::vector<Rgb>& colors) {
    const auto d=lookup(vid,pid);
    if (colors.size()!=d.rows*d.cols) throw std::invalid_argument("Wrong matrix size");
    std::vector<Report> out;
    for (unsigned row=0;row<d.rows;++row) {
        auto p=report(d.extended?0x0f:0x03,d.extended?0x03:0x0b,
                      static_cast<Byte>(d.cols*3+(d.extended?5:4)));
        unsigned pos;
        if (d.extended) { p[11]=static_cast<Byte>(row); p[13]=static_cast<Byte>(d.cols-1); pos=14; }
        else { p[9]=0xff; p[10]=static_cast<Byte>(row); p[12]=static_cast<Byte>(d.cols-1); pos=13; }
        for (unsigned col=0;col<d.cols;++col) {
            const auto c=colors[row*d.cols+col];
            p[pos++]=c.r; p[pos++]=c.g; p[pos++]=c.b;
        }
        out.push_back(checksum(p));
    }
    auto mode=report(d.extended?0x0f:0x03,d.extended?0x02:0x0a,d.extended?0x0c:0x02);
    if (d.extended) mode[11]=0x08;
    else mode[9]=0x05; // no persistent storage
    out.push_back(checksum(mode));
    return out;
}
}
