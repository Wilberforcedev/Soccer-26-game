# Soccer 27 — Unity 3D Android Version

The active football match build is the true-3D Unity version at:

```text
unity/FC2026Unity
```

The React/Canvas browser prototype and its Capacitor APK route have been retired. Unity is now the gameplay implementation.

## Unity version

Use **Unity 6.3 LTS — 6000.3.24f1**.

In Unity Hub, install these modules with the editor:

- Android Build Support
- Android SDK & NDK Tools
- OpenJDK

The first playable bootstrap uses Unity's built-in 3D renderer so it can open and run without an additional render-pipeline setup step. URP mobile quality profiles will be added as the next rendering stage once the first Android build has been verified.

## Open the project

1. Install Unity Hub.
2. Install Unity 6000.3.24f1 with the Android modules listed above.
3. In Unity Hub choose **Add > Add project from disk**.
4. Select:

```text
FC2026-MOD-Apk/unity/FC2026Unity
```

5. Open `Assets/Scenes/Bootstrap.unity`.
6. Press **Play**.

The scene is intentionally minimal. `FC2026Bootstrap` creates the prototype stadium and match world at runtime.

## Current 3D prototype

The first Unity migration includes:

- regulation-scale 3D football pitch
- stadium shell and floodlights
- 22 physical 3D players
- different player body heights/builds
- Rigidbody football physics
- positional team AI
- goal posts and physical goal detection
- score handling and kickoff reset
- dynamic broadcast camera
- Android landscape setup
- keyboard and Android touch control
- 60 FPS target
- fully offline runtime foundation
- deterministic worldwide club and player database
- country/league/club career browser with a 16-club league table

Players use procedural humanoid meshes with articulated limbs, fitted boots and six hairstyles taken from the player roster. The face follows the skull with a raised nose and a portrait blended into the skin. The kit uses the club colours and the goalkeeper kit uses the goalkeeper colour.

Player profiles, formation cards and the transfer market use the same portrait coordinates as the match. The squad list and substitutes show thumbnails when the name column has enough space.

Each original squad uses all 25 fictional portraits in `Assets/Resources/PlayerFaces/SquadFaces.png` once. A separate shuffle seeded by club ID assigns the portraits without changing the roster. Transfers retain the original portrait, so the same base face can appear twice after transfers or across opponents. The 5×5 sheet is ordered from top left to bottom right. Keep the same layout and update the cheek colours in `ProceduralHumanoidRig` when replacing it.

An optional `owner_face.jpg` overrides the sheet for custom players. The single portrait `face_02.jpg` is the fallback if the sheet is unavailable. Truncated original files are preserved in `unity/damaged-portraits` outside Unity's import path.

## Worldwide fictional career

All clubs, players, cities, stadiums and kits in the Unity career are generated; no real player likenesses or club marks are used. Country names are factual so the world can be browsed by confederation.

- 6 confederations and 128 countries with one or two divisions per country
- 16 clubs per league, each with 3 goalkeepers, 8 defenders, 8 midfielders and 6 forwards
- 2,048 clubs and 51,200 players in single-league careers, doubled in two-division careers
- 30 league weeks in a double round-robin, with a separate 16-club knockout cup in each division
- a transfer market and seasonal AI transfer window in the managed division, with scouting across countries and divisions

The generator lives in `Assets/Scripts/World` and is plain C# (`WorldDatabase`, `WorldSimulation`) so it can be tested outside Unity. `WorldRandom` uses xorshift32 and FNV-1a instead of `System.Random` so every device produces the same world.

Career saves use schema v14. Careers created under v13 or earlier stay in the original single-league format. For a new career, pick **Single League**, **Start in D1** or **Start in D2** after choosing a country. The last two options enable promotion and relegation.

In a two-division career, the managed country plays both divisions every league week. The other countries supply clubs and players for scouting and international selection. Each club's generated `LeagueId` remains its original division for stable lookups. The two active tables in the save determine membership and fixture slots. Use `CareerLeagueSystem.GetClubs` to resolve current members. The shared world data stays unchanged across careers.

Teams rank by points, goal difference, goals scored and then club name in ordinal order. After week 30 and any pending cup final, the top two in Division 2 replace the bottom two in Division 1. League and cup honours refer to the completed season. The next transfer window and cup draw use the new division. **Last Season** keeps both final tables for one season. Corrupt history can be discarded independently. An invalid active table, a duplicate club or a missing second division triggers normal save recovery.

The hub (`CareerHubManager`) browses confederation → country → league → club, shows the next fixture and league position, and exposes formation, mentality, the squad and the transfer market. Launching a match uses the resolved lineups, ratings (shooting, passing, pace), height/build, appearance data (skin tone, hair colour, hairstyle, face variant) and club/keeper kit colours.

`CareerLeagueSystem.GetNextFixture` drives the calendar. The league fixture is played first each week; on cup weeks (8, 16, 24, 30) the round of 16, quarter-final, semi-final and final follow it, so the final closes the season. `CareerLeagueSystem.CompleteNextFixture` applies the played result to the right competition, simulates the other league fixtures, and rolls over to a new season after the final. Season rollover writes league and cup honours, a season summary and the budget reward into the save.

