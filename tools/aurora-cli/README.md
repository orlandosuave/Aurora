# Aurora CLI foundation
Run the Windows PowerShell client in the same user/integrity context as Aurora:
```powershell
.\aurora.ps1 profile status
.\aurora.ps1 profile select -Id 'existing-profile-id'
.\aurora.ps1 profile import -ProfileFile .\theme.json -NoActivate
# These two require the new candidate server patch:
.\aurora.ps1 profile list
.\aurora.ps1 effect list -Application desktop
```
The first three use the existing acknowledged live-profile protocol. The new read-only discovery routes require a compiled, tested candidate and are not available in the previous production deployment. The effect list only includes built-in handlers permitted by the existing live-import policy for that application, not the entire Aurora effect catalog.

Apply 01 then 02 only in an isolated checkout pinned to the documented source. For the already patched installed source, review and apply only 02 against the matching live control file; do not blindly replace the installed build. Windows/WPF compilation and live discovery tests remain pending. No installation or restart performed.

Reproduce inventory with:
```sh
python3 inventory.py /path/to/Aurora --ref 0a22a97f918f53cbe845c9ef16c531a0513a0997 > inventory.json
python3 -m unittest -v test_inventory
```
See [parity roadmap](../../docs/AURORA_CLI_PARITY.md).
