using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpellBrigadeMinimap
{
    /// <summary>
    /// The game's own icon for what each swamp glyph does. The game has no icon for the glyphs themselves, so
    /// these are its stat and element icons for the same effect, e.g. <c>ui_stat_icon_move_speed</c> for a move
    /// speed glyph. They're found among the sprites the game has loaded, looked through at most every few seconds,
    /// a few times per level. Null until found; the minimap then draws its own symbol for the kind.
    /// </summary>
    internal static class GlyphIcons
    {
        // By MagicCircleType: MoveSpeedBuff, FireRateBuff, Heal, ApplyAcid, ApplyIce, ApplyDamage, ApplyDark.
        static readonly string[][] Names =
        {
            new[] { "ui_stat_icon_move_speed", "improvement_icon_movespeed", "ps_pickupbuff_icon_movementspeed", "upgrade_icon_movementspeed" },
            new[] { "ui_stat_icon_firerate", "improvement_icon_firerate", "ps_pickupbuff_icon_firerate", "upgrade_icon_firerate" },
            new[] { "ui_stat_icon_health_regeneration", "improvement_icon_healthregeneration", "upgrade_icon_healthregeneration" },
            new[] { "ui_stat_icon_element_acid", "ui_reward_element_acid" },
            new[] { "ui_stat_icon_element_ice", "ui_reward_element_ice" },
            new[] { "ui_stat_icon_damage", "improvement_icon_damage", "upgrade_icon_damage" },
            new[] { "ui_stat_icon_element_dark", "ui_reward_element_dark" },
        };

        const float SweepSeconds = 5f;
        const int MaxSweepsPerLevel = 4;
        static readonly Dictionary<string, Sprite> found = new Dictionary<string, Sprite>();
        static readonly HashSet<string> wanted = new HashSet<string>();
        static readonly Sprite[] byKind = new Sprite[Names.Length];
        static float nextSweep;
        static int sweeps;

        static GlyphIcons()
        {
            foreach (var names in Names) foreach (var n in names) wanted.Add(n);
        }

        public static void Reset()
        {
            found.Clear();
            Array.Clear(byKind, 0, byKind.Length);
            nextSweep = 0f;
            sweeps = 0;
        }

        /// <summary>The game's icon for what a glyph of this kind does, or null if it isn't loaded (yet).</summary>
        public static Sprite For(MagicCircleType type)
        {
            int kind = (int)type;
            if (kind < 0 || kind >= Names.Length) return null;
            var s = byKind[kind];
            if (s != null) return s;
            Sweep();
            foreach (var name in Names[kind])
                if (found.TryGetValue(name, out s) && s != null)
                {
                    byKind[kind] = s;
                    Mod.Log.LogInfo($"Glyph {type}: drawn with the game's icon {name}.");
                    return s;
                }
            return null;
        }

        static void Sweep()
        {
            float now = Time.unscaledTime;
            if (sweeps >= MaxSweepsPerLevel || now < nextSweep) return;
            nextSweep = now + SweepSeconds;
            sweeps++;
            try
            {
                var all = Resources.FindObjectsOfTypeAll<Sprite>();
                for (int i = 0; i < all.Length; i++)
                {
                    var s = all[i];
                    if (s == null) continue;
                    string name = s.name;
                    if (name != null && wanted.Contains(name) && !found.ContainsKey(name)) found[name] = s;
                }
                Mod.Log.LogInfo($"Glyph effect icons: {found.Count} of {wanted.Count} known after looking through {all.Length} loaded sprites.");
            }
            catch (Exception e) { LogOnce.Error("looking for the game's effect icons", e); }
        }
    }
}
