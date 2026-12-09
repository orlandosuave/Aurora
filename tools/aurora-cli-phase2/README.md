# Phase 2 candidate
Apply the phase 1 patches (01, 02) from staging commit f4eed4e, followed by 03, against pinned v385. Use the updated PowerShell client from this directory. The candidate is compiled and fixture-tested but not deployed.

```powershell
.\aurora.ps1 application list
.\aurora.ps1 profile list
.\aurora.ps1 profile inspect -Id 'profile-id'
.\aurora.ps1 effect list
.\aurora.ps1 layer list -Id 'profile-id' -Collection normal
.\aurora.ps1 layer rename -Id 'profile-id' -Index 0 -ExpectedName 'old name' -ExpectedHandler 'full handler type' -Name 'new name'
.\aurora.ps1 layer enable -Id 'profile-id' -Index 0 -ExpectedName 'new name' -ExpectedHandler 'full handler type' -Enabled $false
.\aurora.ps1 layer move -Id 'profile-id' -Index 0 -Destination 1 -ExpectedName 'new name' -ExpectedHandler 'full handler type'
.\aurora.ps1 settings list
.\aurora.ps1 settings get -Name GlobalBrightness
.\aurora.ps1 settings set -Name GlobalBrightness -Value 0.5
```

Run the harness against the isolated build using .NET 10 as described in phase 1's harness procedure. This harness uses direct dispatch rather than binding the production pipe. See [evidence](../../docs/AURORA_CLI_PHASE2.md).

## Product-integrated Phase 3
The existing client now also supports:
```powershell
.\aurora.ps1 profile create -Name 'New profile'
.\aurora.ps1 profile rename -Id 'profile-id' -Name 'New name'
.\aurora.ps1 application inspect -Application desktop
.\aurora.ps1 application enable -Application desktop -Enabled $true
.\aurora.ps1 application overlay -Application desktop -Enabled $false
.\aurora.ps1 layer add -Id 'profile-id' -Name 'Solid' -Handler 'AuroraRgb.Settings.Layers.SolidColorLayerHandler, AuroraRgb'
.\aurora.ps1 layer opacity -Id 'profile-id' -Index 0 -ExpectedName 'Solid' -ExpectedHandler 'AuroraRgb.Settings.Layers.SolidColorLayerHandler' -Value 0.5
.\aurora.ps1 layer color -Id 'profile-id' -Index 0 -ExpectedName 'Solid' -ExpectedHandler 'AuroraRgb.Settings.Layers.SolidColorLayerHandler' -Color '#FF112233'
```
Create selects the new profile using the native application method. Rename preserves the existing profile ID/filepath. Layer color accepts #AARRGGBB. Opacity and color update the base value; game-state overrides can alter the rendered result. Application switches use native settings. Save notifications are not verified on-disk acknowledgements. Full pipe and persistence validation remains required before deployment. Do not reapply historical patches to the product branch.

## Product-integrated Phase 4
```powershell
.\aurora.ps1 profile export -Id 'profile-id'
.\aurora.ps1 profile clone -Id 'profile-id' -Name 'Independent copy'
.\aurora.ps1 layer duplicate -Id 'profile-id' -Index 0 -ExpectedName 'Solid' -ExpectedHandler 'AuroraRgb.Settings.Layers.SolidColorLayerHandler' -Name 'Solid copy'
.\aurora.ps1 layer remove -Id 'profile-id' -Index 0 -ExpectedName 'Solid' -ExpectedHandler 'AuroraRgb.Settings.Layers.SolidColorLayerHandler' -ConfirmRemoval
```
Export returns native serialized profile JSON in the response's `profileJson` string (2 MiB serialized limit). Clone defaults to inactive, accepts `-Activate`, uses a distinct ID and the existing validated import policy (nonempty allowlisted layers, no enabled script metadata; unsupported metadata is rejected). Duplicate inserts adjacent to the original and uses native layer cloning. Remove requires explicit confirmation. All existing indexed layer writes now reject ambiguous matching name/handler snapshots. The UI can still resolve ambiguous legacy layers; stable layer IDs are a future improvement. Native save requests are not disk acknowledgements.

## Product-integrated Phase 5
```powershell
.\aurora.ps1 keys list
.\aurora.ps1 layer keys -Id 'profile-id' -Index 0 -ExpectedName 'Solid' -ExpectedHandler 'AuroraRgb.Settings.Layers.SolidColorLayerHandler' -Keys ESC,F1,F2
.\aurora.ps1 layer exclusions -Id 'profile-id' -Index 0 -ExpectedName 'Solid' -ExpectedHandler 'AuroraRgb.Settings.Layers.SolidColorLayerHandler' -Keys F3
.\aurora.ps1 layer secondary -Id 'profile-id' -Index 0 -ExpectedName 'Breath' -ExpectedHandler 'AuroraRgb.Settings.Layers.BreathingLayerHandler' -Color '#FF445566'
.\aurora.ps1 layer render-mode -Id 'profile-id' -Index 0 -ExpectedName 'Solid' -ExpectedHandler 'AuroraRgb.Settings.Layers.SolidColorLayerHandler' -Mode Multiply
.\aurora.ps1 layer speed -Id 'profile-id' -Index 0 -ExpectedName 'Breath' -ExpectedHandler 'AuroraRgb.Settings.Layers.BreathingLayerHandler' -Value 2.5
```
Key catalog represents logical Aurora keys, not physically detected device capabilities. Affected keys switch the base sequence to explicit key mode; empty arrays clear selection. Exclusions replace the base exclusion sequence. Key names are case-sensitive symbolic enum names; duplicates and NONE are rejected. Secondary color is restricted to two-color handlers. Speed currently supports breathing and blinking only; CLI policy bounds speed to 1–100. Layer list exposes base sequences and effective render mode, secondary color and speed (overrides can change effective values). Native persistence remains asynchronous.
