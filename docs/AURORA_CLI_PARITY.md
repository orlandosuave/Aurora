# Aurora CLI — full functional parity
2026-12-08 | Source base: Aurora v385, 0a22a97f918f53cbe845c9ef16c531a0513a0997.

## Current delivery
The stock live-profile patch and incremental discovery patch are staged in [tools/aurora-cli](../tools/aurora-cli/README.md). The local installed service already supports status/import/select (prior 20/20 fixture tests); the new list and effect discovery routes are candidates only. No production installation changes made. This is not an upstream submission. The fork is not registered in the central coordinator, so the private operations branch is a scoped staging area until registration is coordinated. The public fork master is unchanged.

## Inventory
Machine-generated [inventory.json](../tools/aurora-cli/inventory.json): 172 XAML and 745 C# main-application files; 525 selected control tags, 398 event/command references, 526 simple binding references and 57 layer-handler filename matches (1,506 candidate rows). These overlap, include non-actionable UI, and omit custom controls, other event types, complex bindings, headless services, external device projects and dynamic features. This is not a final unique command count. Triage every candidate to a stable semantic operation or documented non-operation, then audit code-only entry points, device manager and updater. Preserve source links, validation and per-operation evidence. Count unique operations only after mapping.

## Roadmap
| Area | Candidate operations | State |
|---|---|---|
| profile | status, list, select, import, export, create, clone, rename, delete, reorder, reset | first five client routes staged across profile/effect |
| application/game | list, register, remove, enable, process/title mapping, overlay settings | planned |
| layer/effect | catalog, schema, add, remove, move, enable, copy, property edit, preview | discovery candidate |
| animation/gradient/key | tracks, frames, stops, easing, key selection, color, sequence | planned |
| settings | schema, get, typed set, reset, persistence | planned |
| device/calibration | list, enable, disable, restart, remap, calibration, brightness | planned |
| wrapper/plugin | status, install, remove, configure, enable, disable | planned |
| variable | list, schema, get, set, reset | planned |
| service | status, start, stop, restart, startup policy | planned; six stock legacy lifecycle verbs exist without structured replies |
| diagnostics | health, logs, versions, troubleshooting, safe export | planned |
| backup/update | export, validate, restore, check, download, apply | planned |

## Acceptance
Use explicit commands and typed DTOs through a same-user bounded request/reply transport; no arbitrary reflection, script execution or world-accessible management endpoint. UI and CLI should share domain services rather than simulate clicks. Stable IDs, structured errors, safe retries, dry-run/confirmation for destructive actions, atomic persistence, regression tests, readback and physical hardware checks as applicable. Test against isolated fixtures before deploying. Do not count a command as complete based solely on parsing or an unbuilt patch. Full parity requires reviewed mapping and tests for all unique operations; UI-only presentation can be documented as non-operation.

## Validation and next handoff
Three Python inventory tests passed; both patches applied sequentially to pinned source in an isolated temporary fixture; Windows PowerShell parser passed. New server commands not compiled or exercised yet. Next: register the Aurora fork, transfer staged patches to a dedicated feature branch, build on Windows, expand actual-assembly harness for list/effects and run live readback; then tackle settings schema and layer CRUD. Preserve existing installed source modifications and current RGB state.
