using SpellBrigadeMinimap.Core;

namespace SpellBrigadeMinimap.Tests
{
    public static class ShapeSpritesTests
    {
        public static void DiscIsWhiteInsideDarkBorderClearOutside()
        {
            var img = ShapeSprites.Disc(32, 0.12f);
            Check.Equal(new Rgba(255, 255, 255, 255), img.GetPixel(16, 16), "center");
            Check.Equal(new Rgba(20, 20, 20, 255), img.GetPixel(16, 1), "border");
            Check.Equal((byte)0, img.GetPixel(0, 0).A, "corner alpha");
        }

        public static void RingIsHollow()
        {
            var img = ShapeSprites.Ring(64, 0.05f);
            Check.Equal((byte)0, img.GetPixel(32, 32).A, "center alpha");
            Check.Equal((byte)255, img.GetPixel(32, 1).A, "rim alpha");
        }

        public static void ArrowPointsUp()
        {
            var img = ShapeSprites.Arrow(32);
            Check.Equal(new Rgba(255, 255, 255, 255), img.GetPixel(16, 16), "body");
            Check.True(img.GetPixel(16, 29).A > 0, "tip near the top");
            Check.Equal((byte)0, img.GetPixel(16, 2).A, "notch at the bottom");
        }

        public static void PointerIsADarkBubbleWithATipAtTheTop()
        {
            var img = ShapeSprites.Pointer(64);
            Rgba middle = img.GetPixel(32, (int)(64 * ShapeSprites.PointerDiscV));
            Check.True(middle.A > 200 && middle.R < 40, $"dark fill where the icon goes: {middle}");
            Check.Equal(new Rgba(255, 255, 255, 255), img.GetPixel(32, 4), "white rim at the bottom");
            Check.True(img.GetPixel(32, 60).A > 0, "tip near the top");
            Check.Equal((byte)0, img.GetPixel(14, 58).A, "clear beside the tip");
            Check.Equal((byte)0, img.GetPixel(1, 1).A, "clear corner");
        }

        public static void EveryGlyphKindHasItsOwnSymbol()
        {
            var seen = new System.Collections.Generic.List<string>();
            foreach (GlyphShape shape in System.Enum.GetValues(typeof(GlyphShape)))
            {
                var img = ShapeSprites.GlyphKind(48, shape);
                int opaque = 0;
                var bits = new System.Text.StringBuilder();
                for (int y = 0; y < 48; y += 3)
                    for (int x = 0; x < 48; x += 3)
                    {
                        bool on = img.GetPixel(x, y).A > 128;
                        if (on) opaque++;
                        bits.Append(on ? '1' : '0');
                    }
                Check.True(opaque > 20 && opaque < 230, $"{shape}: drawn but not a full square ({opaque} of 256 samples)");
                Check.Equal((byte)0, img.GetPixel(0, 0).A, $"{shape}: clear corner");
                Check.True(!seen.Contains(bits.ToString()), $"{shape}: looks like another kind");
                seen.Add(bits.ToString());
            }
        }

        public static void HealGlyphIsAWhitePlus()
        {
            var img = ShapeSprites.GlyphKind(48, GlyphShape.Heal);
            Check.Equal(new Rgba(255, 255, 255, 255), img.GetPixel(24, 24), "white middle");
            Check.Equal((byte)0, img.GetPixel(8, 8).A, "clear between the arms");
        }

        public static void EmptyGlyphIsARingOfStonesAroundASlab()
        {
            var img = ShapeSprites.GlyphStone(96);
            Rgba slab = img.GetPixel(60, 40);
            Check.True(slab.A > 200 && slab.G > slab.R && slab.G > slab.B, $"mossy slab inside: {slab}");
            Rgba block = img.GetPixel(55, 88);
            Check.True(block.A == 255 && block.G > 80, $"stone block in the ring: {block}");
            Check.Equal((byte)0, img.GetPixel(1, 1).A, "clear corner");
            var glow = ShapeSprites.GlyphGlow(96);
            Check.Equal((byte)0, glow.GetPixel(48, 48).A, "the glow is only the blocks");
            Check.True(glow.GetPixel(55, 88).A > 200, "glowing block");
        }

        public static void GlyphStonesGoClockwiseFromTheTop()
        {
            // (55, 88) is the block just right of 12 o'clock, the first to go; (40, 88) the one just left, the last.
            var eleven = ShapeSprites.GlyphStone(96, 11);
            Check.Equal((byte)0, eleven.GetPixel(55, 88).A, "first block gone");
            Check.True(eleven.GetPixel(40, 88).A == 255, "last block still there");
            Check.True(eleven.GetPixel(60, 40).A > 200, "slab stays");
            var one = ShapeSprites.GlyphGlow(96, 1);
            Check.True(one.GetPixel(40, 88).A > 200, "only the last block glows");
            Check.Equal((byte)0, one.GetPixel(88, 48).A, "3 o'clock block gone");
            Check.Equal((byte)0, one.GetPixel(8, 48).A, "9 o'clock block gone");
            var filling = ShapeSprites.GlyphStone(96, 1, filling: true);
            Check.True(filling.GetPixel(55, 88).A == 255, "filling: the first block comes first");
            Check.Equal((byte)0, filling.GetPixel(40, 88).A, "filling: the last block comes last");
            var quarter = ShapeSprites.GlyphGlow(96, 3, filling: true);
            Check.True(quarter.GetPixel(88, 52).A > 200, "filling: a quarter reaches 3 o'clock");
            Check.Equal((byte)0, quarter.GetPixel(8, 48).A, "filling: not 9 o'clock yet");
        }

