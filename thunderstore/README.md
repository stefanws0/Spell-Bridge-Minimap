# Minimap

A round minimap in the corner of the screen, styled like the game's own HUD.

It shows a picture of the arena with its walls and rocks, enemies (a different shape per tier, so the big ones stand
out), bosses, objectives and their pieces, pickups, teammates, and map features like geysers, tornadoes and portals.
Objectives and pickups appear once someone in your party has seen them, and found objectives beyond the edge of the
minimap get a pointer on its rim, like the game's own screen-edge pointers. On the swamp map glyphs show as rings of stones
once someone has seen them, lit ones with the game's icon for what they do, and an objective's markers blink red in the last seconds of its time limit. MoreEvents targets show up too if you have that mod.

The map turns with the camera and moves out of the way when the game's HUD needs that corner.

## Keys

- M: hide or show
- = and -: zoom in and out

Size, corner, shape, zoom and which things to show can all be changed in the mod's config.

## Multiplayer

Only install it if you want a minimap yourself; nobody else needs it. If the host has it too, found objectives are
shared with everyone running it.

## Changelog

The full list is on the Changelog tab.

- 1.3.7: no more repeated searches of the level, map redrawn 30 times a second (much lighter on slower PCs)
- 1.3.6: lighter on slower PCs (far fewer searches through the level each second)
- 1.3.5: added a changelog page
- 1.3.4: Trinkets pickups (from the Trinkets mod, when installed) on the map in their own colour, like the potions, once found (ShowTrinkets)
- 1.3.3: the sacrifice objective's red circle and the clean objective's patch of goo on the map, at their real size; only the goo that's still left is drawn
- 1.3.2: no more Il2CppInterop warning in the BepInEx log at startup
- 1.3.1: swamp glyphs drawn as the game's ring of stones, empty ones too once seen; a glyph's stones fill up as it charges and go one by one as its effect runs out; what a glyph shows has to be seen again each time it lights; jellyfish trails in red
- 1.3.0: for the Sinking Murk update: swamp glyphs once seen, with the game's icon for what they do (ShowGlyphs), rim pointers for every found objective (EdgePointers), markers blink as an objective's time runs out
  (TimerWarningSeconds), the order objective numbered in order (ShowOrderNumbers), the swamp's jellyfish and their
  trails, and the swamp's and Endless elites as mini-bosses
- 1.2.4: finds the optional MoreEvents mod through BepInEx's plugin list (no change in how the map looks or works)
- 1.2.3: new icon, and the package is now called Minimap (it was SpellBrigadeMinimap, uninstall that one)
- 1.2.2: objectives show up as soon as the game points at them
- 1.2.1: removed the Treasure Maps layer
- 1.2.0: enemy shapes per tier, the game's own icons for objectives, things the game points at stick to the edge
- 1.1.0: Treasure Maps support
- 1.0.2: objective pieces, zones and counters
- 1.0.1: moves away from the game's HUD, dead teammates show as ghosts
- 1.0.0: first release

Source and bug reports: https://github.com/stefanws0/Spell-Bridge-Minimap
