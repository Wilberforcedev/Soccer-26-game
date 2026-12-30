# Soccer 27 Development Roadmap

This roadmap is based on the repository's active Unity 3D target and the static audit. It intentionally prioritizes stability and validation before adding more features.

## Phase 0 — Stabilize and establish a baseline (P0)
**Goal:** Know what works and make regressions detectable.

- [ ] Open the active project in Unity 6000.3.24f1 and fix compile/import warnings or errors.
- [ ] Capture a baseline build and screenshots of Home, Career, Squad, Transfer Market, Pause and gameplay HUD.
- [x] Create an active Unity Edit Mode test assembly with deterministic RNG, full-range integer bounds, player play-style and world simulation regression tests. Save validation/migration tests remain open.
- [x] Guard deterministic random selection against null and empty arrays with a clear argument error.
- [x] Add tests for invalid utility inputs, including empty-array selection.
- [x] Add a dedicated Unity Edit Mode test workflow; execution still requires an available GitHub runner and configured Unity license.
- [x] Add a repeatable manual smoke-test checklist for clean boot, match actions/restarts, pause/resume, career persistence and Android device checks (`UNITY_SMOKE_TEST.md`).
- [ ] Create a device performance baseline on a mid-range Android phone: FPS/frame time, memory, thermal behavior and touch latency.

**Exit criteria:** Clean Unity compile; test suite passing; baseline documented; no critical blocker in the match loop.

## Phase 1 — Match feel and controls (P1)
**Goal:** Improve responsiveness and readability without changing the core gameplay loop.

- [ ] Tune acceleration, turn response, dribble distance and ball reclaim/collision timing using controlled play scenarios.
- [ ] Validate every control on Android; verify no stuck-held inputs when pausing, losing focus or changing player.
- [ ] Review shot/pass charging feedback, button affordances, stamina, shielding and switch-player feedback.
- [ ] Validate goalkeeper reactions, collisions, rebounds and out-of-play restarts.
- [ ] Review CPU difficulty so difficulty changes decision quality and speed fairly rather than making the AI feel artificially boosted.
- [ ] Test tactical presets with both sides, both attack directions and several score/time states.

**Exit criteria:** Controls feel consistent; no high-severity input/physics defects; AI is fair and repeatable enough for a playable build.

## Phase 2 — AI and tactical scenarios (P1)
**Goal:** Make CPU behavior credible and reduce visible decision errors.

- [ ] Create scenario tests or repeatable play setups for build-up, counterattack, pressing, low block, wide attack, cross, corner and goalkeeper distribution.
- [ ] Tune role spacing and defensive goal-side positioning.
- [ ] Tune run selection, offside constraints, pass selection and shot decisions.
- [ ] Check teammate runs do not collide with the carrier's route or repeatedly trigger identical runs.
- Manual scenario for flank runs: carry beyond halfway in a wide channel, confirm one same-side defender overlaps outside or midfielder underlaps inside, repeat on the opposite flank, and confirm the run stays onside.
- [ ] Add a lightweight match telemetry/debug overlay (decision, target, tactic, possession owner) behind a developer toggle.
- [ ] Review CPU difficulty and tactics as a matrix, not one-at-a-time subjective changes.

**Exit criteria:** Documented scenarios produce acceptable decisions across difficulty/tactic combinations; no obvious AI exploit.

## Phase 3 — Career integrity and progression (P1/P2)
**Goal:** Ensure the long-running career loop remains coherent.

- [ ] Add save migration fixtures for supported schemas.
- [x] Add Edit Mode coverage for career save/load round-trips and recovery from a corrupt primary save using the previous backup.
- [ ] Verify league/cup fixture order, table updates, tie-breaks, season rollover and awards.
- [ ] Validate transfer rules, squad minimum/maximum, goalkeeper requirement, budgets and contract expiry.
- [x] Add transfer regression tests for foreign signings, squad minimum and goalkeeper protection, full-world move-history capacity, and latest-move normalization.
- [x] Check AI transfer windows preserve the managed squad and keep within the 24-move limit in long-running careers.
- [ ] Review persistence boundaries; ensure every player-visible change survives reload and is intentionally stored or regenerated.
- [x] Compare a complete season and the next opening fixture with and without reloading after each match in the offline .NET tests.
- [x] Let managers play or simulate each club fixture. Use the selected XI, fitness and tactics, save one report after confirmation and reject stale results.
- [ ] Verify the switch from a simulated league game to a 3D cup tie in Unity and on Android.
- [x] Keep the latest 34 career results with scorers, assists, shootouts and team statistics. Test duplicate results and migration from version 8.
- [ ] Verify multiple seasons, interrupted saves and report navigation in Unity and on Android.

**Exit criteria:** A career can progress, save, close, reopen, and finish a season without data loss or invalid squads.

## Manager-depth benchmark — Soccer Manager 2027 feature set

Use SM27 as a product benchmark, not as a source of copied assets or claims. The goal is to make Soccer 27 a deeper club-management game while preserving the existing Unity match engine and deterministic career simulation.

