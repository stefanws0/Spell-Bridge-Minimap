using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Unity.IL2CPP;
using UnityEngine;

namespace SpellBrigadeMinimap
{
    /// <summary>A pickup from the Trinkets mod, lying on the ground.</summary>
    internal struct TrinketDot
    {
        /// <summary>Same on every player's game (from the host's trinket id), for shared discovery.</summary>
        public ulong Key;
        public Vector3 World;
        public Color Color;
        /// <summary>Trinkets' cream glyph, tinted with <see cref="Color"/> on the map; null draws a coloured dot.</summary>
        public Sprite Icon;
        public string Name;
    }

    /// <summary>
    /// Reads the Trinkets mod's pickups by reflection when that mod is loaded (soft dependency: the minimap works the
    /// same without it). Trinkets (once it has TrinketsApi) has the public static <c>SpellBrigadeTrinkets.TrinketsApi.Pickups(ids,
    /// positions, colors, icons, names)</c>, which lists every trinket on the ground, any new kind (like the coin)
    /// included.
    /// </summary>
    internal sealed class TrinketsBridge
    {
        /// <summary>Trinkets' BepInEx plugin id (Plugin.cs lists it as an optional dependency, so it loads first).</summary>
        public const string PluginGuid = "com.stefanws0.spellbrigadetrinkets";

        /// <summary>Bit 62: apart from network ids (small) and position keys (bit 63).</summary>
        const ulong KeyTag = 0x4000000000000000UL;

        bool resolved, available;
        MethodInfo pickups;
        readonly List<int> ids = new List<int>();
        readonly List<Vector3> positions = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Sprite> icons = new List<Sprite>();
        readonly List<string> names = new List<string>();
        object[] args;

        public static ulong KeyOf(int id) => KeyTag | (uint)id;

        public void Collect(List<TrinketDot> output)
        {
            output.Clear();
            if (!resolved) Resolve();
            if (!available) return;
            try
            {
                int n = (int)pickups.Invoke(null, args);
                for (int i = 0; i < n && i < ids.Count; i++)
                {
                    var c = colors[i];
                    c.a = 1f;
                    output.Add(new TrinketDot
                    {
                        Key = KeyOf(ids[i]),
                        World = positions[i],
                        Color = c,
                        Icon = icons[i],
                        Name = names[i],
                    });
                }
            }
            catch (Exception e)
            {
                available = false;
                LogOnce.Error("reading Trinkets pickups (trinkets turned off on the map)", e);
            }
        }

        void Resolve()
        {
            resolved = true;
            Assembly asm = null;
            if (IL2CPPChainloader.Instance.Plugins.TryGetValue(PluginGuid, out var info) && info.Instance != null)
                asm = info.Instance.GetType().Assembly;
            if (asm == null)
            {
                Mod.Log.LogInfo("Trinkets isn't installed; no trinkets on the map.");
                return;
            }
            pickups = asm.GetType("SpellBrigadeTrinkets.TrinketsApi")?.GetMethod("Pickups", BindingFlags.Public | BindingFlags.Static,
                null, new[] { ids.GetType(), positions.GetType(), colors.GetType(), icons.GetType(), names.GetType() }, null);
            available = pickups != null && pickups.ReturnType == typeof(int);
            if (available)
            {
                args = new object[] { ids, positions, colors, icons, names };
                Mod.Log.LogInfo("Trinkets found; showing its pickups.");
            }
            else LogOnce.Warn("trinkets-shape", "Trinkets is installed but has no TrinketsApi.Pickups (needs a newer Trinkets); no trinkets on the map.");
        }
    }
}
