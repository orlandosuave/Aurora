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

## RIC0 RGB consolidation — 2026-12-08
The product branch is now the canonical development location. Foundation f4eed4e and Phase 2 93151b1 were cherry-picked with provenance as a9dbfdc9 and b6621438; stable patch IDs matched both originals. All three patches were applied directly to the product source in cd6790a7. Do not reapply the historical patches to this branch. Use the Phase 2 PowerShell client and harness as the current baseline. Three inventory unit tests passed after consolidation; the integrated product branch still requires a clean Windows build and named-pipe tests. Prior 33/33 assertions are evidence for the earlier candidate, not a fresh integrated-product test run.

The old AI Lab Operations staging branches and their server worktrees were removed after the product push was verified. The NAS backup policy rejected branch deletion; historical backup references remain protected and are not development branches. The isolated Windows build/evidence directory was renamed to RIC0-RGB-CLI-Build-20261208; the Phase 2 client hash and dispatcher source hash (normalized line endings) match the product copy. No production installation was changed. Continue only on product/ric0-rgb; the next task is completing the CLI parity ledger and expanding commands.
