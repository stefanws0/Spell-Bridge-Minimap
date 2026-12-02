using BepInEx.Configuration;

namespace SpellBrigadeMinimap
{
    internal enum ScreenCorner { TopLeft, TopRight, BottomLeft, BottomRight }
    internal enum MapShape { Round, Square }
    internal enum MapStyle { Pixelated, Flat }
    /// <summary>Which off-map objectives get a pointer on the minimap's rim.</summary>
    internal enum EdgePointerMode { GameOnly, Objectives, Everything }

    internal sealed class MinimapConfig
    {
        public readonly ConfigEntry<bool> Enabled;
        public readonly ConfigEntry<string> ToggleKey, ZoomInKey, ZoomOutKey;
        public readonly ConfigEntry<ScreenCorner> Corner;
        public readonly ConfigEntry<MapShape> Shape;
        public readonly ConfigEntry<MapStyle> Style;
        public readonly ConfigEntry<bool> HighlightObstacles, TrimOutsideArena, PaintFromGameView, LiftDarkGround;
        public readonly ConfigEntry<string> ObstacleKeywords, TintKeywords;
        public readonly ConfigEntry<float> Size, Margin, BottomOffset, Opacity;
        public readonly ConfigEntry<float> Radius, MinRadius, MaxRadius, BigEnemyHealth, HeavyEnemyHealth;
        public readonly ConfigEntry<bool> RotateWithCamera, AvoidGameHud;
        public readonly ConfigEntry<bool> ShowEnemies, ShowObjectives, ShowPickups, ShowTrinkets, ShowTeammates, ShowMoreEvents, ShowMapFeatures;
        public readonly ConfigEntry<bool> HideUndiscoveredObjectives, SaveDebugImages, ObjectiveHotkeys;
        public readonly ConfigEntry<EdgePointerMode> EdgePointers;
        public readonly ConfigEntry<float> TimerWarningSeconds;
        public readonly ConfigEntry<bool> ShowGlyphs, ShowOrderNumbers;
        public readonly ConfigEntry<int> UpdatesPerSecond;
        public readonly ConfigEntry<bool> TrackCreation;
        public readonly ConfigEntry<string> ProvedHooks;

