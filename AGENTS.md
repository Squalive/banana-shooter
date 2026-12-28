# Banana Shooter contributor guide

@C:\Users\mike\.codex\RTK.md

## Start here

- On this Windows workspace prefix shell commands with `rtk`. Use `rtk proxy` for unfiltered output or tools without wrappers. Check for a Git worktree before relying on diffs. Archives can lack `.git`.
- The canonical GitHub repository is `https://github.com/MikeY10002/potassium-warriors`. Before making repository changes, confirm this workspace is a Git worktree and that `origin` points to that repository. Work on a topic branch and submit changes to `main` as a pull request. Never push directly to `main`. MikeY10002 reviews and merges pull requests.
- If this workspace has no `.git` directory, do not initialize Git here or publish the folder as a replacement repository. Use a clone of the existing GitHub repository so its history and remote are preserved, then bring local work into that clone deliberately.
- Use Unity **2021.3.45f2** from `ProjectSettings/ProjectVersion.txt`. Check `docs/project-setup.md` for Steam and Git LFS prerequisites. Start Play Mode in `Assets/Scenes/LoadScene.unity` with Steam running and the free game in your library. Starting on a map bypasses initialization.
- Some audio, effects and models are intentionally absent. Check for LFS pointer files before diagnosing missing assets. Keep existing asset GUIDs. Include the matching `.meta` when adding or moving Unity assets.
- Use UTF-8, LF, four spaces and braces on new lines for C# per `.editorconfig`. Keep Unity runtime code compatible with C# 9. Put editor tooling in an Editor folder or guard editor imports and calls with `#if UNITY_EDITOR`.
- Prefer focused changes. Preserve serialized field names and UnityEvent methods or migrate their references. Search scenes and prefabs by script GUID from the script's `.meta`. Avoid unrelated reserialization or edits to generated files, vendored code, Library, Temp and build output.

## Where to change things

Paths below are relative to `Assets/Scripts` unless they start at the project root.

| Area | Entry points |
| --- | --- |
| Startup and scene changes | `Manager/Preload.cs`, `Manager/LoadingManager.cs`, `Manager/GameManager.cs`. Check scene order in `ProjectSettings/EditorBuildSettings.asset`. |
| Gameplay | `Movement/`, `PlayerCameraController/`, `Weapon/`, `Mode/`, `PVE/`. Edit bindings in `Assets/Input/InputManager.inputactions` and regenerate the C# wrapper in Unity. |
| Player state | `Multiplayer/Entity/Server/ServerPlayer.cs` handles authoritative damage, death and respawn. `Multiplayer/Entity/Client/ClientPlayer.cs` consumes messages and `PlayerState.cs` manages presentation. Compare `Assets/Prefab/Multiplayer/LocalPlayer.prefab` with `ClientPlayer.prefab` before assuming identical fields. |
| Networking | `Multiplayer/NetworkManager.cs` defines message IDs. Check both ends of every Riptide message, including field order and types. Bump `Multiplayer/NetworkProtocol.Version` for incompatible changes to IDs, layouts or synced semantics. Review `Multiplayer/Transport/`, `Multiplayer/LagCompensation/`, `Dedicated/` and `SecureServer/` as relevant. See `docs/dedicated-server.md`. |
| HUD and menus | `Menu/GameUIManager.cs`, `Menu/UIManager.cs`, `Menu/SettingMenu.cs`, `UI/`, `Assets/Localization/`. Check custom inspectors in nearby Editor folders when exposing serialized fields. |
| Saves and services | `Save/SaveSystem.cs`, `Web/`, `Manager/Preload.cs`, `SteamWorkshop/`. Preserve existing save compatibility and handle unavailable services. |
| Maps and content | `Map/`, `MapEditor/`, `ProceduralGeneration/`, `Assets/CodingDaniel/MapEditor/`, `Assets/Scenes/`, `Assets/Prefab/`, `Assets/AddressableAssetsData/`. Check `Packages/manifest.json` and `Packages/packages-lock.json` together for package changes. |

## Death and replay flow

