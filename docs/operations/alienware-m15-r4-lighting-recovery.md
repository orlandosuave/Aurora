# Alienware M15 R4 — Aurora lighting recovery record

> **Status:** Recovered; keyboard and lid lighting were confirmed working by the operator after the final hardware power reset.  
> **Scope:** This is a field record for one Alienware M15 R4 running Aurora v385. It is not a universal repair recipe for every Alienware model.

## Intended controller ownership

This workstation deliberately uses a split controller setup:

- **Aurora / LightFX:** Alienware keyboard and chassis/lid lighting.
- **OpenRGB:** Razer keyboard.
- **AlienFan and firmware/embedded-controller protections:** fan and thermal management, separately from lighting.
- **Alienware Command Center (AWCC):** intentionally removed from this setup. Do not reinstall it as a first-line lighting fix.

AWCC/Fusion/OC Controls services were not registered during the recovery checks. A leftover scheduled task, `\\AWCC\\Update`, was found and disabled (not deleted) to prevent it from running its scheduled installer/update. The separate `\\alienfx-gui` task was also disabled. Aurora's `\\AuroraStartup` task remained enabled.

## Symptoms and evidence

- The Razer keyboard continued working while the Alienware keyboard and lid lighting were dark.
- Aurora's device log reported:
  - `82/82` lights mapped on **RGB Keyboard**.
  - `3/4` lights mapped on **Tron and power lights**.
  - `Initialized Successfully`.
- The log also reported: `Lid follows live keyboard palette when virtual logo is missing`.
- These messages prove that Aurora initialized and enumerated the device; they do **not** prove that the hardware was visibly emitting light. Visual verification is required.

## Recovery sequence used

The following sequence was used during the successful recovery. Keep the order and preserve backups.

1. **Prevent the unwanted Dell updater from running.**
   - Disable `\\AWCC\\Update` if it exists in this deliberately AWCC-free setup.
   - Verify its `Enabled` property is `False`.
   - Leave the task disabled for auditability; do not delete it blindly.
   - Do not remove chipset, HID, firmware, or thermal drivers as part of a lighting repair.

2. **Back up AlienFX user configuration before low-level work.**
   - Export `HKCU\\Software\\AlienFX_SDK`.
   - Export `HKCU\\Software\\Alienfxgui`.
   - The recovery session saved both exports under the local `Aurora-Backups` directory.

3. **Reset the low-level lighting controller.**
   - Using the installed AlienFX Tools CLI v9.6.2, run `alienfx-cli lowlevel reset`.
   - The command completed with exit code 0 in this recovery.
   - This is a device-specific diagnostic action; consult the [AlienFX Tools project](https://github.com/T-Troll/alienfx-tools) before applying low-level commands to other hardware.

4. **Restore the known-good LightFX runtime.**
   - The live Aurora folder contained LightFX 10.2.0.0 while the Device Manager executable was older.
   - The 10.2.0.0 DLL was backed up.
   - Aurora was stopped before replacing the runtime DLL.
   - The installed, known-good LightFX 9.6.2.0 DLL was restored to Aurora's `AuroraDeviceManager\\x64` folder.
   - Aurora was restarted using its interactive startup task. The loaded module was verified as **9.6.2.0**.
   - Do not overwrite a working DLL without first preserving the current file and verifying architecture/version compatibility.

5. **Restore the intended profile.**
   - Re-select the Batman profile, ID `community-mw-20373`.
   - Stop Aurora before editing its profile selection file; otherwise a running process may overwrite the change.
   - Restart Aurora and verify the selection remains `community-mw-20373`.

6. **If the controller is still latched, perform a full hardware power reset.**
   - Shut down or hibernate Windows.
   - Disconnect all external cables, including the AC power adapter.
   - Wait about 15 seconds, or until all lights have turned off.
   - Reconnect power and peripherals, then start the computer.
   - This follows the **Light system reset** guidance in the [AlienFX Tools project README](https://github.com/T-Troll/alienfx-tools#light-system-reset).
   - **This was the final recovery step after which the operator confirmed that the Alienware keyboard and lid lights were working again.**

## Post-recovery verification

The software-side checks after restoring Aurora showed:

- Aurora RGB and Device Manager processes running in the interactive desktop session.
- Loaded `LightFX.dll` version: **9.6.2.0**.
- Device log: **82/82** keyboard lights and **3/4** Tron/power lights mapped; initialization successful.
- Batman profile ID `community-mw-20373` selected and persisted after startup.
- `\\AWCC\\Update` remained disabled.
- Razer/OpenRGB initialization remained separate from the Alienware LightFX path.

The operator then confirmed that both Alienware lighting zones were visibly working. Treat that visual confirmation as the success criterion; an SDK status or zero exit code alone is insufficient.

## Root-cause assessment

The exact initiating cause was **not conclusively isolated**. The AWCC updater was an unwanted reinstallation/conflict risk in this custom setup, and the newer LightFX DLL was rolled back, but neither fact proves that AWCC or DLL 10.2.0.0 alone caused the failure.

The important diagnostic lesson is that device enumeration and successful SDK initialization can coexist with a controller that is not visibly lighting. The final full hardware power reset was followed by the operator's confirmation of restored output. Do not record AWCC as the proven root cause.

## Regression checklist

After future Windows or Aurora updates:

- [ ] Confirm AWCC remains absent from this custom setup and `\\AWCC\\Update` remains disabled.
- [ ] Confirm `\\alienfx-gui` has not been re-enabled.
- [ ] Confirm Aurora loads the approved LightFX DLL version before changing it.
- [ ] Confirm the Batman profile remains selected.
- [ ] Visually inspect Alienware keyboard and lid lighting after a cold boot.
- [ ] Confirm Razer lighting still works through OpenRGB.
- [ ] Keep fan-control and thermal changes out of the lighting repair path.

**Do not call the repair complete from logs alone.** A cold-boot visual check of the Alienware keyboard and lid is required.