### Existing foundations to build on
- [x] Career transfer market with domestic/foreign scouting prices, transfer fees, wages, contracts, free agents and AI transfer windows.
- [x] League season simulation, standings, calendar progression, national cup and season honours.
- [x] Match tactics and tactical presets, including balanced, high press and counter attack.
- [x] Worldwide generated player/club database and 3D match presentation.
- [ ] Validate the complete management loop in a real Unity build and on Android hardware.

### Next manager systems
- [x] **Player development foundation:** per-player training focus, one session per matchweek, attribute progression, potential caps, schema migration and persistent save data.
- [x] Preview training points and fitness at three intensities, rest individual players and apply ageing, retirement and replacement rules each season.
- [x] **Youth academy** with four seasonal prospects, age-based potential, promotion, first-team registration and an optional guaranteed start in the next fixture.
- [x] **Club facilities** with three paid upgrades per facility, budget confirmation, immediate training gains and intake bonuses starting next season.
- [x] **Squad training** with a player-by-player preview, shared individual and team limits, progress carryover and one save for the entire squad.
- [x] Manage the national team of any of the 128 club countries. Call up a starting XI and play or simulate a seasonal eight-country Nations Cup with separate scores and titles.
- [ ] Verify international kick-off, national team selection and the return to club play in Unity and on a physical Android device.
- [x] Add optional two-division careers with promotion, relegation and last season’s final tables. Keep existing single-league saves unchanged.
- [ ] Validate the league choices and both standings screens on a phone. Play a promoted club’s first 3D match and reload the result.
- [ ] **Match engine quality:** improve movement, animation blending, ball response, goalkeeper decisions and tactical shape using repeatable scenarios and device profiling.

### Data and licensing policy
The current world database is generated and fictional. Do not describe clubs, players, kits, crests or competitions as official or real-world licensed content unless the project has verified rights and an appropriate data source. Real-player databases and official league branding are a separate licensing/data decision, not a code-only feature.

### Delivery order
1. Finish career/save/contract regression coverage and obtain a clean Unity test/build baseline.
2. Implement player development and youth intake as deterministic, testable career systems.
3. Validate facility investment and squad training on a device using the [Unity smoke tests](UNITY_SMOKE_TEST.md).
4. Validate the Nations Cup and optional two-division careers in a live build before expanding the default career format.
5. Polish 3D match motion only against profiler evidence and repeatable gameplay scenarios.

## Phase 4 — UX and visual quality (P2)
**Goal:** Consistent, polished presentation across devices.

- [ ] Capture screenshots at narrow phone, tall phone and tablet/desktop aspect ratios.
- [ ] Fix clipping, text truncation, button overlap, safe-area and scrolling issues.
- [ ] Establish spacing, typography, color, card and button tokens in one UI style system.
- [ ] Improve transitions and loading feedback; avoid blocking long world generation.
- [ ] Review contrast, text readability and touch target sizes.
- [ ] Add player/team presentation polish only after UI layout is stable.

**Exit criteria:** No major layout defect in reviewed screens; navigation is understandable and touch targets are comfortable.

## Phase 5 — Android performance and release readiness (P0 for launch)
**Goal:** Ship a repeatable, reliable Android package.

- [ ] Profile actual device hardware and define target frame-rate tiers.
- [ ] Optimize high-cost rendering, shadow distance/resolution, physics update cost, UI rebuilds and player animation only based on profiler evidence.
- [ ] Test low-memory recovery, background/resume, orientation and long sessions.
- [ ] Pin GitHub Actions dependencies to reviewed immutable commit SHAs.
- [ ] Validate version name/code, release signing, AAB and optional APK outputs from a clean CI run.
- [ ] Check privacy/network permissions and third-party asset licenses.
- [ ] Prepare store assets, screenshots, changelog, support/contact details and release notes.

**Exit criteria:** Clean signed release build, no unexplained permissions, no critical crash/softlock in smoke testing, performance profile attached to release notes.

## Suggested next sprint (small and achievable)

1. Establish a compile + Edit Mode test baseline.
2. Add deterministic RNG and world simulation tests.
3. Add career save migration/recovery tests.
4. Capture actual Android gameplay and menu screenshots.
5. Fix the highest-impact defect found in those tests or screenshots.
6. Profile a 10-minute match on target hardware and document the result.

## Working rules

- Keep Unity as the sole active match/gameplay target; avoid feature work in retired prototypes.
- Each gameplay feature should include at least one reproducible scenario or test.
- Prefer small commits; avoid broad rewrites of the large manager scripts.
- Keep credentials, keystores and local build output out of Git.
- Update this roadmap and `TODO.md` when a phase exit criterion is completed.

- [x] Add league result and matchweek regression tests covering score validation, cross-league rejection, full fixture simulation, standings consistency and calendar advancement.
- [x] Add national cup regression tests for bracket determinism, round scheduling, penalty shootouts, cup/league fixture sequencing and save normalization.
