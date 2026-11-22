# Minimap

A round minimap in the corner of the screen, styled like the game's own HUD.

It shows a picture of the arena with its walls and rocks, enemies (a different shape per tier, so the big ones stand
out), bosses, objectives and their pieces, pickups, teammates, and map features like geysers, tornadoes and portals.
Objectives and pickups appear once someone in your party has seen them, and anything the game points at from the edge
of the screen sticks to the edge of the minimap. MoreEvents targets show up too if you have that mod.

The map turns with the camera and moves out of the way when the game's HUD needs that corner.

## Keys

- M: hide or show
- = and -: zoom in and out

Size, corner, shape, zoom and which things to show can all be changed in the mod's config.

## Multiplayer

Only install it if you want a minimap yourself; nobody else needs it. If the host has it too, found objectives are
shared with everyone running it.

## Changelog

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
