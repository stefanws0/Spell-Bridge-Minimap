# Changelog

## 1.3.7
- Much lighter on slower PCs. The map no longer searches the whole level for objectives, tornadoes, portals, glyphs and jellyfish several times a second: it notes them as the game creates them. On a slower PC each of those searches cost a dropped frame.
- The map is redrawn 30 times a second instead of every frame (UpdatesPerSecond in the config; 0 = every frame).
- Checking the game's HUD around the map's corner is spread over several frames.

## 1.3.6
- Lighter on slower PCs: the map looks through the level about 5 times a second instead of about 18. Objectives are found in one search, and fixed map pieces (geysers, portals, ritual circles) are looked up in turns.

## 1.3.5
- Added this changelog, so the Thunderstore changelog page shows what changed in each version.

## 1.3.4
- Trinkets pickups (from the Trinkets mod, when it is installed) now show on the map in their own colour, like the potions, once you have found them. Turn off with ShowTrinkets.

## 1.3.3
- The sacrifice objective's red circle is drawn on the map at its real size.
- The clean objective's patch of goo is drawn on the map at its real size, and only the goo that is still left.

## 1.3.2
- Fixed a harmless Il2CppInterop warning in the BepInEx log at startup.

## 1.3.1
- Swamp glyphs are drawn as the game's ring of stones, empty ones too once you have seen them.
- A glyph's stones fill up as it charges and go one by one as its effect runs out.
- What a glyph does has to be seen again each time it lights up.
- The swamp's jellyfish trails are drawn in red.

## 1.3.0 (Sinking Murk update)
- Swamp glyphs once seen, with the game's icon for what they do (ShowGlyphs).
- Rim pointers for every found objective (EdgePointers).
- Markers blink as an objective's time runs out (TimerWarningSeconds).
- The order objective is numbered in order (ShowOrderNumbers).
- The swamp's jellyfish and their trails, and the swamp's and Endless elites as mini-bosses.

## 1.2.4
- Finds the optional MoreEvents mod through BepInEx's plugin list. No change in how the map looks or works.

## 1.2.3
- New icon. The package is now called Minimap (it was SpellBrigadeMinimap, so uninstall that one).

## 1.2.2
- Objectives show up as soon as the game points at them.

## 1.2.1
- Removed the Treasure Maps layer.

## 1.2.0
- Enemy shapes per tier, the game's own icons for objectives, and things the game points at stick to the edge of the map.

## 1.1.0
- Treasure Maps support.

## 1.0.2
- Objective pieces, zones and counters.
