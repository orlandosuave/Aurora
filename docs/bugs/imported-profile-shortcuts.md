# Bug: imported inactive profile switches lighting without user consent

Status: confirmed on local installation; existing profile bindings mitigated. Source fix candidate exists; deployment and regression testing pending.

## Incident — 2026-12-10
- Windows Alienware M15, Aurora v385 local build. User selected Iron Man; desktop unexpectedly changed to Subtle Plasma.
- Desktop settings and device output changed at 14:10 local time. Live profile API confirmed Subtle Plasma as selected. Neither Aurora nor OpenRGB had restarted.
- Subtle Plasma contained a profile-selection trigger for virtual key 123 (F12). Thirteen additional desktop profiles contained nonempty triggers, including single ordinary keys and overlapping combinations. Actual triggering keystroke was not logged, so F12 is a strong candidate rather than a verified event.
- Local remediation: backed up and cleared all 14 nonempty TriggerKeybind assignments, selected Iron Man, restarted Aurora, confirmed the live API reported Iron Man active. Lighting layers and media macro configuration were not modified.

## Root cause
ApplicationManager.CheckProfileKeybinds enumerates all profiles of the current application and switches to a matching profile, even if it is inactive. This is intentional for explicitly configured selection shortcuts, but ProfileImporter.ImportJson clones incoming TriggerKeybind without user consent in the baseline. Imported lighting assets should not register global selection shortcuts implicitly.

## Follow-up
Existing candidate commit 02dc0e1a (Require consent before enabling imported profile shortcuts) prompts on interactive JSON import and defaults to no. It was not demonstrated to be installed in the incident build. Review/rebase and test before deployment. Audit all other import paths, including live/CLI import, and any duplication paths that copy a shortcut. For unattended imports default to no shortcut unless explicitly requested. Keep local effect keybindings scoped to active profiles. Preserve intentionally user-assigned global selection shortcuts and existing media macros. Provide a way to clear legacy imported triggers, and avoid destroying intentional bindings on migration.

## Regression acceptance
- Import an inactive profile with F12, decline consent: F12 does not change the active profile; imported lighting remains intact.
- Import via GUI and CLI without explicit authorization: no global selection binding.
- Explicitly approve or manually assign a shortcut: switching works as intended, with conflict warning where applicable.
- Test normal keyboard use, duplicate shortcuts, application focus changes, restart persistence and existing media macro functionality.
- Confirm profile selection via live API and visually on both keyboards; do not claim physical verification from API alone.
