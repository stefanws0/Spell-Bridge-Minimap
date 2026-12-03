using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SpellBrigadeMinimap
{
    /// <summary>
    /// The things of one kind that exist right now, noted the moment the game creates them (a hook on the kind's
    /// Awake) instead of searching the whole level for them again and again. One search walks every object the game
    /// has loaded (hundreds of thousands in a run): about 4 ms on a fast PC and a dropped frame on a slower one.
    ///
    /// Until the hook has proved itself, a search now and then checks that it missed nothing; if it ever did, or
    /// the hook could not be put on, this kind goes back to being searched for.
    /// </summary>
    internal sealed class Live<T> where T : Behaviour
    {
        public readonly string What;
        readonly List<T> items = new List<T>();
        readonly HashSet<IntPtr> known = new HashSet<IntPtr>();
        readonly bool appearsMidRun;
        public bool Hooked, Broken, Trusted;
        int delivered, checksLeft;
        float nextSearch, nextCheck;

        /// <summary>Whole-level searches made for this kind (for the log and the self-test).</summary>
        public int Searches { get; private set; }

        public Live(string what, bool appearsMidRun)
        {
            What = what;
            this.appearsMidRun = appearsMidRun;
        }

        public void Add(T x)
        {
            try
            {
                if (x == null) return;
                if (known.Add(x.Pointer))
                {
                    items.Add(x);
                    delivered++;
                }
            }
            catch { /* never let a hook break the game's own Awake */ }
        }

        /// <summary>A new run: the level's own pieces are checked a few times while it loads.</summary>
        public void NewRun(float now, float stagger)
        {
            nextSearch = 0f;
            nextCheck = now + 3f + stagger;
            checksLeft = 3;
        }

        /// <summary>
        /// Every one that still exists (active or not). <paramref name="fallbackSeconds"/>: how often to search when
        /// there is no working hook.
        /// </summary>
        public List<T> All(float now, float fallbackSeconds)
        {
            if (!Hooked || Broken)
            {
                if (now >= nextSearch)
                {
                    nextSearch = now + fallbackSeconds;
                    Search(false);
                }
            }
            else if (!Trusted && now >= nextCheck && (checksLeft > 0 || appearsMidRun))
            {
                // early checks 3, 15 and 60 s into the run; kinds that turn up mid-run stay checked once a minute
                // until the hook has delivered one and a check found nothing missed
                nextCheck = now + (checksLeft == 3 ? 12f : checksLeft == 2 ? 45f : 60f);
                if (checksLeft > 0) checksLeft--;
                Search(true);
            }

            for (int i = items.Count - 1; i >= 0; i--)
            {
                var x = items[i];
                bool gone;
                try { gone = x == null; }
                catch { gone = true; }
                if (!gone) continue;
                try { known.Remove(x.Pointer); } catch { }
                items.RemoveAt(i);
            }
            return items;
        }

        /// <summary>The ones that are switched on right now (what a search of the level would have returned).</summary>
        public void Active(float now, float fallbackSeconds, List<T> into)
        {
            into.Clear();
            var all = All(now, fallbackSeconds);
            for (int i = 0; i < all.Count; i++)
            {
                try { if (all[i].isActiveAndEnabled) into.Add(all[i]); }
                catch { /* destroyed this very frame */ }
            }
        }

        void Search(bool checking)
        {
            Searches++;
            int missed = 0;
            try
            {
                var found = UnityEngine.Object.FindObjectsOfType<T>();
                for (int i = 0; i < found.Length; i++)
                {
                    var x = found[i];
                    if (x == null) continue;
                    if (known.Add(x.Pointer))
                    {
                        items.Add(x);
                        missed++;
                    }
                }
            }
            catch (Exception e) { LogOnce.Error("finding " + What, e); return; }
            if (!checking) return;
            if (missed > 0)
            {
                Broken = true;
                Mod.Log.LogWarning($"{What}: {missed} existed that the creation hook did not report; searching the level for them instead from now on.");
            }
            else if (delivered > 0)
            {
                Trusted = true;
                Spawned.Proved(this);
            }
        }
    }

    /// <summary>The kinds the map tracks, and their hooks.</summary>
    internal static class Spawned
    {
        public static readonly Live<ObjectiveManagerBase> Objectives = new Live<ObjectiveManagerBase>("objectives", true);
        public static readonly Live<HuntTarget> HuntTargets = new Live<HuntTarget>("hunt targets", true);
        public static readonly Live<Tornado> Tornadoes = new Live<Tornado>("tornadoes", true);
        public static readonly Live<JellyfishEventEnemyController> Jellyfish = new Live<JellyfishEventEnemyController>("jellyfish", true);
        public static readonly Live<JellyfishDamageTrail> JellyTrails = new Live<JellyfishDamageTrail>("jellyfish trails", true);
        public static readonly Live<PortalOrchestrator> PortalOrchestrators = new Live<PortalOrchestrator>("portal sets", false);
        public static readonly Live<Portal> Portals = new Live<Portal>("portals", false);
        public static readonly Live<MagicCircleController> CircleControllers = new Live<MagicCircleController>("glyph sets", false);
        public static readonly Live<MagicCircle> Circles = new Live<MagicCircle>("glyphs", false);

        static string gameKey = "";

        static void OnObjective(ObjectiveManagerBase __instance) => Objectives.Add(__instance);
        static void OnHuntTarget(HuntTarget __instance) => HuntTargets.Add(__instance);
        static void OnTornado(Tornado __instance) => Tornadoes.Add(__instance);
        static void OnJellyfish(JellyfishEventEnemyController __instance) => Jellyfish.Add(__instance);
        static void OnJellyTrail(JellyfishDamageTrail __instance) => JellyTrails.Add(__instance);
        static void OnPortalOrchestrator(PortalOrchestrator __instance) => PortalOrchestrators.Add(__instance);
        static void OnPortal(Portal __instance) => Portals.Add(__instance);
        static void OnCircleController(MagicCircleController __instance) => CircleControllers.Add(__instance);
        static void OnCircle(MagicCircle __instance) => Circles.Add(__instance);

        /// <summary>Puts the hooks on (once, when the plugin loads: before any level exists).</summary>
        public static void Install()
        {
            if (!Mod.Settings.TrackCreation.Value)
            {
                Mod.Log.LogInfo("Creation hooks are off in the config: the map searches the level for its pieces.");
                return;
            }

            try { gameKey = Application.version + "/" + Application.unityVersion; }
            catch { gameKey = "?"; }
            var proved = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                var parts = (Mod.Settings.ProvedHooks.Value ?? "").Split('|');
                if (parts.Length == 2 && parts[0] == gameKey)
                    foreach (var name in parts[1].Split(',')) if (name.Length > 0) proved.Add(name);
            }
            catch { }

            var harmony = new Harmony(Plugin.Guid + ".spawned");
            int on = 0, total = 0;
            Hook(harmony, Objectives, nameof(OnObjective), proved, ref on, ref total);
            Hook(harmony, HuntTargets, nameof(OnHuntTarget), proved, ref on, ref total);
            Hook(harmony, Tornadoes, nameof(OnTornado), proved, ref on, ref total);
            Hook(harmony, Jellyfish, nameof(OnJellyfish), proved, ref on, ref total);
            Hook(harmony, JellyTrails, nameof(OnJellyTrail), proved, ref on, ref total);
            Hook(harmony, PortalOrchestrators, nameof(OnPortalOrchestrator), proved, ref on, ref total);
            Hook(harmony, Portals, nameof(OnPortal), proved, ref on, ref total);
            Hook(harmony, CircleControllers, nameof(OnCircleController), proved, ref on, ref total);
            Hook(harmony, Circles, nameof(OnCircle), proved, ref on, ref total);
            Mod.Log.LogInfo($"Creation hooks: {on} of {total} on ({proved.Count} proved in an earlier session); the rest are searched for.");
        }

        static void Hook<T>(Harmony harmony, Live<T> live, string postfix, HashSet<string> proved, ref int on, ref int total) where T : Behaviour
        {
            total++;
            try
            {
                var awake = AccessTools.Method(typeof(T), "Awake");
                if (awake == null) throw new MissingMethodException(typeof(T).Name, "Awake");
                harmony.Patch(awake, postfix: new HarmonyMethod(typeof(Spawned).GetMethod(postfix, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
                live.Hooked = true;
                live.Trusted = proved.Contains(live.What) || proved.Count >= 3;
                on++;
            }
            catch (Exception e)
            {
                Mod.Log.LogWarning($"No creation hook for {live.What} ({e.GetType().Name}: {e.Message}); they are searched for instead.");
            }
        }

        /// <summary>A hook proved itself: remembered for this game version, so later sessions skip the checks.</summary>
        public static void Proved<T>(Live<T> live) where T : Behaviour
        {
            try
            {
                var names = new List<string>();
                Collect(Objectives, names); Collect(HuntTargets, names); Collect(Tornadoes, names);
                Collect(Jellyfish, names); Collect(JellyTrails, names); Collect(PortalOrchestrators, names);
                Collect(Portals, names); Collect(CircleControllers, names); Collect(Circles, names);
                // Three kinds proved: the hooks work in this game version, so the kinds that have not turned up
                // yet (tornadoes, jellyfish...) are trusted too and no longer searched for once a minute.
                if (names.Count >= 3 && !allTrusted)
                {
                    allTrusted = true;
                    TrustRest(Objectives); TrustRest(HuntTargets); TrustRest(Tornadoes); TrustRest(Jellyfish);
                    TrustRest(JellyTrails); TrustRest(PortalOrchestrators); TrustRest(Portals);
                    TrustRest(CircleControllers); TrustRest(Circles);
                }

                Mod.Settings.ProvedHooks.Value = gameKey + "|" + string.Join(",", names);
                Mod.Log.LogInfo($"Creation hook for {live.What} checked against a search of the level: nothing missed.");
            }
            catch { }
        }

        static bool allTrusted;

        static void TrustRest<T>(Live<T> live) where T : Behaviour
        {
            if (live.Hooked && !live.Broken) live.Trusted = true;
        }

        static void Collect<T>(Live<T> live, List<string> names) where T : Behaviour
        {
            if (live.Trusted) names.Add(live.What);
        }

        public static void NewRun(float now)
        {
            Objectives.NewRun(now, 0f);
            Portals.NewRun(now, 0.7f);
            Circles.NewRun(now, 1.4f);
            PortalOrchestrators.NewRun(now, 2.1f);
            CircleControllers.NewRun(now, 2.8f);
            HuntTargets.NewRun(now, 3.5f);
            Tornadoes.NewRun(now, 4.2f);
            Jellyfish.NewRun(now, 4.9f);
            JellyTrails.NewRun(now, 5.6f);
        }

        /// <summary>For the log: how many whole-level searches the tracked kinds needed.</summary>
        public static int Searches =>
            Objectives.Searches + HuntTargets.Searches + Tornadoes.Searches + Jellyfish.Searches + JellyTrails.Searches
            + PortalOrchestrators.Searches + Portals.Searches + CircleControllers.Searches + Circles.Searches;
    }
}
