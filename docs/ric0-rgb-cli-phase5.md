# RIC0 RGB CLI — Phase 5

2026-12-08. Baseline 7a7cd544. 32 explicit CLI routes (26 previous plus six).

## Changes
- Logical key catalog; typed affected key and exclusion sequences. Preserve order, reject undefined/numeric/duplicate/NONE entries, accept an explicit empty array. Affected keys switch to sequence mode while retaining the existing freeform object and event subscriptions.
- Secondary ARGB color for two-color handlers, symbolic AlphaBlend/Multiply render mode, typed speed for breathing and blinking (1–100 CLI bound). Other effects reject speed rather than silently mutating unsupported fields. Update native property notifications and schedule profile saves. Readback includes keys/exclusions and effective secondary color, render mode and speed; overrides may change effective values.

## Evidence
- PowerShell parser passed. Windows isolated Release x64 main application build: 0 errors / 2628 warnings (inherited compiler/dependency warnings remain). Expanded harness built with 0 errors / 0 warnings.
- Actual-assembly dispatcher harness: 79/79 assertions passed, 20 new plus 59 prior. Verified logical key discovery, ordered selection, invalid/duplicate/numeric/NONE rejection, empty selection, exclusions, render mode validation, supported/unsupported secondary color, breathing and blinking speed, and bounds. Initial run passed 76/76; final rerun added blinking coverage and passed 79/79.
- This is the isolated Windows CLI candidate, not a clean full product build. No production pipe, hardware engine or installed binaries changed. No physical key/zone compatibility or rendering assertion; no restart persistence verification. No arbitrary reflection setter exposed.

## Remaining
Typed gradient, animation and other effect parameters; key freeform regions; profile deletion (debounced-save race), reset, keybind and ordering; global configuration, device inventory/control and application registration. Continue semantic inventory mapping and end-to-end client/pipe tests. Full parity remains open.
