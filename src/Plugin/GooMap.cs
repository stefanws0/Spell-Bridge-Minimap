using System;
using SpellBrigadeMinimap.Core;
using UnityEngine;

namespace SpellBrigadeMinimap
{
    /// <summary>
    /// Where the clean objective's goo is still left: its square patch sampled on a small grid with the game's own
    /// sludge check (<see cref="CleanObjectiveZone.GetSludgeFactor"/>), a few times a second, into a white image the
    /// minimap tints in the goo's colour. Cleaned ground goes see-through, so the map shows what's left to clean.
    /// </summary>
    internal sealed class GooMap
    {
        const int Cells = 28;
        const float RefreshSeconds = 0.4f;
        const byte FullAlpha = 255;

        readonly PixelBuffer pixels = new PixelBuffer(Cells, Cells);
        Texture2D texture;
        float nextRefresh;
        IntPtr lastZone;
        bool broken;

        /// <summary>The goo left, as a white image (alpha = goo); null if it can't be read.</summary>
        public Sprite Sprite { get; private set; }

        /// <summary>Re-reads the goo every <see cref="RefreshSeconds"/>. False if it can't be shown (draw a plain fill then).</summary>
        public bool Update(CleanObjectiveZone zone, in ObjectiveZone box, float now)
        {
            if (broken || zone == null) return false;
            if (zone.Pointer != lastZone)
            {
                lastZone = zone.Pointer;
                nextRefresh = 0f;
            }
            if (now < nextRefresh) return Sprite != null;
            nextRefresh = now + RefreshSeconds;
            try
            {
                Sample(zone, box);
                return true;
            }
            catch (Exception e)
            {
                broken = true;
                LogOnce.Error("reading where the goo is left", e);
                return false;
            }
        }

        void Sample(CleanObjectiveZone zone, in ObjectiveZone box)
        {
            float turn = box.Turn * Mathf.Deg2Rad, s = Mathf.Sin(turn), c = Mathf.Cos(turn);
            float cellX = box.Size.X / Cells, cellZ = box.Size.Y / Cells;
            float query = Mathf.Max(cellX, cellZ) * 0.5f;
            for (int y = 0; y < Cells; y++)
                for (int x = 0; x < Cells; x++)
                {
                    // The cell's middle in the box's own frame, turned like the box (Unity's Y rotation) into the world.
                    float lx = (x + 0.5f) * cellX - box.Size.X * 0.5f, lz = (y + 0.5f) * cellZ - box.Size.Y * 0.5f;
                    var at = new Vector3(box.World.x + lx * c + lz * s, box.World.y, box.World.z - lx * s + lz * c);
                    float f = Mathf.Clamp01(zone.GetSludgeFactor(at, query));
                    pixels.SetPixel(x, y, new Rgba(255, 255, 255, (byte)(f * FullAlpha)));
                }
            if (texture == null)
            {
                texture = SpriteFactory.ToTexture(pixels, FilterMode.Bilinear, keepReadable: true);
                Sprite = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, Cells, Cells), new Vector2(0.5f, 0.5f), 100f);
                Sprite.hideFlags = HideFlags.HideAndDontSave;
            }
            else SpriteFactory.Upload(texture, pixels, keepReadable: true);
        }
    }
}
