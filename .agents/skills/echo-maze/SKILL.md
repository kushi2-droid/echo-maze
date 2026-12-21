---
name: echo-maze
description: Builds and tests Echo Maze, a first-person psychological horror game in Unity (C#) with Blender assets. Use for any work on Echo Maze, including the clap/echo mechanic, sound-hunting entity AI, maze generation, lives, audio, UI, Blender modelling, tests or Windows builds.
---

# Echo Maze

Core principle: **sound gives the player vision, but sound also attracts danger.** Reject any change that weakens this.

Read `references/design-spec.md` before implementing or changing a system.

## Start of every session
1. Find installed Unity and Blender versions and any existing project. Never overwrite a user's project.
2. Read `DEVELOPMENT_ROADMAP.md` if present and resume at the first unfinished milestone.
3. State the one milestone you are working on.

## Milestones (one at a time)
1. Movement, hand-built test maze, darkness, echo, cooldown UI.
2. Entity: sound events, investigate, search, hunt, return, spatial audio.
3. Adaptive behaviour.
4. Blender modules, procedural corridors, connectivity checks, runtime NavMesh.
5. Lives, checkpoints, win and lose screens.
6. Art, audio, settings, performance, Windows build.

A milestone is done only when it compiles with no errors, its tests pass, and the user has had steps to play it. Then stop and report before starting the next.

## Code rules
- Keep every gameplay number in a ScriptableObject.
- All noises go through one event: `NoiseSystem.Emit(position, loudness)`. The entity learns about the player only through these events (and close-range contact), never by reading the player's transform while not detecting them.
- Use scaled game time so pausing freezes echo and cooldown.
- Rebuild the NavMesh after generating a maze (AI Navigation package, `NavMeshSurface.BuildNavMesh()`).
- Echo rendering: a URP shader driven by global origin, radius and time values. Geometry behind walls must not light up.
- Use placeholders when assets are missing. Record every third-party asset in `ASSET_CREDITS.md`.

## Verify
- Tests: `Unity -batchmode -projectPath <dir> -runTests -testPlatform PlayMode -testResults results.xml -logFile test.log`
- Build: `Unity -batchmode -quit -projectPath <dir> -executeMethod BuildScript.BuildWindows -logFile build.log` (create `BuildScript` first).
- Blender: `blender --background --python <script.py>`; export FBX at 1 unit = 1 m.
- Read the logs. If something could not be run, say so; never report it as passing.

## Report format
Done / Not done / Known bugs / How to play it / Next step.
