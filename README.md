# Sailwind Fast Forward

Spend less time waiting on long voyages. Sail at anywhere from 2x to 8x, 16x or 32x speed, with food, water and rest progressing alongside game time.

WARNING: 16x and 32x speeds are HIGHLY unstable, use at your own discretion.

## Install

### Mod managers

Install Sailwind Fast Forward through [Sailwind Mod Synchronizer](https://github.com/foxyv/SailwindModSynchronizer/releases/latest), r2modman or Thunderstore Mod Manager, then launch Sailwind through your manager. Dependencies are installed automatically.

### Manual installation

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) in your Sailwind game folder, following its installation instructions.
2. Download and extract the [Sailwind Fast Forward ZIP](https://github.com/Skeptic043/Sailwind-Fast-Forward/releases/latest). Copy its `BepInEx/plugins/SailwindFastForward` folder into `BepInEx/plugins` in your Sailwind folder.
3. Launch Sailwind normally.

## Controls

| Default shortcut | Action |
| --- | --- |
| `F7` | Cycle through 1x → 2x → 4x → 1x. Raise `MaxSpeed` to include higher speeds, and choose the speeds in between under `Cycle Speeds`. |
| `F8` | Turn fast-forward off and return directly to 1x. |
| Hold `F9` | Fast-forward at `HoldSpeed`, 4x by default. Release to return to 1x. |

All three shortcuts are configurable and work while holding sailing controls. Reset takes priority over hold, and hold takes priority over cycling. The indicator at the top right shows your active fast-forward speed. You can adjust its size, change or remove its background, or hide the indicator entirely.

## Configuration

Settings are in `BepInEx/config/local.sailwind.fastforward.cfg` after the first launch, or in game with the BepInEx 5 version of [BepInEx Configuration Manager](https://github.com/BepInEx/BepInEx.ConfigurationManager).

| Section | Setting | Default | Description |
| --- | --- | --- | --- |
| Controls | `Hotkey` | `F7` | Cycle shortcut. |
| Controls | `ResetHotkey` | `F8` | Reset shortcut. |
| Controls | `HoldHotkey` | `F9` | Hold shortcut. |
| Cycle Speeds | `2x` to `8x` and `16x` | `2x`, `4x`, `8x` and `16x` on | Speeds the cycle shortcut stops at below `MaxSpeed`. `MaxSpeed` itself is always a stop. |
| Display | `ShowIndicator` | `true` | Show or hide the speed indicator. |
| Display | `IndicatorScale` | `1` | Indicator size from `0.5` to `5` in `0.5` steps. `1` keeps the original size. |
| Display | `IndicatorBackground` | `Simple` | Plain box, Sailwind style scroll, or text only. |
| Simulation | `EnableExperimentalSpeeds` | `false` | Allow `16` and `32` speed settings to take effect. When disabled, `MaxSpeed`, `HoldSpeed` and `MovementInventoryMaxSpeed` are capped at `8`. |
| Simulation | `MaxSpeed` | `4` | Highest speed in cycle mode. Choose `2` to `8`, `16` or `32`. `16` and `32` require `EnableExperimentalSpeeds`. |
| Simulation | `HoldSpeed` | `4` | Speed while holding the shortcut. Choose `2` to `8`, `16` or `32`, independently of `MaxSpeed`. `16` and `32` require `EnableExperimentalSpeeds`. |
| Simulation | `MovementInventoryMaxSpeed` | `2` | Cycle-mode speed limit while moving or viewing inventory/stats. Choose `1` to `8`, `16` or `32`. `16` and `32` require `EnableExperimentalSpeeds`. Does not limit hold mode. |
| Simulation | `CancelOnAutosave` | `false` | Cancel both cycle and hold fast-forward when an autosave starts. |

### Shortcuts

Key names ignore capitalization and accept spaces. `LeftShift + Mouse4`, `left shift + mouse 4` and `Mouse4 + LeftShift` are equivalent. Use explicit modifier names such as `LeftShift`, `RightShift`, `LeftControl` or `LeftAlt`. Hold mode requires the main key and all configured modifiers to remain held.

## Compatibility

No known incompatibilities.

## Known issues

- You can clip through some docks when landing on them while fast-forward is active. This has commonly been observed at Fort Aestrin and Dragon Cliffs. Turn fast-forward off before landing to avoid it. If you do clip through, you can usually jump back out.
- Higher speeds require more performance from your system. Use a lower `MaxSpeed` or `HoldSpeed` if the game struggles.

## AI Use

AI was used to write all of the code in this project. The original concept, design direction, testing, debugging, and release decisions are my own. If you prefer not to use mods developed with AI assistance, I understand and respect that choice.

## Links

[Report an issue](https://github.com/Skeptic043/Sailwind-Fast-Forward/issues) · [Source code](https://github.com/Skeptic043/Sailwind-Fast-Forward) · [Release notes](https://github.com/Skeptic043/Sailwind-Fast-Forward/blob/main/CHANGELOG.md) · [Build instructions](https://github.com/Skeptic043/Sailwind-Fast-Forward/blob/main/BUILDING.md) · [License](https://github.com/Skeptic043/Sailwind-Fast-Forward/blob/main/LICENSE) · [Support on Ko-fi](https://ko-fi.com/skeptic043) · skeptic043