        public MinimapConfig(ConfigFile f)
        {
            Enabled = f.Bind("General", "Enabled", true, "Show the minimap during runs.");
            UpdatesPerSecond = f.Bind("Performance", "UpdatesPerSecond", 30, "How many times a second the minimap is redrawn (0 = every frame). 30 looks the same and costs far less on a slower PC.");
            TrackCreation = f.Bind("Performance", "TrackCreation", true, "Note objectives, tornadoes, portals and glyphs as the game creates them instead of searching the whole level for them again and again. Turn off only if something is missing from the map.");
            ProvedHooks = f.Bind("Performance", "ProvedHooks", "", "Kept by the mod: which creation hooks were checked against a search of the level, for which game version.");
            ToggleKey = f.Bind("General", "ToggleKey", "M", "Key that hides or shows the minimap (Unity Input System key name, e.g. M, Tab, F6).");
            ZoomInKey = f.Bind("General", "ZoomInKey", "Equals", "Key that zooms in.");
            ZoomOutKey = f.Bind("General", "ZoomOutKey", "Minus", "Key that zooms out.");

            Corner = f.Bind("Layout", "Corner", ScreenCorner.BottomRight, "Screen corner for the minimap.");
            Shape = f.Bind("Layout", "Shape", MapShape.Round, "Round or square minimap.");
            Style = f.Bind("Look", "Style", MapStyle.Pixelated, "Pixelated: a pixel-art picture of the level itself, taken at the start of each run. Flat: plain colours for ground and obstacles.");
            HighlightObstacles = f.Bind("Look", "HighlightObstacles", true, "Pixelated style: draw a rim around obstacles (rocks, trees, walls) so they stand out.");
            TrimOutsideArena = f.Bind("Look", "TrimOutsideArena", true, "Hide the ground beyond the arena's walls (where enemies come from). Turn off if a map loses parts it shouldn't.");
            PaintFromGameView = f.Bind("Look", "PaintFromGameView", false,
                "Experimental: recolour the minimap every few seconds with what the game camera shows. Off by default: the map keeps changing while you play.");
            ObstacleKeywords = f.Bind("Look", "ObstacleKeywords", "rock,boulder,border,wall,cliff,pillar,stone,volcano,vulcano",
                "Scenery at least 1 unit tall whose material, mesh or object name contains one of these words is drawn as an obstacle (things you can't walk through), even if the game keeps its collider elsewhere. Pebbles, grass, bushes, flowers and trees never count. Comma-separated.");
            LiftDarkGround = f.Bind("Look", "LiftDarkGround", true,
                "Pixelated style: brighten the darkest patches of ground toward the map's lighter ground, so only obstacles are near-black. Helps on the fire and astral maps.");
            TintKeywords = f.Bind("Look", "TintKeywords", "deathbush:962434",
                "Pixelated style: scenery whose material, mesh or object name contains the word is coloured on the map, as word:RRGGBB. Comma-separated (e.g. deathbush:962434).");
            // The first bush red matched the enemy dots; move the old default to the deeper crimson.
            if (TintKeywords.Value == "deathbush:C8343C") TintKeywords.Value = "deathbush:962434";
            Size = f.Bind("Layout", "Size", 220f, new ConfigDescription("Side length in pixels at 1080p.", new AcceptableValueRange<float>(100f, 600f)));
            Margin = f.Bind("Layout", "Margin", 16f, new ConfigDescription("Gap from the screen edges in pixels at 1080p.", new AcceptableValueRange<float>(0f, 200f)));
            BottomOffset = f.Bind("Layout", "BottomOffset", 30f, new ConfigDescription("Extra gap below the minimap in a bottom corner, so it sits above the game's text bar (pixels at 1080p).", new AcceptableValueRange<float>(0f, 400f)));
            AvoidGameHud = f.Bind("Layout", "AvoidGameHud", true,
                "Move the minimap out of the way of the game's HUD in its corner (collected artifacts, the revive counter, other mods' panels), and back when they're gone.");
            Opacity = f.Bind("Layout", "Opacity", 0.85f, new ConfigDescription("Opacity of the whole minimap.", new AcceptableValueRange<float>(0.2f, 1f)));

            Radius = f.Bind("View", "Radius", 40f, new ConfigDescription("World units shown from the center to the edge when a run starts.", new AcceptableValueRange<float>(5f, 500f)));
            MinRadius = f.Bind("View", "MinRadius", 15f, new ConfigDescription("Closest zoom (world units).", new AcceptableValueRange<float>(5f, 500f)));
            MaxRadius = f.Bind("View", "MaxRadius", 120f, new ConfigDescription("Farthest zoom (world units).", new AcceptableValueRange<float>(5f, 1000f)));
            RotateWithCamera = f.Bind("View", "RotateWithCamera", true, "Turn the map so up on the minimap is up on screen. Off = world-fixed.");

            ShowEnemies = f.Bind("Layers", "ShowEnemies", true, "Enemies by rank: red circles for the swarm, orange triangles for bigger ones, pink squares for heavy ones, purple stars for mini-bosses (elites, the Hydra's healers, the Hoarder); bosses get their own icon.");
            BigEnemyHealth = f.Bind("Layers", "BigEnemyHealth", 3f, new ConfigDescription(
                "An enemy is drawn as a bigger (orange) one when its base health is at least this many times that of the swarm (the weakest common enemy).",
                new AcceptableValueRange<float>(1.5f, 50f)));
            HeavyEnemyHealth = f.Bind("Layers", "HeavyEnemyHealth", 8f, new ConfigDescription(
                "An enemy is drawn as a heavy one (pink square) when its base health is at least this many times that of the swarm. Should be more than BigEnemyHealth.",
                new AcceptableValueRange<float>(2f, 100f)));
            ShowObjectives = f.Bind("Layers", "ShowObjectives", true, "Objectives, the boss, downed teammates and danger pings.");
            ShowPickups = f.Bind("Layers", "ShowPickups", true, "Artifact, health and magnet pickups the game points at.");
            ShowTrinkets = f.Bind("Layers", "ShowTrinkets", true, "Trinkets pickups in their own colour (only when the Trinkets mod is installed; also needs ShowPickups).");
            ShowTeammates = f.Bind("Layers", "ShowTeammates", true, "Other players.");
            ShowMoreEvents = f.Bind("Layers", "ShowMoreEvents", true, "MoreEvents targets and zones (only when MoreEvents is installed).");
            ShowMapFeatures = f.Bind("Layers", "ShowMapFeatures", true, "Geysers on the ice map (yellow bursts), tornadoes on the fire map (following them as they move) and teleport portals (bright when open).");
            HideUndiscoveredObjectives = f.Bind("Layers", "HideUndiscoveredObjectives", true, "Only show an objective, each of its pieces (every mushroom, object to push, llama, statue and hunt target on its own), its zone or pen, and each pickup (artifacts, magnets, potions), once someone in the party has had it on screen, or once the game points at it from the edge of the screen. Discoveries are shared with other players who run this mod, through the host.");

            EdgePointers = f.Bind("Layers", "EdgePointers", EdgePointerMode.Objectives,
                "Pointers on the minimap's rim for found things beyond its edge, like the game's own screen-edge pointers. GameOnly: only while the game points at them itself. Objectives: every found objective, zone, glyph, bonfire and hunt target (pieces such as mushrooms only while the game points at them). Everything: every found piece too.");

            TimerWarningSeconds = f.Bind("Layers", "TimerWarningSeconds", 10f, new ConfigDescription(
                "An objective's markers (and a swamp ritual circle) blink in a warning colour during the last this many seconds of its time limit, faster as it runs out. 0 turns it off.",
                new AcceptableValueRange<float>(0f, 60f)));
            ShowGlyphs = f.Bind("Layers", "ShowGlyphs", true,
                "The swamp's glyphs (its ritual circles), drawn like the game's: a ring of stones. An empty one shows once someone in the party has had its spot on screen. A lit one (or its faint pre-glow) shows once someone has seen it lit: its stones glow in its colour, with the game's icon for what it does in the middle and a green ring for a boon or red for harm. Lit ones get a pointer on the rim when they're off the map. With HideUndiscoveredObjectives off, all of them show.");
            ShowOrderNumbers = f.Bind("Layers", "ShowOrderNumbers", true,
                "Number the order objective's mushrooms or bonfires in the order to light them, with a ring on the next one. When the game decides each press by chance, only the ones already lit are numbered.");

            SaveDebugImages = f.Bind("Debug", "SaveDebugImages", false, "Save the level picture, the game-view colour sample and the finished minimap as PNGs in BepInEx/minimap-debug each run.");
            ObjectiveHotkeys = f.Bind("Debug", "ObjectiveHotkeys", false, "For testing, as the host: Ctrl+Shift+R starts a sacrifice objective (the red circle), Ctrl+Shift+G a clean objective (goo). Only while no other objective is running. Testing only: a debug objective still running when a wave starts its own stops the game from starting that one.");
        }
    }
}
