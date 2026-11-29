using System;

namespace SpellBrigadeMinimap.Core
{
    /// <summary>
    /// When a marker with a countdown should flash its warning colour: during the last
    /// <c>warnSeconds</c>, blinking faster as the time runs out (from <see cref="SlowHz"/> to <see cref="FastHz"/>).
    /// </summary>
    public static class TimerBlink
    {
        public const float SlowHz = 1.5f, FastHz = 5f;

        /// <summary>True while the countdown is running and has <paramref name="warnSeconds"/> or less left.</summary>
        public static bool IsWarning(float remaining, float warnSeconds)
            => warnSeconds > 0f && remaining > 0f && remaining <= warnSeconds && !float.IsNaN(remaining);

        /// <summary>Blinks per second for this much time left: slow at the start of the warning, fast at the end.</summary>
        public static float Hz(float remaining, float warnSeconds)
        {
            if (!IsWarning(remaining, warnSeconds)) return 0f;
            float left = Math.Clamp(remaining / warnSeconds, 0f, 1f);
            return FastHz + (SlowHz - FastHz) * left;
        }

        /// <summary>
        /// True when the marker should show its warning colour right now (<paramref name="now"/> in seconds).
        /// The phase counts down with the timer, so every player's minimap blinks in step for the same timer.
        /// </summary>
        public static bool ShowWarning(float now, float remaining, float warnSeconds)
        {
            if (!IsWarning(remaining, warnSeconds)) return false;
            // Integrate the frequency over the time already spent in the warning, so speeding up doesn't jump.
            // f(t) goes linearly from SlowHz at t = 0 to FastHz at t = warnSeconds (t = warnSeconds - remaining).
            float t = warnSeconds - remaining;
            double cycles = SlowHz * t + (FastHz - SlowHz) * t * t / (2.0 * warnSeconds);
            double phase = cycles - Math.Floor(cycles);
            return phase < 0.5;
        }
    }
}
