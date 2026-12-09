# Hardware hardening checkpoint — 2026-12-08

Isolated from the active product CLI worktree at 7a7cd544. The native Razer
research commit 2b0fc28b is integrated only as a separate GPL research module.
No installed application, RGB configuration, or physical lighting was changed.

## Managed OpenRGB
- Retrieved the exact pinned headless submodule e9602e76a83630a6283ccbc4051cb733cece999a.
- Confirmed the candidate defines the documented loopback server, config,
  no-autoconnect and no-detect arguments, and SDK protocol 6 packet 40.
- Managed startup now defaults to --nodetect. This disables startup detection,
  not all future SDK rescans; this mode is still not approved for physical use.
- Check the Windows TCP listener owner PID and require a correctly framed SDK
  version response before marking the child ready. Reject concurrent startup
  and retain process ownership if termination fails.
- Windows .NET 10 standalone harness on Alienware: 20/20 assertions, including
  wrong PID, malformed magic, packet/device/length/version, split response,
  cancellation and invalid port. Compiles the exact two managed source files.
  Does not start the engine or compile the whole device manager.

## Direct Razer
- Matched the pinned official OpenRGB source report builders and the BlackWidow
  Chroma/Naga Trinity matrix and transaction ID definitions by inspection.
  This is not an independently compiled byte-for-byte upstream fixture test.
- Added strict VID/PID/interface/usage/path selection, ambiguity rejection,
  exclusive transport contract, serialized frames, 1ms pacing and fail-closed
  ownership/write handling. Transport is released on failure, reopen required.
- Debian g++ C++17 -Wall -Wextra -Werror -pthread: original frame tests pass;
  mock transport 30/30 assertions pass, including concurrency, short writes,
  ownership loss and exceptions. No physical HID access.
- There is no real HID transport yet. Keep GPL-derived code separate from the
  MIT application until distribution and IPC architecture are reviewed.

## Remaining release gates
Candidate audit is partial: the headless README explicitly lists downstream
cooling/SMBus features and controller changes. Build vetted source (no
precompiled third-party binary); review safe detector configuration and
prevent rescan in test mode; add job-object ownership, graceful shutdown,
crash recovery, full device-manager integration and engine lifecycle tests.
Implement and test native HID enumeration/exclusive handle, physical key
mapping, independent packet fixtures, IPC adapter and rollback. Hardware
compatibility, real-device validation, reboot/suspend/hotplug and packaging
are all outstanding. Do not enable managed mode or direct HID in production.
