# Experimental Aurora-managed OpenRGB hardware engine

## Goal

One Aurora installation, no separately managed OpenRGB GUI. Aurora remains the
effects, profile, mapping and game integration owner; the OpenRGB SDK remains
the process boundary for a separate GPL hardware engine.

## Source and scope

The pinned `third-party/openrgb-headless` submodule is a third-party candidate,
not an Aurora-authored extraction or a vetted release. It removes Qt GUI,
plugins, tray, and platform GUI power-event listeners; it retains device
controllers, detectors, SDK, settings and profile code. It also has downstream
changes (including cooling SDK commands) that must be audited before adoption.
Do not deploy its binaries or enable hardware scanning yet.

Upstream: https://gitlab.com/CalcProgrammer1/OpenRGB
Candidate: https://github.com/hello-nexus/openrgb-headless
Source revision: e9602e76a83630a6283ccbc4051cb733cece999a

Aurora stays MIT; the separate engine retains GPL and third-party licenses.
Before binary redistribution, include all applicable notices and corresponding
source/build scripts for the exact distributed revision and any modifications.

## Integration implemented

- Existing OpenRGB provider and native backends stay unchanged by default.
- Opt-in `managed_engine` variable on the OpenRGB (RGB.NET) device.
- Expected executable: `AuroraDeviceManager/HardwareEngine/OpenRGB.exe`
  relative to the installed application's device-manager binary directory.
- Start child with explicit localhost SDK, isolated config and no autoconnect.
- Refuse to start if an OpenRGB process already exists or the port is occupied.
- Wait for TCP availability before initializing RGB.NET.
- Stop the owned child after provider shutdown or failed initialization.
- External OpenRGB mode remains the fallback.

## Build and validation gates (not yet completed)

1. Retrieve and review the pinned source:
   `git submodule update --init -- third-party/openrgb-headless`.
2. Review differences vs official OpenRGB, especially hardware writes,
   detection defaults, cooling changes, SDK and suspend/resume handling.
3. Build the separate Windows x64 engine from the pinned source with MSVC,
   qmake and jom (see its README); verify dependencies and Qt-free output.
4. Build Aurora and run hardware-free lifecycle tests, including SDK protocol
   readiness/ownership, timeouts, child exit, shutdown and restart.
5. Before enabling detection, configure an explicit safe hardware allowlist
   and avoid duplicate native backends. Verify no unrelated SMBus/firmware
   writes; test Razer and Alienware mappings individually.
6. Add crash-safe child ownership (Windows Job Object), graceful SDK drain
   and suspend/resume recovery. Prototype currently force-stops its own
   child; do not use on live hardware until these are addressed.
7. Measure CPU, RAM, startup, device coverage, frame rate and color latency
   against the original setup. Test reboot, sleep, hotplug and rollback.
8. Package vetted engine plus dependencies/source notices into Aurora
   installer and updater. Do not remove external mode.

TCP readiness is not proof of the SDK server's identity; the port preflight
is not atomic with child bind. Add an ownership/protocol check before release.
The current code does not supervise crashes between provider callbacks.
No live configuration, devices, services or installed software were changed.
