# Encounter Forge

**A Unity editor tool for designing, validating, and playtesting enemy encounters.**

Build a wave, place its spawn points in the scene, and jump straight into the part of the fight you want to test. Encounter Forge brings the wave data, arena setup, and playtest results into one editor window so designers can iterate without replaying every earlier wave.

**Unity 6.6 · C# · UI Toolkit · AI Navigation · URP sample scenes**

![Encounter Designer beside the CapsuleDemo Scene view. Named spawn gizmos sit on the baked NavMesh, and the new marker is highlighted in the Arena Spawns tab.](docs/media/encounter-designer.jpg)

[Try the demo](#try-the-demo) · [See the workflow](#the-designer-workflow) · [Dungeon Arena](#dungeon-arena) · [Code map](#code-map)

## The designer workflow

### Place and validate a spawn

Add a named marker in **Arena Spawns** and find it in the Scene view with **Scene Gizmos**. If the position is off the baked NavMesh, the tool flags it. **Snap NavMesh** moves it back onto nearby walkable ground.

![The Reinforcement Entry marker is flagged Off NavMesh, then returns to On NavMesh after Snap NavMesh is used.](docs/media/validate-spawn.gif)

### Edit a wave and test it directly

Assign the marker in **Waves**, set the enemy count and stagger, then choose the wave in **Playtest Start**. The capsule demo uses three reinforcements with a half-second gap between spawns. After the run, the **Playtest** tab shows what actually happened.

![Playtest starts directly at Wave 2 and three capsule enemies spawn and approach the player.](docs/media/playtest-wave.gif)

| Designer tab | What it does |
| --- | --- |
| **Waves** | Build and reorder waves, choose enemy prefabs, stagger reinforcements, set advance rules, and tune individual spawn groups. |
| **Arena Spawns** | Place and group spawn markers, validate them on the NavMesh, and set encounter start modes, gates, and difficulty. |
| **Enemy Roster** | Edit shared enemy archetypes and melee or ranged abilities. |
| **Balance** | Estimate clear time and player damage across difficulty tiers before running a playtest. |
| **Playtest** | Jump to a wave from the toolbar, use live test controls, and review measured clear time, enemy counts, and damage taken. |

![Run report for the capsule test showing three enemies spawned and defeated, a 5.9-second clear, and 10 damage taken.](docs/media/playtest-report.jpg)

## Dungeon Arena

Dungeon Arena is the finished gameplay example shipped with the project. Its custom layout, combat, and spell effects provide the setting. Encounter Forge runs the enemy waves and tracks when the fight is cleared so the arena gate can reopen.

![Dungeon Arena during combat, with the Knight, approaching skeletons, and Fire Rain illuminating the center of the room.](docs/media/dungeon-arena.jpg)

## Try the demo

A [source-only prerelease](https://github.com/Sagniksynk/EncounterForge/releases/tag/v3.0.0-preview.1) is available. It is not an installable .unitypackage or standalone build. Extract the source archive or use the repository project, then follow the steps below. The exact tagged snapshot and a clean import have not been tested; see the release notes for local validation and known observations.

1. Open the repository folder in **Unity Hub** with **Unity 6000.6.5f1**. Let Unity import the assets and resolve the packages.
2. Open [CapsuleDemo](Assets/Scenes/CapsuleDemo.unity). Open **Window → Encounter Forge → Encounter Designer** and select **Capsule Encounter** in the asset field.
3. In **Waves**, edit the **Reinforcements** wave. Set **Playtest Start** to Wave 2 and click **▶ Playtest**. Click inside Game view, move with **WASD**, and attack with **left mouse**.
4. Open [DungeonArena](Assets/Scenes/DungeonArena.unity) and press Play to see the encounter start on entry. In the dungeon, **right mouse** guards, **Tab** swaps Fire and Ice, **1 / 2** select the Ice spell, and **Q** casts. **F1** toggles the in-game encounter panel in Editor Play Mode.

## Code map

- [**Editor authoring**](Assets/Editor/Encounters) binds UI Toolkit controls to serialized encounter assets and validates them against the active arena.
- [**Encounter data**](Assets/Scripts/Encounters/EncounterDefinition.cs) stores the waves, spawn rules, and difficulty profile. An arena supplies its own scene markers.
- [**Runtime**](Assets/Scripts/Encounters/EncounterRunner.cs) resolves spawn points, schedules enemies, advances waves, and publishes encounter events for scene behaviors such as gates.
- [**Forecast and telemetry**](Assets/Scripts/Encounters) keep predictions and measured playtest data available side by side. The forecast estimates balance from combat stats. The run report records what happened during play.

The [Edit Mode tests](Assets/Tests/Editor/EncounterForgeTests.cs) cover spawn selection, difficulty scaling, forecast edge cases, and health behavior. Open **Window → General → Test Runner → EditMode** to run them.

## Asset credits

The demo uses [Kay Lousberg’s KayKit assets](https://www.kaylousberg.com/), including the [Dungeon Pack](https://kaylousberg.itch.io/kaykit-dungeon-pack), [Adventurers](https://kaylousberg.itch.io/kaykit-adventurers), and [Skeletons](https://kaylousberg.itch.io/kaykit-skeletons). The imported packs include their original CC0 notices.

## License

Original EncounterForge code is licensed under the [MIT License](LICENSE). Third-party assets and packages remain under their respective licenses; their notices are retained.
