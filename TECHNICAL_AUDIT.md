# Soccer 27 Technical Audit

**Audit date:** 7 December 2026  
**Scope:** Static review of the active Unity 3D project and repository configuration.  
**Reviewed files:** `BallController`, `FootballPlayerController`, `SimpleFootballAI`, `WorldSimulation`, `WorldRandom`, `CareerSaveSystem`, `AndroidBuilder`, Android GitHub Actions workflows, `README.md`, `TODO.md`, `UNITY_3D.md`, both Unity package manifests, both Unity editor versions and all active Unity C# sources.

> This is a code-and-configuration review only. Unity Editor was not available in this review environment, so the project was not compiled, played, profiled, or tested on Android. Findings are not a substitute for runtime QA.

**Follow-up:** 12 December 2026 — package manifests and the online-session prototype were rechecked after the dependency migration.

## Executive assessment

The project has substantial gameplay breadth and a clear primary platform (Unity 6.3 LTS / Android). Its biggest current risk is **validation and stability**, not a lack of features. The README and backlog describe many match and career systems, but the active Unity project has no checked-in test suite visible in its tree. CI currently builds Android only when Unity licensing is configured; that verifies buildability, not gameplay correctness.

## Findings

### P0 — Release blockers / reliability

- **Unity dependency resolutions are not locked.** Neither `unity/FC2026Unity` nor `unity_app` contains a `Packages/packages-lock.json`. Their direct versions are explicit in each manifest, but transitive package versions are not recorded. Unity recommends committing the lock file after the Package Manager resolves dependencies. Generate it by opening each project with its pinned Editor, then commit the generated file; do not hand-author it. See [Unity lock file guidance](https://docs.unity3d.com/6000.3/Manual/upm-conflicts-auto.html).
- **A clean Unity dependency/build check could not complete.** The latest Android workflow run for the preceding gameplay commit ended before runner allocation: GitHub reported runner ID 0 and no job steps. The local environment has no Unity Editor installed. This gives no evidence that package resolution or compilation succeeded or failed. Rerun the build after an available Unity runner is configured.
- **No automated tests are present in the active Unity project tree.** The active project has no test assembly or test files identified. Its unused Test Framework package was removed; add it back with a test assembly when active-project tests are introduced. The legacy `unity_app/Assets/Tests` suite belongs to a separate experiment.
- **Android build success is not gameplay validation.** The existing workflow produces a debug APK but does not run automated edit-mode tests, validate scene boot, or smoke-test match start/restart/pause flows. Add separate test stages as tooling permits.
- **Device validation remains an explicit open item.** The backlog itself calls out profiling and touch-response checks on a mid-range Android device. Treat this as a release gate: thermal throttling, frame pacing, memory, touch latency, safe-area layout and long-match stability have not been verified here.

### P1 — Gameplay quality and systems confidence

- **The separate Unity 6.0 prototype has been migrated off the deprecated standalone Lobby and Relay packages.** `unity_app` now pins Multiplayer Services 2.5.1 with Authentication 3.9.1 and Core 1.19.1, and configures UTP Relay data through `AllocationUtils`. Unity lists Multiplayer Services 2.5.1 for Editor 6000.0 and documents this API migration. The package resolver and runtime flow remain unverified because no Unity Editor is available; keep the lock-file and two-device checks open. See [Unity's package compatibility list](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/packages-all/pack-safe/com-unity-services-multiplayer) and [migration path](https://docs.unity.com/en-us/mps-sdk/migration-path).
- **Editor tooling and transport pins now match the selected Editor lines.** The active 6000.3 project uses Unity Version Control 2.14.0; the 6000.0 online prototype uses Unity Version Control 2.15.0 and Unity Transport 2.7.5. Unity lists these versions for the corresponding Editor lines ([6000.3 Version Control](https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe/com-unity-collab-proxy), [6000.0 Version Control](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/packages-all/pack-safe/com-unity-collab-proxy), [6000.0 Transport](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/packages-all/pack-safe/com-unity-transport)). Package resolution still requires opening the projects in Unity and generating their lock files.
- **The online prototype still pins pre-release Netcode for GameObjects 2.6.0.** Unity lists this version under pre-release packages for Editor 6000.0 ([package lifecycle list](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/packages-all/pack-preview/com-unity-netcode-gameobjects)). The prototype's network flow needs an Editor resolve/build and two-device check before its dependency state can be called healthy.

- **Unused UI, Timeline, and test packages were removed from the active match.** A scan of its 28 C# files and tracked scene/assets found no TextMesh Pro, UGUI, Timeline, or Unity Test Framework references. Unity Collaboration and IDE integrations remain editor tools; gameplay uses built-in Unity APIs.
- **Ball and player control have many interacting state flags.** The player controller handles queued/held input, charge states, pass follow, shielding, corner setup/avoidance and off-balance recovery. This makes regressions likely when features overlap. Tests should cover action priority, input cancellation, possession transitions and cooldowns; consider consolidating related flags into explicit state machines as a later refactor.
- **AI tuning needs scenario-based validation.** The AI includes tactical presets, role/anchor logic, triggered runs, pressure and difficulty. Validate repeatable scenarios (team in possession, defending lead, trailing late, corner, wide cross, goalkeeper) and record observed outcomes rather than relying on ad-hoc play.
- **World simulation needs edge-case tests.** Deterministic random generation is valuable for reproducible saves and worlds. Add tests for seed repeatability, valid range bounds, null inputs and empty collections. `DeterministicRandom.Pick` now rejects null or empty arrays with a clear argument error; add edge-case tests when the active Unity test assembly is available.
- **Save migration/recovery needs fixtures.** `CareerSaveSystem` has schema migration and backup-recovery logic. Test each supported legacy schema, malformed JSON, invalid primary with valid backup, future schema and interrupted-write scenarios. Confirm migrated saves preserve user progress.

### P2 — UX, visual polish and maintainability

10. **Screen clipping and safe-area concerns are tracked but need visual QA.** Capture actual in-game screens at common phone aspect ratios and inspect home, career, squad, transfer, pause and match HUD. Record a screenshot baseline so UI changes can be compared.
11. **System complexity is concentrated in large scripts.** `CareerHubManager` and `MatchManager3D` are very large files. Avoid broad rewrites; extract one responsibility at a time with tests around the current behavior.
12. **Build/release workflows should be hardened.** Unity actions are referenced by major version tags, not immutable commit SHAs. Pin actions to reviewed SHAs, keep release secrets out of source, and validate version name/code before creating store-ready builds. Release builds must be tested from a clean checkout.

## Strengths to preserve

- Unity 6.3.24f1 is explicitly pinned in project docs and build workflows.
- Android settings are centralized in `AndroidBuilder`, including IL2CPP, ARM64, package ID and API levels.
- Deterministic world generation supports reproducibility.
- Career save system keeps a backup and has schema migration/future-version checks.
- The game is offline-first and does not request network permissions by default.
- Fictional clubs, players and assets reduce licensing exposure; keep this approach for public builds.

## Recommended release gate

Do not label a release candidate until all of the following are checked on a clean build:

- [ ] Unity project opens without compile errors or missing assets.
- [ ] Automated edit-mode tests pass.
- [ ] Bootstrap and match start reliably.
- [ ] Kickoff, goal, restart, halftime, full-time and pause/resume paths are exercised.
- [ ] Controls work at normal and low frame rates; no stuck inputs after pause or scene changes.
- [ ] Career save, reload, backup recovery and migration scenarios pass.
- [ ] Android profiling on a representative mid-range device records frame rate, memory, heat and input latency.
- [ ] UI safe-area/clipping review is complete.
- [ ] Release signing and versioning are verified without exposing credentials.
- [ ] License review covers any third-party assets, names, logos, likenesses, audio or fonts.
