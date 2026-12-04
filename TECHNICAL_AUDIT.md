# Soccer 27 Technical Audit

**Audit date:** 2 December 2026  
**Scope:** Static review of the active Unity 3D project and repository configuration.  
**Reviewed files:** `BallController`, `FootballPlayerController`, `SimpleFootballAI`, `WorldSimulation`, `WorldRandom`, `CareerSaveSystem`, `AndroidBuilder`, Android GitHub Actions workflows, `README.md`, `TODO.md`, and `UNITY_3D.md`.

> This is a code-and-configuration review only. Unity Editor was not available in this review environment, so the project was not compiled, played, profiled, or tested on Android. Findings are not a substitute for runtime QA.

## Executive assessment

The project has substantial gameplay breadth and a clear primary platform (Unity 6.3 LTS / Android). Its biggest current risk is **validation and stability**, not a lack of features. The README and backlog describe many match and career systems, but the active Unity project has no checked-in test suite visible in its tree. CI currently builds Android only when Unity licensing is configured; that verifies buildability, not gameplay correctness.

## Findings

### P0 — Release blockers / reliability

1. **No automated tests are present in the active Unity project tree.** The Test Framework package is installed, but the active project has no test assembly or test files identified. The legacy `unity_app/Assets/Tests` suite belongs to a separate experiment, not the active project. Add test coverage before expanding systems.
2. **Android build success is not gameplay validation.** The existing workflow produces a debug APK but does not run automated edit-mode tests, validate scene boot, or smoke-test match start/restart/pause flows. Add separate test stages as tooling permits.
3. **Device validation remains an explicit open item.** The backlog itself calls out profiling and touch-response checks on a mid-range Android device. Treat this as a release gate: thermal throttling, frame pacing, memory, touch latency, safe-area layout and long-match stability have not been verified here.

### P1 — Gameplay quality and systems confidence

4. **Ball and player control have many interacting state flags.** The player controller handles queued/held input, charge states, pass follow, shielding, corner setup/avoidance and off-balance recovery. This makes regressions likely when features overlap. Tests should cover action priority, input cancellation, possession transitions and cooldowns; consider consolidating related flags into explicit state machines as a later refactor.
5. **AI tuning needs scenario-based validation.** The AI includes tactical presets, role/anchor logic, triggered runs, pressure and difficulty. Validate repeatable scenarios (team in possession, defending lead, trailing late, corner, wide cross, goalkeeper) and record observed outcomes rather than relying on ad-hoc play.
6. **World simulation needs edge-case tests.** Deterministic random generation is valuable for reproducible saves and worlds. Add tests for seed repeatability, valid range bounds, null inputs and empty collections. `DeterministicRandom.Pick` now rejects null or empty arrays with a clear argument error; add edge-case tests when the active Unity test assembly is available.
7. **Save migration/recovery needs fixtures.** `CareerSaveSystem` has schema migration and backup-recovery logic. Test each supported legacy schema, malformed JSON, invalid primary with valid backup, future schema and interrupted-write scenarios. Confirm migrated saves preserve user progress.

### P2 — UX, visual polish and maintainability

8. **Screen clipping and safe-area concerns are tracked but need visual QA.** Capture actual in-game screens at common phone aspect ratios and inspect home, career, squad, transfer, pause and match HUD. Record a screenshot baseline so UI changes can be compared.
9. **System complexity is concentrated in large scripts.** `CareerHubManager` and `MatchManager3D` are very large files. Avoid broad rewrites; extract one responsibility at a time with tests around the current behavior.
10. **Build/release workflows should be hardened.** Unity actions are referenced by major version tags, not immutable commit SHAs. Pin actions to reviewed SHAs, keep release secrets out of source, and validate version name/code before creating store-ready builds. Release builds must be tested from a clean checkout.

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
