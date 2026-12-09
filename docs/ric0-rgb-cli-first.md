# CLI-first implementation contract

The command line is the first product deliverable. Extend existing Aurora CLI work rather than replacing or duplicating it. Keep compatibility with existing scripts and profile switching. The product executable and command names below are proposals pending inventory.

## Inventory and parity ledger

Enumerate every actionable GUI control (including menus, context menus, keyboard shortcuts, dialogs, tray actions, drag/drop and hidden settings), public service operation, IPC command and hardware operation. Record source file and symbol, current implementation, arguments, CLI equivalent, read/write classification, required permissions, side effects, output schema, and test evidence. Exclude purely visual presentation and internal implementation helpers only with a recorded reason. Audit duplicate handlers and group equivalent actions under one command. Count discovered, implemented, tested, exempt and missing; do not invent a total before audit.

| Command namespace (proposed) | Scope |
|---|---|
| app | start, stop, restart, status, show/hide, configuration paths |
| profile | list, inspect, activate, create, clone, rename, reorder, delete, import, export, default |
| layer | list, inspect, add, remove, duplicate, reorder, enable, disable, parameters, key/zone selection |
| effect | list types, schemas, configure, preview, stop preview, animation and transitions |
| device | list, inspect, enable, disable, detect, reconnect, modes, zones, LEDs, brightness, mapping, calibration |
| game | list, add, edit, remove, enable, launch rules, process matching, integration status |
| layout | list, inspect, select, import/export, logical key mapping |
| settings | list, get, set, reset, schema, startup, performance, integrations |
| engine | status, start, stop, restart, provider ownership, SDK endpoint, diagnostics |
| backup | create, inspect, restore, migration, configuration export/import |
| automation | enumerate available operations and schemas, event hooks, profile generator |
| diagnostics | version, logs, health, safe device report, support bundle |
| update | check, version info, validated upgrade/rollback where supported |

## Implementation rules

- Use the same service methods and validation as the GUI; no simulated keyboard/mouse interaction for CLI commands. Avoid duplicate writers and divergent implementations.
- Extend the established IPC protocol if present. When the application is running, send requests to its owning instance; never launch a second hardware writer.
- Every command has help, documented arguments, machine-readable JSON output, stable exit codes, and bounded execution. Proposed exit codes: 0 success, 2 invalid arguments, 3 unavailable service, 4 unsupported capability, 5 conflict, 6 failed operation. Preserve established codes if already public.
- Make read-only operations safe, noninteractive and suitable for an agent; require explicit flags for irreversible actions and protect credential fields. Do not enable risky hardware detection or firmware writes implicitly.
- Commands should expose capability discovery, not assume a device supports every option. Distinguish unavailable, unsupported, failed and succeeded.
- Test with fake services first: valid and invalid arguments, output schema, error/timeout, repeated operations, ownership conflicts, profile persistence, and migration. Then validate Windows runtime against an isolated config; hardware tests only when safe.
- No UI feature is complete without a CLI counterpart or a documented presentation-only exemption.

## Immediate gate

Locate the active CLI implementation and its local changes/commits, preserve work, reconcile onto a dedicated development branch and build an exact source-backed parity ledger. Do not write a second CLI parser until that audit establishes the existing extension point. No production installation replacement or hardware activation at this stage.
