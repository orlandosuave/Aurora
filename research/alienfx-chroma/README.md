# AlienFX + Chroma evaluation (2026-12-09)

Goal: use Razer Chroma as effects source and an existing AlienRGB SDK as
Alienware output; avoid creating a duplicate effects engine. OpenRGB remains
an optional provider for other hardware. No production changes at this gate.

## Verified
- Actual Windows model: Alienware m15 R4. AlienFX Tools 9.6.201 is installed.
- Razer Chroma SDK registry version 3.40.0; service running. Full Chroma
  Studio/Synapse installation was not found in the inspected install locations.
- Aurora already has RazerSdkReader 1.5.0, a Chroma profile/layer, a 6x22
  keyboard grid and mouse/link mappings. Its version gate accepts SDK 3.12
  through 3.x. It already supports Chroma game input; Studio frame reception
  is not proven. The legacy LightFX device provider is already in Aurora.
- Chroma RGB Connect source reviewed at c2766b571338d95697db3a78ee76afae076d90e0
  (https://github.com/TheDouglife/chroma-rgb-connect). MIT bridge consumes
  RzChromaConnectAPI callbacks with five colors per update, NOT a full
  per-key keyboard frame. It is useful for zone sync, not evidence of
  per-key Chroma Studio parity.
- OpenRGB headless source build run 48228736273 completed successfully.

## Reuse dependencies
Pin T-Troll's MIT Alien Tools at 3361496c7645d77e91f9408b446e3280b458510b
as third-party/alien-tools. Credit Rik Lain / T-Troll and original contributors.
Source https://github.com/T-Troll/alien-tools . The low-level library is
AlienRGB-SDK/AlienRGB_SDK; build the noACPI static target only. API v4 supports
modern notebook chassis lights; API v5 supports modern per-key keyboards.
Use existing mapping and color update methods, not new USB protocols.
Do not run any fan, BIOS, power, firmware or persistent lighting commands.
No third-party precompiled binaries are approved or distributed.

## Acceptance gates
1. Build pinned SDK source in hosted Windows CI; no hardware access.
2. Test Chroma Studio frame source and compare actual RGB data against native
   Razer output. Test Aurora's existing Chroma layer before writing a new
   reader. If only five colors are exposed, clearly label zone-only support.
3. Add a provider adapter using SDK Mappings, SetMultiAction(store=false) and
   UpdateColors after source audit and exact device/light mapping. Never run
   the existing AlienFX and new adapter against the same device concurrently.
4. Validate lid and internal keyboard individually, then combined with Razer.
   Preserve AlienFan, working profiles, services and rollback.
5. Only adopt Chroma as default if it improves the user's physical lighting.
   Chroma Studio is proprietary and cannot become a bundled open-source engine.

The dependency pin and source build gate are not a completed SDK adapter.
