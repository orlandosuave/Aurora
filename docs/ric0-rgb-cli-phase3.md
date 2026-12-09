# RIC0 RGB CLI — Phase 3

2026-12-08. Product branch baseline 70fd46b7.

## Implemented
22 explicit CLI routes total (14 inherited plus 8 new). Added native profile creation and rename, application inspection/enabled/overlay flags, allowlisted built-in layer creation, layer opacity and ARGB base primary color. Existing dispatcher and same-user named pipe retained. Layer writes require the prior index/name/handler snapshot; duplicate identical snapshots remain ambiguous. Profile creation activates the new profile and schedules native persistence. No untrusted CLR type names are accepted for layer creation; only the registered built-in allowlist is consulted.

## Validation
- Updated PowerShell client parsed successfully on Windows.
- Isolated Windows Release x64 main-application build completed with 0 errors / 2635 warnings (including existing dependency security and compatibility warnings). This was the prior isolated Windows CLI candidate workspace with updated dispatcher, not a clean full product checkout including the managed hardware engine.
- Harness built with 0 warnings / 0 errors. Initial bare invocation failed to resolve Newtonsoft.Json because the harness lacks the application dependency manifest; corrected by using `dotnet exec --depsfile AuroraRgb.deps.json --runtimeconfig AuroraRgb.runtimeconfig.json Harness.dll` against the isolated application build.
- Actual assembly dispatcher: **47 passed, 0 failed**, including 14 new assertions and all 33 previous assertions. Tested profile creation/rename, duplicate name rejection, built-in layer add, script-handler rejection, valid/invalid opacity/color, application enable and overlay toggles. No production pipe or hardware engine started; no production binaries replaced.

## Remaining parity gates
- Profile clone, export, deletion, reset, keybind and ordering. Deletion requires a regression for pending debounced saves and active-profile switching; do not simply wrap the existing unsafe path.
- Layer removal/duplicate, all typed per-handler settings, key/zone selection, secondary colors, gradients, overrides and animations; durable save/readback and stable layer identity.
- Complete application registration and process mapping, full settings schemas, devices, layouts, calibration, diagnostics, plugins/wrappers, lifecycle, backup and updates.
- Reconcile the 1,506 candidate inventory rows to unique operations and expand inventory beyond the main application to device manager/updater. No percentage claim until the denominator is reviewed.
- End-to-end client/pipe tests, clean product branch build, persistence after restart, and hardware smoke tests before release.

The CLI remains the first release gate; no GUI redesign or new hardware deployment was done.