`CareerCupSystem` regenerates the cup bracket from the world seed and season, so only the user's results are persisted. Drawn ties are settled on a deterministic penalty shootout that is shown at full time and recorded with the result. Both league and knockout fixtures offer 3D play and simulation.

### Club match simulation

`CareerClubSimulation.Prepare` captures the fixture, starting elevens, kit numbers, fitness and tactical settings. It uses the same player selection and shirt numbering as the match scene. A reserve can play out of position if a squad has at least eleven distinct players and lacks a specialist.

On confirmation, `CareerSaveSystem.TrySimulate` reloads the career into a separate object. A changed fixture, lineup or tactical setting invalidates the preview. Each of the 90 minutes uses a fixed number of seeded draws. Passing influences possession, attacking and defensive ratings shape chances, and shooting and goalkeeper ratings affect conversion. Goal and assist selection uses the roles and skills of the players on the pitch.

The simulator feeds its events into `CareerMatchReport.Capture` and `TryApply`, which also handle 3D results. This keeps shootouts, league tables, fatigue, nominations, honours and season changes on a single path. Only a successful write replaces the hub's career. The additive `simulated` flag defaults to false on earlier v14 reports.

### Transfers and contracts

`CareerTransferSystem` keeps the generated squads authoritative. The save stores one compacted move per transferred player and the managed squad's contract end dates, so every squad is rebuilt by applying the moves to the generated world. Buying from either division in the same country costs the market value plus a 15% premium. Free agents cost nothing. The SCOUT tab browses any confederation, country and club, and foreign signings add a scouting premium scaled by the selling country's strength (25% at strength 1 up to 45% at strength 5). Sales pay market value and the player joins a deterministically chosen club, at home or abroad. Squads are capped at 26 and must keep at least 12 players and one goalkeeper.

Every generated player starts on a 1-3 season contract; a signing gets three seasons and renewal adds three more. At season rollover, expired contracts leave on a free transfer unless that would break the minimum squad rules. The hub's TRANSFERS screen lists the division's market and the squad, with contract expiry, value and weekly wage; the wage bill is capped by a budget derived from the club's strength.

At the same rollover, every AI club in the managed division runs a deterministic transfer window: up to two sales and two signings, including cross-border purchases, bounded to 24 moves per season and never touching the managed squad. The window is seeded from the world seed and season, so every device replays the same moves, and the hub shows a one-line recap. The move log keeps the latest registration for each player, with space for 131,072 records including academy graduates. Simulated AI fixtures still use the generated club strength, so AI squad changes affect the user's matches, market and scouting but not the simulated scoreline model.

## Controls

### Windows/Editor

- **WASD / Arrow keys** — move
- **Shift** — sprint
- **Space** — shoot
- **E** — aim with the green radar ring and release to pass. Hold until LOB appears to lift the ball.
- **Q** — through ball
- **X** — tackle
- **Tab** — switch to an outfielder near the projected ball position

Aim with the movement keys or joystick when passing. Aiming back lets you pick a deeper defender or goalkeeper. On a clean reception by your intended outfield teammate, control and the camera move to that player. Use Pass & Follow to keep controlling the passer during the run. Switching while the ball travels overrides the automatic handoff.

### Android

- **Virtual joystick (bottom left)** — move with analog direction and speed
- **Sprint / Shoot / Pass / THRU / Tackle / Chip / Finesse (bottom right)** — perform the selected action
- **Switch** — select an outfielder near the projected ball position

The radar and player strip preview the likely receiver while you hold Pass. A second finger can toggle the radar while you steer. Through balls lead the runner. Shots are aimed toward goal, with separate chip and finesse options. The match HUD shows the score and restart banner. Goalkeepers use goalkeeper AI and have distinct kit colours. The exit point and last touch determine whether play restarts with a throw-in, corner or goal kick.

## Android project settings

`Assets/Editor/AndroidBuilder.cs` is the single source of truth for Android settings. It applies them the first time the project is opened (and again from `Soccer 27 > Configure Android Project`), and before every build so local machines and CI produce the same package:

- Package ID `com.wilberforcedev.fc2026`, product name `Soccer 27 3D Soccer`
- Minimum API level 24, target API level 35
- IL2CPP scripting backend, ARM64 only, managed stripping at Medium
- Landscape auto-rotation only, no internet or SD-card permission
- Mobile quality levels: 2 pixel lights, hard shadows at medium resolution, 2 shadow cascades, 45 m shadow distance, 2x MSAA, VSync off, no soft particles or realtime reflection probes

After the first open, use **File → Save Project** once (the builder tries this automatically) and commit the generated `ProjectSettings/*.asset` files. Until they are committed, the settings only exist after the editor applies them on load.

`Soccer 27 > Validate Android Release Setup` re-applies the settings, checks the release requirements and signing variables, and then clears the keystore passwords from the editor session.

## Build from the Unity Editor

Debug APK:

```text
Soccer 27 > Build Android Debug APK
```

Signed release builds:

```text
Soccer 27 > Build Android Release APK
Soccer 27 > Build Android Release AAB
```

