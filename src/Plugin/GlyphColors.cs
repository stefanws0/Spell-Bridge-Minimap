using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpellBrigadeMinimap
{
    /// <summary>
    /// The colour the game gives each kind of swamp glyph, read from a lit glyph's own materials (their emission or
    /// tint colour, whichever is the most vivid), once per kind per run. Null until a glyph of that kind has been
    /// switched on, or if its materials have no vivid colour; the minimap then uses its own colour for the kind.
    /// </summary>
    internal static class GlyphColors
    {
        static readonly Dictionary<int, Color?> byKind = new Dictionary<int, Color?>();
        static readonly Dictionary<int, (int tries, float next)> retries = new Dictionary<int, (int, float)>();
        const int MaxTries = 5;
        const float RetrySeconds = 2f;
        static readonly string[] Properties = { "_EmissionColor", "_BaseColor", "_Color", "_TintColor", "_MainColor" };
        const float MinSaturation = 0.35f;

        public static void Reset()
        {
            byKind.Clear();
            retries.Clear();
        }

        public static Color? Of(MagicCircle circle)
        {
            int kind = (int)circle.magicCircleType;
            if (byKind.TryGetValue(kind, out var known)) return known;
            // Not found yet: look again now and then (its materials may only light up once it's switched on).
            float now = Time.unscaledTime;
            retries.TryGetValue(kind, out var retry);
            if (retry.tries >= MaxTries || now < retry.next) return null;
            retries[kind] = (retry.tries + 1, now + RetrySeconds);
            Color? best = null;
            float bestScore = 0f;
            string from = null;
            try
            {
                var renderers = circle.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    var m = r != null ? r.sharedMaterial : null;
                    if (m == null) continue;
                    foreach (var prop in Properties)
                    {
                        if (!m.HasProperty(prop)) continue;
                        Color c = m.GetColor(prop);
                        // Emission colours are often over 1 (HDR): scale back to the brightest channel.
                        float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        if (max < 0.05f) continue;
                        c = new Color(c.r / max, c.g / max, c.b / max, 1f);
                        Color.RGBToHSV(c, out _, out float sat, out _);
                        if (sat < MinSaturation || sat <= bestScore) continue;
                        bestScore = sat;
                        best = c;
                        from = $"{r.name}/{m.name}.{prop}";
                    }
                }
            }
            catch (Exception e) { LogOnce.Error("reading a glyph's colour", e); }
            if (best.HasValue)
            {
                byKind[kind] = best;
                Mod.Log.LogInfo($"Glyph {circle.magicCircleType}: colour ({best.Value.r:0.##}, {best.Value.g:0.##}, {best.Value.b:0.##}) from {from}.");
            }
            else if (retry.tries + 1 >= MaxTries)
                Mod.Log.LogInfo($"Glyph {circle.magicCircleType}: no vivid colour in its materials; using the minimap's own.");
            return best;
        }
    }
}
