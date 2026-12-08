# Terra Incognita
Eradicate the natives. Repeat our history.

[Devlog(in Korean)](https://velog.io/@stimpack/series/Terra-Incognita)

## Unit commands

- Right-click ground: Move. Right-click an enemy: Attack.
- A + right-click: Attack Move.
- S: Stop. The unit holds its current position but tracks enemies it senses.
- H: Hold Position. The unit attacks enemies in attack range without pursuing them.
- P + right-click: Patrol between the unit's current position and the clicked position.

Units automatically acquire enemies within their sense range for Attack Move, Stop, and Patrol orders. They stop tracking a target beyond their tracking range. Attack and sense/tracking ranges are configured on each unit's `UnitData`.

## Procedural hex world

Open [ProceduralHexWorld.unity](Assets/Scenes/ProceduralHexWorld.unity) and enter Play mode to generate a 3D hex map. The `Procedural Hex World` component exposes map size, map type, seed, and player count in the Inspector. The hex data is rendered as a smooth, subdivided terrain surface instead of separate cell meshes; three horizontally offset copies and camera wrapping make the left and right edges continuous. Arrow keys pan the camera and the mouse wheel zooms. Restart Play mode after changing settings to regenerate the map.

The generator independently approximates broad strategy-map characteristics: Continents, Pangaea, Small Continents, and Archipelago maps; climate-based biomes including deserts; rivers routed to the sea or inland lakes; land and marine resources; features; and balanced starting locations. It does not reproduce Civilization V's exact algorithms or seed-for-seed maps.
