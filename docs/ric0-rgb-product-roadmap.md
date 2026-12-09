# RIC0 RGB — unified lighting platform (working name)

2026-12-08 · Ric0 Coder Labs

## Mission
Bridge the gap between RGB hardware, effects, games and intelligent automation. One installer, one interface, one CLI and a coherent hardware ownership model. An independent derivative of Aurora and OpenRGB, with full upstream attribution, not an official successor.

## Starting point
This product branch derives from feature/managed-openrgb-engine. Its experimental managed SDK process and pinned candidate source are documented in [managed hardware engine](managed-hardware-engine.md). Neither is approved for production hardware. Evaluate feature/native-razer-hid separately (research, not a production replacement). Preserve the upstream contribution branches and installed Aurora until the replacement passes release gates.

## Architecture
- Hardware service: initially a separately distributed, supervised OpenRGB-compatible engine bound to loopback; prefer official upstream code where possible. Audit and pin the exact source before shipping. No external GUI setup required.
- Hardware inventory: enumerate controllers, zones, LEDs, mode capabilities and transport; stable device IDs; adapters for native AlienFX and other Aurora devices; explicit ownership arbitration so duplicate providers cannot write the same device.
- Effects service: retain Aurora layers, game integrations, layouts, profile compatibility and rendering; isolate OS-specific UI and hardware dependencies.
- Control plane: common command/API contract used by GUI, CLI and future MCP clients. Include device enumeration, detection, modes, colors, brightness, profiles, layer/effect editing, game mappings, diagnostics, backup/import/export, network sync and service lifecycle.
- UI: dark accessible design, device dashboard, effect studio, game library, profile library, automation console, diagnostics and settings. Product identity and assets independent of upstream branding.
- Packaging: one installer with clearly attributed components; support upgrades, uninstall, portable/CLI operation and reversible migration. Windows first, then Linux and macOS based on validated support.

## Compatibility target
Target every device supported by the selected upstream OpenRGB release, subject to OS, firmware, hardware permissions and per-device limitations. Retain Aurora-native devices as additional coverage. A supported controller is not necessarily capable of every effect or hardware mode. Build a versioned inventory and compare upstream vs product discovery, zone/LED mapping, direct mode, hardware modes, brightness, persistence, reconnect and error handling. Distinguish inherited, simulated, physically verified, unsupported and regressed. Never claim complete tested coverage until evidence exists. Do not enable risky or experimental hardware detection by default.

## Delivery milestones — CLI first (user approved)
1. Recover and reconcile existing CLI implementation without losing fixes. Inventory every actionable GUI operation and backend capability, map to a stable command, and implement/test missing commands against the same application services. CLI parity is a blocking gate before UI redesign or hardware-engine rollout. See [CLI-first contract](ric0-rgb-cli-first.md).
2. Audit engine source and licenses; build a pinned engine and create a hardware-free integration test suite for protocol negotiation, identity, ownership, crash recovery, shutdown, timeout and restart.
3. Package and validate managed mode with explicit device allowlists. Retain external OpenRGB as fallback. Test Alienware and Razer separately, then together; verify reboot, sleep, hotplug, frame latency and rollback.
4. Implement feature parity for device controls and OpenRGB profile/mode operations, including a plugin compatibility assessment. Generate machine-readable per-device capability and test coverage reports.
5. Extend the established CLI/API to cover every new hardware-engine operation and profile generator capability; preserve Aurora game and effects features. No new GUI operation may ship without its CLI counterpart.
6. Redesign and rebrand UI, installer, icon, documentation, executable identity, and update channel; verify accessibility and old-profile migration.
7. Validate clean Windows installs and upgrades. Publish preview only after passing gates; then port platform-neutral pieces to Linux/macOS and validate native integrations on each OS.

## Licensing
Aurora MIT notices must be retained. OpenRGB GPL and all third-party obligations must be honored for the exact distributed code and binaries, including corresponding source and build scripts. A separate process is a proposed architectural boundary, not a blanket exemption from GPL obligations. Review combined distribution before public releases. Do not reuse proprietary vendor branding as our identity.

## Release policy
No hardware deployment, production replacement or public claims of parity until source audit, build, compatibility, recovery, attribution and rollback checks pass. Public messaging: “One platform. Every color. Bridging hardware compatibility, advanced lighting and intelligent automation.” Use qualified compatibility claims and credit both upstream communities.
