using SpellBrigadeMinimap.Core;

namespace SpellBrigadeMinimap.Tests
{
    public static class TimerBlinkTests
    {
        public static void WarnsOnlyInTheLastSeconds()
        {
            Check.True(!TimerBlink.IsWarning(20f, 10f), "plenty of time left");
            Check.True(TimerBlink.IsWarning(10f, 10f), "at the start of the warning");
            Check.True(TimerBlink.IsWarning(0.1f, 10f), "almost out");
            Check.True(!TimerBlink.IsWarning(0f, 10f), "done");
            Check.True(!TimerBlink.IsWarning(-1f, 10f), "past it");
            Check.True(!TimerBlink.IsWarning(float.NaN, 10f), "no timer");
            Check.True(!TimerBlink.IsWarning(5f, 0f), "warning turned off");
        }

        public static void BlinksFasterAsTimeRunsOut()
        {
            Check.Near(TimerBlink.SlowHz, TimerBlink.Hz(10f, 10f), "slow at the start");
            Check.Near(TimerBlink.FastHz, TimerBlink.Hz(0.0001f, 10f), "fast at the end", 0.01f);
            Check.True(TimerBlink.Hz(3f, 10f) > TimerBlink.Hz(7f, 10f), "faster later");
            Check.Near(0f, TimerBlink.Hz(30f, 10f), "not blinking outside the warning");
        }

        public static void AlternatesBetweenColours()
        {
            int on = 0, flips = 0;
            bool last = TimerBlink.ShowWarning(0f, 10f, 10f);
            for (float r = 10f; r > 0.01f; r -= 0.01f)
            {
                bool w = TimerBlink.ShowWarning(0f, r, 10f);
                if (w) on++;
                if (w != last) flips++;
                last = w;
            }
            Check.True(on > 300 && on < 700, $"about half the time in the warning colour: {on} of ~1000");
            // About (1.5 + 5) / 2 * 10 = 32.5 blinks, two flips each.
            Check.True(flips > 55 && flips < 75, $"blinks: {flips} flips");
            Check.True(!TimerBlink.ShowWarning(0f, 20f, 10f), "normal colour before the warning");
        }
    }
}