- Juggernaut and Knife Flight share the Brawl round timer and ranking. Check `NetworkServerManager` for map registration, voting and rotation, `ServerPlayer` for health and forced loadouts, and `Firearms.DoAttack` for the local knife impulse. Protocol 2 adds current and maximum HP to spawn data and maximum HP to TakeHealth. Update both ends together.
- Keep the kill timestamp fixed when adding the extra second of attacker motion. The victim stays anchored to the fatal sample. Sniper aim changes use reliable PlayerAim messages, with the Dead packet authoritative at impact. The opt-in video window covers 2.5 seconds before and one second after. Restore FOV and hide the scope on camera reset.

1. Follow `ServerPlayer` sending `ServerToClientId.Dead` into both `ClientPlayer.PlayerDead` overloads. The local victim requests a replay only for a different player killer. Keep scoring, demo events and respawn authority independent of playback.
2. `PlayerCameraController/DeadCamera.cs` records both player poses, weapon indices and the remote shot counter after `MoveCamera` updates the parent rig. `KillcamHistory.cs` controls the rolling window, sampling rate and readiness. The over-the-shoulder view plays up to 2.5 seconds before impact. The death packet supplies the final weapon and headshot flag. The tracer and fall are visual reconstructions. `KillcamActor.cs` clones the remote avatar rig for each player and binds the hands to weapon grips. Keep these copies independent of gameplay and networking. Other world activity stays live. Full demo recording lives in `Demo/`.
3. `GameUIManager.SetDeath` owns the countdown and the existing Respawn input skips after the first second. `ClientPlayer.PlayerRespawn`, `MoveCamera.SetPlayer` and camera disable must restore camera state. Keep the live follow fallback for insufficient history and non-player deaths.

4. `KillcamRecorder.cs` handles F7 for the saved camera preference, F8 for a silent MJPEG AVI via `KillcamVideo.cs`, and F6 twice for session-only video sharing. `KillcamFeed.cs` uses SteamNetworkingMessages channel 29471 for the killer's game frames. Keep it opt-in, restricted to confirmed Steam friends involved in the kill, and independent of Riptide. Respect pause, focus and chat guards. Keep the reconstructed view clearly labelled when no frame is available.

## Verification

- Use `-modesBuild` with `BuildLocalWindows.Build` to write `Builds/Windows-Modes`. Verify stack reset on death, joining mid-streak, downward knife launches, no guns after respawn and sniper zoom transitions on two updated clients.

- For Kill Confirm pickups run Unity in batch mode with `-executeMethod CheckKillcamVisuals.CheckPickupEffects`. Both fireworks can be absent. Check that claiming and denying pickups remove the item even without effects. Use `-pickupBuild` with `BuildLocalWindows.Build` for `Builds/Windows-PickupFix`.

- In Unity batch mode use `-executeMethod CheckKillcamVisuals.Check` with graphics enabled to render both angles, the fatal shot, fall and three water maps under `Logs/`. It also checks smoke, audio references, JPEG validation and AVI creation. Use `-executeMethod BuildLocalWindows.Build` to rebuild the Windows Mono player in `Builds/Windows`. Append `-povBuild` for `Builds/Windows-POV`.
- Test invites from the voting lobby with the second account at the main menu. Check both directions with sharing disabled, enabled and revoked. Confirm clips play upright and at the right speed in Windows Videos/BananaShooter2.

- From `tools/verification` run `rtk dotnet run --project RegressionTests.csproj` using .NET 8 per `global.json`. The runner links production sources and uses doubles for Unity and Steam. Add new production links to the project file when needed. See `docs/project-verification.md` for background and Unity batch import instructions.
- CI runs `.github/workflows/tests.yml` and `.github/workflows/format.yml`. Check Unity compilation and Play Mode separately. Report which checks actually ran.
- For camera changes use two clients. Move and aim vertically before a kill, check the recorded path, marker and impact, then try early skip and automatic respawn. Check scopes, HUD, player visibility and camera alignment after respawn. Repeat with a quick spawn kill, attacker disconnect, self or void death, spectator switch and map change.
