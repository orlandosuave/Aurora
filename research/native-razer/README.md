# Experimental direct Razer hardware integration

Goal: remove the OpenRGB process and Razer Chroma service dependency for the
lab's BlackWidow Chroma and Naga Trinity, retaining Aurora's profile engine.
This is distinct from feature/managed-openrgb-engine, which still runs a server.

## Upstream
Official OpenRGB: https://gitlab.com/CalcProgrammer1/OpenRGB
Pinned inspected revision: 86938c51c4fded54c4dcb713f0a607dde1411364
Source: Controllers/RazerController/RazerController/RazerController.cpp and .h,
RazerDevices.cpp/.h and RazerControllerDetect.cpp.
Local research checkout: ~/lab/research/OpenRGB-upstream.
The protocol prototype is GPL-2.0-or-later, with upstream attribution and COPYING.
Aurora itself is MIT. Do not link or distribute the combined work until the
GPL compatibility/distribution model is reviewed; keep this experiment isolated.

## Confirmed physical devices (read-only Windows PnP inventory)
- BlackWidow Chroma: VID 1532, PID 0203, interface 2 per upstream detector,
  standard 6x22 matrix. Physical key mapping includes unused positions.
- Naga Trinity: VID 1532, PID 0067, interface 0 per upstream detector,
  extended 1x3 matrix: wheel, logo, numpad.
- Both upstream detector entries require usage page 1, usage 2.
- AlienFX remains unchanged.

## Implemented
Hardware-free C++ encoder for the two allowlisted USB IDs, producing volatile
custom lighting frame reports, apply-mode reports and checksums. No HID open,
USB write, firmware operation, service or production configuration is included.
Run from this directory:
    g++ -std=c++17 -Wall -Wextra -Werror frame_test.cpp -o /tmp/aurora-razer-frame-test
    /tmp/aurora-razer-frame-test

## Remaining gates
1. Compare generated packets byte-for-byte against a pinned upstream build.
2. Implement HIDAPI Windows enumeration, exact VID/PID/interface/usage matching
   and exclusive ownership. Ensure no competing OpenRGB or Razer process.
3. Port physical BlackWidow mapping and Naga zone mapping into an Aurora adapter.
4. Implement serialized writes, upstream pacing, error recovery and disposal.
5. Mock transport tests, then isolated Windows build and physical LED test with
   rollback. Keep current OpenRGB config and AlienFX untouched until success.
6. Verify hotplug, sleep/resume, reboot, FPS, color accuracy and macro keys.
7. License review, packaging and opt-in migration before deployment.
