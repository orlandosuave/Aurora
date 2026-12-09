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