Release builds read signing material and version numbers from environment variables. Set them before starting Unity, or in the shell that launches it:

| Variable | Purpose |
| --- | --- |
| `FC2026_VERSION_NAME` | Version name such as `1.2.0`. Optional; defaults to `1.0.0`. |
| `FC2026_VERSION_CODE` | Integer version code. Must increase for every Play upload. |
| `FC2026_KEYSTORE_PATH` | Path to the release keystore. Relative paths resolve from the project root. |
| `FC2026_KEYSTORE_BASE64` | Alternative to the path: base64-encoded keystore, used by CI. |
| `FC2026_KEYSTORE_PASS` | Keystore password. |
| `FC2026_KEY_ALIAS` | Key alias. |
| `FC2026_KEY_PASS` | Key password. |

Keystore passwords are cleared from `PlayerSettings` after each release build so they never end up in a committed `ProjectSettings` file. Keystores are ignored by `.gitignore` (`*.keystore`, `*.jks`, `*.p12`).

Outputs in `unity/FC2026Unity/Builds/Android`:

- `Soccer-27-debug.apk`
- `Soccer-27-<version>.apk`
- `Soccer-27-<version>.aab`

## Command-line Android build

Unity can also build without opening the editor UI.

Debug APK example on Windows from the repository root:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.24f1\Editor\Unity.exe" `
  -batchmode `
  -quit `
  -projectPath "$PWD\unity\FC2026Unity" `
  -buildTarget Android `
  -executeMethod FC2026.EditorTools.AndroidBuilder.BuildAndroid `
  -logFile "$PWD\unity-build.log"
```

Signed AAB example (the same variables work with `BuildAndroidReleaseApk`):

```powershell
$env:FC2026_VERSION_NAME = "1.2.0"
$env:FC2026_VERSION_CODE = "12"
$env:FC2026_KEYSTORE_PATH = "C:\keys\fc2026-release.keystore"
$env:FC2026_KEYSTORE_PASS = "..."
$env:FC2026_KEY_ALIAS = "fc2026"
$env:FC2026_KEY_PASS = "..."

& "C:\Program Files\Unity\Hub\Editor\6000.3.24f1\Editor\Unity.exe" `
  -quit `
  -projectPath "$PWD\unity\FC2026Unity" `
  -buildTarget Android `
  -executeMethod FC2026.EditorTools.AndroidBuilder.BuildAndroidReleaseAab `
  -logFile "$PWD\unity-release.log"
```

## Automated Unity Android build

`.github/workflows/unity-android.yml` builds a debug **Unity 3D** APK on Unity project changes or on demand, and uploads `Soccer-27-Unity-3D-Android-APK` for 14 days.

`.github/workflows/unity-android-release.yml` builds a signed AAB for the Play Console, and optionally a signed APK. It runs when a `v*` tag is pushed or manually with `version_name`/`version_code` inputs; tag pushes take the version from the tag (`v1.2.0` → `1.2.0`) and the version code from the workflow run number. Uploads `Soccer-27-Unity-3D-Android-Release-<version>` for 30 days.

Configure repository secrets under **Settings → Secrets and variables → Actions** before running Unity CI:

| Secret | Required for | Value |
| --- | --- | --- |
| `UNITY_LICENSE` | Edit Mode tests, Play Mode tests and Android builds | Contents of the Unity license file or the license payload supported by GameCI. |
| `UNITY_EMAIL` | Unity activation when required by the license setup | Unity account email. |
| `UNITY_PASSWORD` | Unity activation when required by the license setup | Unity account password. |
| `FC2026_KEYSTORE_BASE64` | Signed release workflow only | Base64-encoded release keystore. |
| `FC2026_KEYSTORE_PASS` | Signed release workflow only | Keystore password. |
| `FC2026_KEY_ALIAS` | Signed release workflow only | Key alias. |
| `FC2026_KEY_PASS` | Signed release workflow only | Key password. |

The three Unity workflows now check for `UNITY_LICENSE` before invoking GameCI, so a missing license produces a direct configuration error instead of an opaque Unity action failure. The email and password are only needed if the chosen Unity licensing method requires them. Debug APK builds do not require release keystore secrets.

Do not commit license files or keystores to the repository. A successful CI build confirms that the project can compile and package; a real Android phone or emulator test is still needed to verify touch controls, frame rate, graphics, and save persistence.

## Migration direction

The Unity version will progressively take over these systems from the existing project:

1. core 3D match engine and player movement
2. rigged players and animation blending
3. shooting, passing, dribbling, tackling and goalkeeper animation
4. broadcast/replay/cinematic camera system
5. team and player database migration — done for the fictional world (`Assets/Scripts/World`)
6. tournament mode
7. career mode, transfers and saves — optional two-division career, domestic and international cups, scouting, AI transfers and v14 saves
8. menus/HUD
9. URP mobile rendering profiles and Android optimization
10. signed release APK/AAB — build scripts and CI done; on-device QA remains

The React/Canvas browser prototype has been retired. Unity 3D is the active match build; keep retained career and team systems in the Unity project.
