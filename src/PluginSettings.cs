using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace SailwindFastForward
{
    internal sealed class PluginSettings
    {
        private const string ShortcutHelp = " Add modifiers with +, for example LeftShift + Mouse4. Names ignore capitalization and accept spaces, such as left shift + mouse 4. Leave the value blank to disable this shortcut.";
        internal const int StandardMaxSpeed = 8;
        internal ShortcutSetting Hotkey { get; }
        internal ShortcutSetting ResetHotkey { get; }
        internal ShortcutSetting HoldHotkey { get; }
        internal ConfigEntry<bool> ShowIndicator { get; }
        internal ConfigEntry<float> IndicatorScale { get; }
        internal ConfigEntry<IndicatorBackground> IndicatorBackground { get; }
        internal ConfigEntry<bool> EnableExperimentalSpeeds { get; }
        internal ConfigEntry<int> MaxSpeed { get; }
        internal ConfigEntry<int> HoldSpeed { get; }
        internal ConfigEntry<int> MovementInventoryMaxSpeed { get; }
        internal ConfigEntry<bool> CancelOnAutosave { get; }
        internal IReadOnlyDictionary<int, ConfigEntry<bool>> CycleSpeeds { get; }

        internal int EffectiveMaxSpeed => EffectiveSpeed(MaxSpeed.Value, EnableExperimentalSpeeds.Value);
        internal int EffectiveHoldSpeed => EffectiveSpeed(HoldSpeed.Value, EnableExperimentalSpeeds.Value);
        internal int EffectiveMovementInventoryMaxSpeed => EffectiveSpeed(MovementInventoryMaxSpeed.Value, EnableExperimentalSpeeds.Value);

        internal bool IncludedInCycle(int speed) => CycleSpeeds.TryGetValue(speed, out var entry) && entry.Value;

        internal static int EffectiveSpeed(int configured, bool allowExperimental) =>
            allowExperimental ? configured : Math.Min(configured, StandardMaxSpeed);

        internal PluginSettings(ConfigFile config, Action<string> warning = null)
        {
            // Keep the existing section/key identities so custom settings still bind.
            // Bind related settings together; BepInEx sorts section names.
            Hotkey = new ShortcutSetting(config, "Controls", "Hotkey", new KeyboardShortcut(KeyCode.F7),
                "Cycle through the allowed fast-forward speeds, then return to normal speed." + ShortcutHelp, warning);
            // A previous custom F8 cycle binding must remain usable on upgrade.
            // Bind still preserves an explicitly configured reset shortcut.
            var resetDefault = new KeyboardShortcut(Hotkey.Value.MainKey == KeyCode.F8 ? KeyCode.None : KeyCode.F8);
            ResetHotkey = new ShortcutSetting(config, "Controls", "ResetHotkey", resetDefault,
                "Return immediately to normal speed. This takes priority over the cycle and hold shortcuts." + ShortcutHelp, warning);
            var holdDefault = new KeyboardShortcut(Hotkey.Value.MainKey == KeyCode.F9 || ResetHotkey.Value.MainKey == KeyCode.F9
                ? KeyCode.None : KeyCode.F9);
            HoldHotkey = new ShortcutSetting(config, "Controls", "HoldHotkey", holdDefault,
                "Fast-forward at HoldSpeed while this key is held. Release it to return to normal speed." + ShortcutHelp, warning);

            var cycleSpeeds = new Dictionary<int, ConfigEntry<bool>>();
            foreach (int speed in SpeedOwnership.Speeds)
            {
                if (speed == 32) continue; // 32x can only be the maximum.
                string description = $"Stop at {speed}x when cycling with Hotkey. MaxSpeed is always a stop, and speeds above it are skipped." +
                    (speed == 16 ? " 16x also requires EnableExperimentalSpeeds and MaxSpeed 32." : "");
                cycleSpeeds[speed] = config.Bind("Cycle Speeds", $"{speed}x", SpeedOwnership.DefaultCycleSpeed(speed),
                    new ConfigDescription(description, null, new ConfigurationManagerAttributes { Order = -speed }));
            }
            CycleSpeeds = cycleSpeeds;

            ShowIndicator = config.Bind("Display", "ShowIndicator", true,
                "Show the active fast-forward speed.");
            IndicatorScale = config.Bind("Display", "IndicatorScale", 1f,
                new ConfigDescription("Size of the speed indicator. 1 keeps the original size. Values snap to the nearest 0.5 step.",
                    new IndicatorScaleRange()));
            IndicatorBackground = BindIndicatorBackground(config);

            EnableExperimentalSpeeds = config.Bind("Simulation", "EnableExperimentalSpeeds", false,
                "Allow 16x and 32x speeds. When disabled, MaxSpeed, HoldSpeed and MovementInventoryMaxSpeed are capped at 8x. 16x and 32x are experimental and can cause physics instability.");
            MaxSpeed = config.Bind("Simulation", "MaxSpeed", 4,
                new ConfigDescription("Maximum fast-forward speed for cycling. It is always part of the cycle. Choose the other stops under Cycle Speeds. HoldSpeed is independent of this limit. 16 and 32 require EnableExperimentalSpeeds.",
                    new AcceptableValueList<int>(SpeedOwnership.Speeds)));
            HoldSpeed = config.Bind("Simulation", "HoldSpeed", 4,
                new ConfigDescription("Fast-forward speed while holding HoldHotkey, independent of MaxSpeed. Holding ignores movement and inventory limits. 16 and 32 require EnableExperimentalSpeeds.",
                    new AcceptableValueList<int>(SpeedOwnership.Speeds)));
            MovementInventoryMaxSpeed = config.Bind("Simulation", "MovementInventoryMaxSpeed", 2,
                new ConfigDescription("Cycle-mode speed limit while moving or viewing inventory, also bounded by MaxSpeed. Holding ignores this limit. 1 turns cycle-mode fast-forward off. 32 adds no lower limit. 16 and 32 require EnableExperimentalSpeeds. Ending the activity does not raise speed automatically.",
                    new AcceptableValueList<int>(new[] { 1 }.Concat(SpeedOwnership.Speeds).ToArray())));
            CancelOnAutosave = config.Bind("Simulation", "CancelOnAutosave", false,
                "Turn off fast-forward when an autosave starts, including while holding. When disabled, active fast-forward continues during autosaves. Loading always cancels fast-forward. Manual saves cancel cycle mode but allow an active hold to continue.");
        }

        private static ConfigEntry<IndicatorBackground> BindIndicatorBackground(ConfigFile config)
        {
            const string description = "Background for the speed indicator. Simple keeps the original box. Scroll uses Sailwind's parchment. None shows only the speed.";
            var key = new ConfigDefinition("Display", "IndicatorBackground");
            if (config.TryGetEntry<IndicatorBackground>(key, out var existing)) return existing;
            bool saveOnSet = config.SaveOnConfigSet;
            try
            {
                // Read only this entry as text before enum parsing so the trial
                // build's Current label upgrades without a parser warning.
                config.SaveOnConfigSet = false;
                string raw = config.Bind(key, "Simple").Value;
                config.Remove(key);
                var setting = config.Bind(key, SailwindFastForward.IndicatorBackground.Simple, new ConfigDescription(description));
                setting.SetSerializedValue(string.Equals(raw.Trim(), "Current", StringComparison.OrdinalIgnoreCase) ? "Simple" : raw);
                return setting;
            }
            finally
            {
                config.SaveOnConfigSet = saveOnSet;
                if (saveOnSet) config.Save();
            }
        }
    }
}
