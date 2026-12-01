using System;
using BepInEx.Configuration;
using UnityEngine;

namespace SailwindFastForward
{
    // One physical main-key session can acquire hold speed at most once.
    internal sealed class HoldInput
    {
        private enum Phase { Idle, Active, Suppressed }
        private Phase phase;
        private bool configured;
        private KeyboardShortcut previousHold;
        private int previousSpeed;
        private bool sampledMainHeld;
        internal bool Active => phase == Phase.Active;

        internal void Invalidate() => phase = Phase.Suppressed;

        internal void TickIdle(KeyboardShortcut hold, int holdSpeed)
        {
            configured = true;
            previousHold = hold;
            previousSpeed = holdSpeed;
            sampledMainHeld = false;
            if (phase == Phase.Suppressed) phase = Phase.Idle;
        }

        internal bool HasIntent(float current, float selected, bool focused, KeyboardShortcut hold,
            Func<KeyCode, bool> getKeyDown, Func<KeyCode, bool> getKey) =>
            current == selected && HotkeyInput.IsHeld(hold.MainKey, hold.Modifiers, getKey) &&
            (Active || (phase == Phase.Idle && focused && getKeyDown(hold.MainKey)));

        internal bool HasIntent(float current, float selected, bool focused, KeyCode holdMain, KeyCode[] holdModifiers,
            Func<KeyCode, bool> getKeyDown, Func<KeyCode, bool> getKey) =>
            current == selected && HotkeyInput.IsHeld(holdMain, holdModifiers, getKey) &&
            (Active || (phase == Phase.Idle && focused && getKeyDown(holdMain)));

        internal SpeedInputAction Dispatch(SpeedOwnership speed, float current, int maximum,
            int effectiveMaximum, bool focused, string blocked, KeyboardShortcut cycle, KeyboardShortcut reset,
            KeyboardShortcut hold, int holdSpeed, Func<KeyCode, bool> getKeyDown, Func<KeyCode, bool> getKey,
            Action<string> cancel, Action resetAction)
        {
            bool mainHeld = hold.MainKey != KeyCode.None && getKey(hold.MainKey);
            bool chordHeld = mainHeld && HotkeyInput.IsHeld(hold.MainKey, hold.Modifiers, getKey);
            bool resetDown = focused && HotkeyInput.IsDown(reset.MainKey, reset.Modifiers, getKeyDown, getKey);
            bool holdDown = mainHeld && getKeyDown(hold.MainKey);
            bool cycleDown = focused && HotkeyInput.IsDown(cycle.MainKey, cycle.Modifiers, getKeyDown, getKey);
            return DispatchCore(speed, current, maximum, effectiveMaximum, focused, blocked,
                hold, holdSpeed, mainHeld, chordHeld, holdDown, resetDown, cycleDown, cancel, resetAction);
        }

        internal SpeedInputAction Dispatch(SpeedOwnership speed, float current, int maximum,
            int effectiveMaximum, bool focused, string blocked, ShortcutSetting cycle, ShortcutSetting reset,
            ShortcutSetting hold, int holdSpeed, Func<KeyCode, bool> getKeyDown, Func<KeyCode, bool> getKey,
            Action<string> cancel, Action resetAction)
        {
            bool mainHeld = hold.MainKey != KeyCode.None && getKey(hold.MainKey);
            bool chordHeld = mainHeld && HotkeyInput.IsHeld(hold.MainKey, hold.Modifiers, getKey);
            bool resetDown = focused && HotkeyInput.IsDown(reset.MainKey, reset.Modifiers, getKeyDown, getKey);
            bool holdDown = mainHeld && getKeyDown(hold.MainKey);
            bool cycleDown = focused && HotkeyInput.IsDown(cycle.MainKey, cycle.Modifiers, getKeyDown, getKey);
            return DispatchCore(speed, current, maximum, effectiveMaximum, focused, blocked,
                hold.Value, holdSpeed, mainHeld, chordHeld, holdDown, resetDown, cycleDown, cancel, resetAction);
        }

        private SpeedInputAction DispatchCore(SpeedOwnership speed, float current, int maximum,
            int effectiveMaximum, bool focused, string blocked, KeyboardShortcut hold, int holdSpeed,
            bool mainHeld, bool chordHeld, bool holdDown, bool resetDown, bool cycleDown,
            Action<string> cancel, Action resetAction)
        {
            sampledMainHeld = mainHeld;
            bool changed = configured && (!previousHold.Equals(hold) || previousSpeed != holdSpeed);
            configured = true;
            previousHold = hold;
            previousSpeed = holdSpeed;

            if (phase == Phase.Suppressed && !mainHeld) phase = Phase.Idle;
            if (resetDown)
            {
                Invalidate();
                resetAction();
                RearmAfterObservedRelease();
                return SpeedInputAction.Reset;
            }
            if (blocked != null) return Cancel(cancel, blocked);
            if (speed.Active && current != speed.SelectedSpeed) return Cancel(cancel, "timescale changed externally");
            if (!Active && speed.SelectedSpeed > maximum) return Cancel(cancel, "configured maximum lowered");
            if (changed && (Active || mainHeld)) return Cancel(cancel, "hold settings changed");
            if (Active)
            {
                if (!chordHeld) return Cancel(cancel, "hold released");
                // An intentional hold overrides ordinary movement/inventory limits.
                return speed.TryLimit(current, holdSpeed)
                    ? SpeedInputAction.Limit : SpeedInputAction.None;
            }
            if (!focused)
            {
                if (mainHeld) Invalidate();
                return speed.TryLimit(current, effectiveMaximum) ? SpeedInputAction.Limit : SpeedInputAction.None;
            }
            if (mainHeld)
            {
                if (phase == Phase.Idle && chordHeld && holdDown)
                {
                    int requested = holdSpeed;
                    if (speed.TrySelect(current, requested))
                    {
                        phase = Phase.Active;
                        return SpeedInputAction.Hold;
                    }
                    Invalidate();
                    return speed.TryLimit(current, effectiveMaximum) ? SpeedInputAction.Limit : SpeedInputAction.Unavailable;
                }
                Invalidate();
                if (chordHeld) return speed.TryLimit(current, effectiveMaximum) ? SpeedInputAction.Limit : SpeedInputAction.None;
            }
            if (speed.TryLimit(current, effectiveMaximum)) return SpeedInputAction.Limit;
            if (!cycleDown || effectiveMaximum == 1) return SpeedInputAction.None;
            return speed.TryCycle(current, effectiveMaximum) ? SpeedInputAction.Cycle : SpeedInputAction.Unavailable;
        }

        private SpeedInputAction Cancel(Action<string> cancel, string reason)
        {
            Invalidate();
            cancel(reason);
            RearmAfterObservedRelease();
            return SpeedInputAction.Cancel;
        }

        private void RearmAfterObservedRelease()
        {
            if (!sampledMainHeld) phase = Phase.Idle;
        }
    }
}
