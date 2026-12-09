# RIC0 RGB CLI — Phase 4

2026-12-08. Baseline 67a32932. 26 explicit routes (22 previous plus four).

## Changes
- Profile export serializes the current in-memory native profile, returns an opaque JSON string, and limits the serialized payload to 2 MiB. No server-side arbitrary file write.
- Profile clone validates native serialization through the same restricted import path; uses a unique clone ID and rejects duplicate names. Defaults to no activation. Profiles outside the import allowlist (including empty profiles and enabled scripts) are not yet cloneable through this route.
- Layer duplicate uses the native clone method, independent layer/handler, explicit name, adjacent position and the existing layer limit. Layer remove follows the native UI remove/dispose sequence, with mandatory explicit confirmation. Indexed layer writes reject ambiguous name/handler snapshots; this does not implement persistent stable layer IDs.

## Evidence
- PowerShell parser passed.
- Windows isolated Release x64 main application build: 0 errors, 2628 warnings. Harness build: 0 errors, 0 warnings. Existing dependency/compatibility warnings remain.
- Actual-assembly dispatcher harness: 59/59 passed (12 new assertions and all 47 previous). Verified export, unknown ID rejection, independent inactive clone with equivalent serialized fixture and file creation, duplicate name rejection, independent layer properties, duplicate snapshot rejection, confirmation guard, selected-layer-only deletion and stale removal rejection.
- Validation used the existing isolated Windows CLI candidate and application dependency manifest. No production pipe, hardware engine or installed binary was changed. No clean full product build, full pipe integration or restart persistence validation yet. Native layer save scheduling is not a disk acknowledgement.

## Next gate
Profile delete must address pending debounced saves and active-profile switching; no destructive CLI profile deletion exposed yet. Profile reset, ordering and keybinds; typed layer properties, affected keys, animations and gradients; settings, device management and remaining inventory classification. Keep extending the shared dispatcher, not a parallel CLI. Full functional parity is not established.
