using System;

namespace SailwindFastForward
{
    // Only restore a speed we actually set. Never overwrite a pause or native sleep.
    internal sealed class SpeedOwnership
    {
        // Every supported speed, in ascending order. The cycle relies on that order.
        internal static readonly int[] Speeds = { 2, 3, 4, 5, 6, 7, 8, 16, 32 };
        // The cycle before speeds became selectable: 1x, then doubling up to the maximum.
        internal static bool DefaultCycleSpeed(int speed) => speed == 2 || speed == 4 || speed == 8 || speed == 16;

        private readonly Func<int, bool> includedInCycle;
        internal float SelectedSpeed { get; private set; } = 1f;
        internal bool Active => SelectedSpeed > 1f;

        internal SpeedOwnership(Func<int, bool> includedInCycle = null)
        {
            this.includedInCycle = includedInCycle ?? DefaultCycleSpeed;
        }

        private static bool Supported(int speed) => Array.IndexOf(Speeds, speed) >= 0;

        internal bool TrySelect(float current, int requested)
        {
            if (!Supported(requested) || current != SelectedSpeed)
                return false;
            SelectedSpeed = requested;
            return true;
        }

        // Step to the next enabled speed below the maximum. The maximum is always part of the cycle.
        internal bool TryCycle(float current, int maximum)
        {
            if (!Supported(maximum) || current != SelectedSpeed)
                return false;
            float next = 1f;
            if (SelectedSpeed < maximum)
            {
                next = maximum;
                foreach (int speed in Speeds)
                {
                    if (speed > SelectedSpeed && speed < maximum && includedInCycle(speed))
                    {
                        next = speed;
                        break;
                    }
                }
            }
            SelectedSpeed = next;
            return true;
        }

        internal bool Release(float current, bool externallyOwned = false)
        {
            bool restore = Active && !externallyOwned && current == SelectedSpeed;
            SelectedSpeed = 1f;
            return restore;
        }

        internal bool TryLimit(float current, int maximum)
        {
            if ((maximum != 1 && !Supported(maximum)) ||
                !Active || current != SelectedSpeed || SelectedSpeed <= maximum)
                return false;
            SelectedSpeed = maximum;
            return true;
        }
    }
}
