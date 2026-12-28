# Potassium Warriors Launcher

A self-contained, single-file Windows (`.NET 8` WinForms, `win-x64`) auto-update launcher for **Potassium Warriors**.
Share a single `PotassiumLauncher.exe` file with friends — no `.NET` runtime, Unity installation, or manual ZIP extraction required.

---

## For Friends (How to Play)

1. Save `PotassiumLauncher.exe` anywhere (for example, your Desktop).
2. Make sure **Steam** is open and you have the free **Banana Shooter** game in your Steam library.
3. Double-click **`PotassiumLauncher.exe`**:
   - If Windows SmartScreen asks about an unrecognized app, click **More info -> Run anyway**.
   - On first launch, click **Download** to download and install the latest build automatically.
   - Whenever a new update is released on GitHub, the launcher shows **Update Available** with the release notes — click **Download Update**, wait for the progress bar + SHA-256 verification, and click **Play**.
4. **Offline / GitHub unavailable**: if you already have a build installed, you can still click **Play (Installed)** even when offline or if GitHub's API rate limit is reached.
5. **Where the game lives**: `%LOCALAPPDATA%\PotassiumWarriors\game\` (click **Open Folder** inside the launcher to jump straight there). Installed version metadata is saved in `%LOCALAPPDATA%\PotassiumWarriors\installed.json`.

---

## For Maintainers (How to Push a Game Update)

1. Build the Windows x64 player (e.g. `BananaShooter2.exe` plus its `BananaShooter2_Data/`, `MonoBleedingEdge/`, `UnityPlayer.dll`, `steam_appid.txt`, etc.).
2. Zip the build folder into a file ending with `Windows-x64.zip`, for example:
   ```text
   Potassium-Warriors-V2.2-Windows-x64.zip
   ```
   (`BananaShooter2.exe` may be at the root of the ZIP or inside one top-level folder — the launcher finds and unwraps it automatically.)
3. Create a **published, non-prerelease GitHub Release** at `https://github.com/MikeY10002/potassium-warriors/releases/new`:
   - Give it a new tag (e.g. `V2.2`), release title, and release notes.
   - Attach your `...-Windows-x64.zip` file.
   - Click **Publish release**.
4. The next time friends open `PotassiumLauncher.exe`, it automatically sees the new tag / asset ID, shows the release notes, verifies file size + GitHub's `sha256` digest, swaps in the new build safely (keeping the old build if anything fails), and offers **Play**.

---

## Optional Launcher Self-Update (`launcher-v*`)

To push an update to `PotassiumLauncher.exe` itself without affecting game version checks:

1. Bump `CurrentLauncherVersion` in `src/PotassiumLauncher.Core/LauncherConfig.cs` and `<Version>` in `src/PotassiumLauncher/PotassiumLauncher.csproj`.
2. Build `PotassiumLauncher.exe` using `./publish.sh`.
3. Publish a GitHub Release whose tag starts with `launcher-v` (for example `launcher-v1.1.0`) and attach `PotassiumLauncher.exe`.
   - Normal game update checks ignore all `launcher-v*` tags.
   - Running launchers show an **Update Launcher** banner that downloads, verifies, and swaps `PotassiumLauncher.exe` in place.

---

## Building & Testing Locally (Linux or Windows)

Requires the official Microsoft **.NET 8 SDK** (on Linux, Ubuntu's source-built distro `dotnet-sdk-8.0` omits `Microsoft.NET.Sdk.WindowsDesktop`; install Microsoft's SDK via `dotnet-install.sh --channel 8.0` into `$HOME/.dotnet`, which `publish.sh` picks up automatically).

```bash
cd Tools/PotassiumLauncher
chmod +x publish.sh
./publish.sh
```

This runs all unit tests (`tests/PotassiumLauncher.Tests`) and outputs the single-file executable to `Tools/PotassiumLauncher/publish/PotassiumLauncher.exe`.

Configuration constants (`RepoOwner`, `RepoName`, `PrimaryAssetSuffix`, `GameExecutableName`, etc.) are all at the top of `src/PotassiumLauncher.Core/LauncherConfig.cs`.
