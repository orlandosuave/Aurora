# Aurora CLI phase 2 — discovery, layers and brightness

2026-12-08; source v385 0a22a97f918f53cbe845c9ef16c531a0513a0997; phase 1 staging commit f4eed4e1b3badd2f94b4ad2fef27996d19c27e44.

## Delivery
Fourteen explicit routes, including the five phase 1 routes. Nine additional routes: application list, profile inspect, layer list/rename/enable/move, settings list/get/set. Settings currently allowlist global, keyboard and peripheral brightness (0..1); layer edits use normal or overlay collections, explicit profile ID, index and expected name/handler snapshot. This detects common stale indexes but is not a stable unique layer ID; identical name/handler pairs remain ambiguous. Existing model setters and native save scheduling are used; responses distinguish in-memory success from a verified disk save. Effect discovery remains limited to permitted built-in live-import handlers.

## Evidence
- Initial isolated compilation exposed a C# local-variable scope conflict; corrected before final build.
- Sequential application of all three patches to the pinned source succeeded; generated LiveProfileControl.cs matched the transferred candidate source.
- Windows .NET SDK 10.0.404, isolated copy of prior patched source: main Release x64 build 0 errors / 2634 warnings, including pre-existing package/security and compatibility warnings. DLL SHA-256 D7FD09BBE404247D0B9A2A391569520CCB3F09F0F3A6D4CFB15FEA90690D39FB. Build log reports success; shell wrapper subsequently returned 1 due to an incorrectly escaped exit-code variable; DLL readback and harness compilation succeeded.
- PowerShell parser passed; unknown command, missing ID and missing brightness value rejected before transport (3/3).
- Harness compiled with 0 errors, 0 warnings. Actual candidate assembly direct dispatcher invocation: 33/33 assertions passed, including discovery, normal/overlay listing, rename, disable, valid move, stale/invalid inputs, brightness readback, prior import/selection/rollback and rejection cases.
- No pipe listener started by this harness; it exercises actual command implementation without competing with production. End-to-end named-pipe/client testing of the expanded routes and persistence/restart/hardware testing remain pending. The production DLL was not replaced; no Aurora restart performed.

## Next
Add safe profile create/clone/rename/delete with persistence and deletion regression, typed layer properties and creation/removal; expand the settings allowlist with per-setting validation and lifecycle semantics. Register fork and transfer reviewed patches before upstream integration. Track semantic operation coverage, not UI tag counts.