        public static void BezelLooksLikeTheGameHudRings()
        {
            var img = ShapeSprites.Bezel(200);
            Check.Equal((byte)0, img.GetPixel(100, 100).A, "open center");
            Check.Equal((byte)0, img.GetPixel(2, 2).A, "clear outside the circle");
            Rgba ring = img.GetPixel(100, 195);
            Check.True(ring.A == 255 && ring.R < 30, $"opaque near-black ring: {ring}");
            Rgba lightBottom = img.GetPixel(100, 11), lightTop = img.GetPixel(100, 188);
            Check.True(lightBottom.R > 150 && lightTop.R < 60, $"cream rim light along the bottom only: bottom {lightBottom}, top {lightTop}");
            Rgba shadow = img.GetPixel(100, 182);
            Check.True(shadow.A > 0 && shadow.A < 255 && shadow.R < 40, $"soft dark inner shadow: {shadow}");
        }

        public static void BurstIsAYellowStarWithADeeperCenter()
        {
            var img = ShapeSprites.Burst(64);
            Check.Equal((byte)0, img.GetPixel(2, 2).A, "clear corner");
            Rgba center = img.GetPixel(32, 32);
            Check.True(center.A == 255 && center.R > 200 && center.G > 120 && center.G < 170 && center.B < 60, $"deep yellow center: {center}");
            Rgba ray = img.GetPixel(39, 49);
            Check.True(ray.A == 255 && ray.R > 240 && ray.G > 190, $"yellow ray: {ray}");
            Check.Equal((byte)0, img.GetPixel(32, 58).A, "clear between two rays");
        }

        public static void BurstCanBeDrawnInOtherColours()
        {
            var img = ShapeSprites.Burst(64, new Rgba(150, 152, 158), new Rgba(112, 114, 120));
            Check.Equal(new Rgba(112, 114, 120), img.GetPixel(32, 32), "grey center");
            Check.Equal(new Rgba(150, 152, 158), img.GetPixel(39, 49), "grey ray");
        }

        public static void BossSkullIsAWhiteSkullOnADarkBadgeWithARing()
        {
            var img = ShapeSprites.BossSkull(64, new Rgba(222, 58, 58));
            Check.Equal((byte)0, img.GetPixel(2, 2).A, "clear corner");
            Check.Equal(new Rgba(222, 58, 58), img.GetPixel(32, 59), "red ring");
            Rgba cranium = img.GetPixel(32, 42);
            Check.True(cranium.R > 220 && cranium.G > 220, $"bone-white skull: {cranium}");
            Rgba eye = img.GetPixel(27, 33), badge = img.GetPixel(10, 32);
            Check.True(eye.R < 40 && badge.R < 40, $"dark eye {eye} and badge {badge}");
        }

        public static void GhostIsAWhiteGhostWithDarkEyesAndAWavyHem()
        {
            var img = ShapeSprites.Ghost(64);
            Check.Equal((byte)0, img.GetPixel(2, 62).A, "clear top corner");
            Rgba body = img.GetPixel(32, 24);
            Check.True(body.A == 255 && body.R > 230, $"white body (tinted by the player's colour): {body}");
            Rgba eye = img.GetPixel(24, 37);
            Check.True(eye.R < 40, $"dark eye: {eye}");
            Check.True(img.GetPixel(32, 8).A > 0 && img.GetPixel(24, 8).A == 0, "wavy hem: a scallop in the middle, a notch between scallops");
        }

        public static void PortalIsAnOvalRingWithAFaintCenter()
        {
            var img = ShapeSprites.Portal(64);
            Check.Equal((byte)0, img.GetPixel(2, 32).A, "clear at the sides");
            Rgba center = img.GetPixel(32, 32);
            Check.True(center.A > 0 && center.A < 160, $"see-through center: {center}");
            Rgba ring = img.GetPixel(32, 57);
            Check.True(ring.A == 255 && ring.R > 200, $"white ring at the top: {ring}");
        }

        public static void TornadoIsAFunnelWideAtTheTop()
        {
            var img = ShapeSprites.Tornado(64);
            Check.Equal((byte)0, img.GetPixel(2, 2).A, "clear bottom corner");
            Rgba top = img.GetPixel(14, 54), tip = img.GetPixel(14, 10);
            Check.True(top.A == 255 && top.R > 150, $"wide light funnel at the top: {top}");
            Check.Equal((byte)0, tip.A, "narrow at the bottom");
        }

        public static void DiamondHasClearCorners()
        {
            var img = ShapeSprites.Diamond(32, 0.1f);
            Check.Equal(new Rgba(255, 255, 255, 255), img.GetPixel(16, 16), "center");
            Check.Equal((byte)0, img.GetPixel(1, 1).A, "corner alpha");
        }
    }
}
