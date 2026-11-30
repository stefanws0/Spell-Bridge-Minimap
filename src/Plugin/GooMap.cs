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
        const int Scale = 3, Size = Cells * Scale;
        const float GooThreshold = 0.35f;
        static readonly Rgba Edge = new Rgba(28, 22, 36, 255);

        readonly bool[,] goo = new bool[Cells, Cells];
        readonly PixelBuffer pixels = new PixelBuffer(Size, Size);
        Texture2D texture;
        float nextRefresh;
        IntPtr lastZone;
        bool broken;

        /// <summary>The goo left, as a white image (alpha = goo); null if it can't be read.</summary>
        public Sprite Sprite { get; private set; }

        /// <summary>Re-reads the goo every <see cref="RefreshSeconds"/>. False if it can't be shown (draw a plain fill then).</summary>
        /// <summary>True if output pixel (x, y) is goo; outside the patch counts as no goo.</summary>
        bool Goo(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size && goo[x / Scale, y / Scale];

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
                    goo[x, y] = zone.GetSludgeFactor(at, query) >= GooThreshold;
                }
            // Solid goo with a dark edge (like the minimap's icons), so it reads on any ground; cleaned ground is clear.
            pixels.Clear();
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int gx = x / Scale, gy = y / Scale;
                    if (!goo[gx, gy]) continue;
                    bool edge = !Goo(x - 1, y) || !Goo(x + 1, y) || !Goo(x, y - 1) || !Goo(x, y + 1);
                    pixels.SetPixel(x, y, edge ? Edge : Rgba.White);
                }
            if (texture == null)
            {
                texture = SpriteFactory.ToTexture(pixels, FilterMode.Bilinear, keepReadable: true);
                Sprite = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f);
                Sprite.hideFlags = HideFlags.HideAndDontSave;
            }
            else SpriteFactory.Upload(texture, pixels, keepReadable: true);
        }
    }
}
