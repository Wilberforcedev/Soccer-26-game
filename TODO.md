# Unity gameplay improvement backlog

## Match feel

- [x] Make CPU attackers consider nearby pressure, open shooting space, and player passing/shooting skill.
- [x] Use actual shot distance and visible goal angle so CPU players avoid routine shots from wide positions, including free kicks.
- [x] Keep defending players closer to a goal-side position while preserving their starting shape.
- [x] Award free kicks or penalties after failed rear tackles, with a higher foul risk for aggressive CPU pressing.
- [x] Build defensive walls on dangerous free kicks, hold CPU and user-controlled players until the kick, and ensure CPU takers release play.
- [x] Keep the awarded team’s nearby teammates available as short free-kick options.
- [x] Check penalty-area fouls toward the opponent's goal so penalties are awarded at the correct end.
- [x] Let play continue briefly after fouls when the fouled team retains possession; bring play back if possession is lost.
- [x] Stage penalty players behind the mark, hold them until the kick, and keep the taker on the spot while aiming.
- [x] Select CPU penalty takers by shooting ability, with stamina as a small tie-breaker.
- [x] Select CPU direct free-kick takers by shooting ability, with stamina as a small tie-breaker.
- [x] Let pressured CPU defenders clear danger from their own defensive third.
- [x] Add acceleration to carried-ball movement so the ball responds less like it is attached to the player.
- [x] Make difficult first touches more likely under pressure and at higher incoming ball speeds.
- [x] Let consecutive defensive switches cycle to another nearby outfielder instead of immediately returning to the last player.
- [x] Add hold-to-charge shooting with a visible mobile power readout and a small accuracy trade-off at full power.
- [ ] Tune the new decisions and ball response through in-game play on desktop and Android.
- [x] Improve off-ball support runs, attacking width, and coordinated pressing.
- [x] Add a manual curved run command that targets open space and respects the offside line.
- [x] Add automatic wide-channel overlaps and underlaps when a teammate carries into the attacking flank.
- [x] Add a Pass & Follow option that sends the passer on a limited curved continuation after a successful pass.
- [x] Let intended CPU receivers attack incoming passes and crosses instead of holding formation.
- [x] Assign one non-chasing defender to cover an opponent's intended receiver while the pass is in flight.
- [x] Improve goalkeeper positioning, predicted shot-plane reactions, and skill-based parries that send fast low shots into playable rebound areas.
- [x] Assign loose-ball and pressing chases by estimated arrival time, including pace, stamina, and current momentum.
- [x] Vary AI goalkeeper distribution by pressure: lofted outlet when crowded, ground pass when unpressured, clearance if no outlet is available.
- [x] Let goalkeepers sweep for safe loose balls inside the penalty area while preserving shot-save priority.
- [x] Add halftime team tactics: balanced, high press, and counter attack.
- [x] Give CPU opponents deterministic club-specific tactical identities and adapt their approach to the scoreline and time remaining.
- [x] Allow tactical presets to be changed from the pause menu and keyboard during live play.
- [x] Add pause-menu and keyboard CPU difficulty presets that tune opponent speed and on-ball decisions.
- [x] Add independent pause-menu and keyboard difficulty presets for user-team AI teammates and CPU opponents.
- [x] Add a held call-for-pressure control that sends one AI teammate to close down the opposing ball carrier.
- [x] Keep AI support defenders at a goal-side contain distance and leave tackles to the user.
- [x] Reduce AI defender reach on opponent-touched loose balls while preserving full manual interception reach.
- [x] Add on-ball shielding with slower movement and stronger resistance to tackles while held.
- [x] Add low-driven shots for close-range and one-on-one finishing.
- [x] Add lofted passing with a quick-tap ground pass and a hold-to-lob mobile control.
- [x] Add manually aimed, hold-to-charge ground and through dink passes with desktop and mobile controls.
- [x] Scale AI through-ball lead by pass distance so short combinations are not overhit.
- [x] Score pass lanes using defender movement during estimated ball travel and the pass's estimated kick speed.
- [x] Score receiver openness at the predicted pass destination.
- [x] Add skill-weighted movement recovery and a stumble response after a carrier is bumped.
- [x] Add manual jockey movement, faster turning, and longer user-controlled stand-tackle reach.
- [x] Use balance, agility, and dribbling ratings together in stumble recovery and carried-ball response.
- [ ] Tune shoulder-contact thresholds and dribble response through Unity playtesting.
- [x] Add dedicated balance, agility, and dribbling ratings to player match profiles.
- [x] Add rating-earned PlayStyles with focused match and CPU decision bonuses, plus responsive career profile badges
- [x] Add crosses aimed into attacking space from wide positions, including CPU delivery when a runner is in the box.
- [x] Aim CPU crosses toward an onside, relatively open box runner and use cutbacks near the byline.
- [x] Add hold-to-charge crossing power on desktop and mobile while retaining joystick/keyboard aim.
- [x] Add timing- and skill-dependent aerial headers from crosses, with CPU attempts near goal.
- [x] Add a user-controlled corner setup phase with attackers and defenders moving into the box before delivery.
- [x] Add corner avoidance and shielding controls during the setup phase.
- [x] Add controlled overhead throw-ins from hand height, with an animated delivery and a nearby teammate target.
- [x] Keep human restart takers at the ball and make CPU throw-in takers release play promptly.
- [x] Stage throw-in takers at the exit point, facing the field, and move opponents at least 2 m away.
- [x] Place touchline restarts at the ball's crossing point, including near the goal lines.
- [x] Trigger out-of-play restarts when the full scaled ball crosses a boundary.
- [x] Resolve simultaneous corner exits from the first boundary crossed and use that crossing point.
- [x] Enforce basic offside positions on passes and restart play with an indirect free kick when an offside player touches the ball.
- [x] Respect throw-in, corner, and goal-kick exemptions when selecting pass and cross receivers.
- [x] Prevent direct goals from throw-ins and offside indirect free kicks, awarding the correct goal kick or corner.
- [x] Award an indirect free kick when a restart taker touches the ball twice before another player.
- [x] Award a corner when a direct free kick enters the kicker's own goal without another player touching it.
- [x] Award a corner when a goal kick or corner enters the taker's own goal without another player touching it.
- [x] Award a corner when a kickoff goes directly into the kicker's own goal.
- [x] Stage opponents outside the penalty area for goal kicks and hold them there until the ball is kicked.
- [x] Give restart takers forced possession even while live play is stopped.
- [x] Keep offside restarts at the offence spot inside the defending team's own goal area.
- [x] Keep offside candidates active through opponent deflections and saves until a player gains control.
- [x] Recalculate offside positions on every deliberate kick, including shots and clearances.
- [x] Keep offside active after goalkeeper saves but reset it after an outfield player's failed control attempt.
- [x] Add contextual movement animation for turns and ball-carrying, with sprinting, passing, and shooting actions.

## Career management and player development

- [x] Add per-player training focus and one-session-per-matchweek limits.
- [x] Persist training progress, attribute bonuses and potential in career saves.
- [x] Apply career development to squad clones without mutating generated world data.
- [x] Migrate existing career saves to the player development schema.
- [x] Add youth academy intake, prospect development and first-team promotion.
- [x] Let the manager guarantee one start in the next fixture and use the same lineup for the pitch preview and match.
- [x] Add training ground and youth academy investment, with budget checks, permanent levels and save recovery.
- [x] Preview and train eligible players together using their saved focus and keep surplus training points.
- [x] Add training intensity, rest, match fitness, weekly recovery, age-related decline and retirement.
- [x] Add national call-ups, three international rounds and 3D or simulated Nations Cup fixtures without changing the club schedule.
- [x] Compare two full club seasons with and without international results, including reloads.
- [x] Offer single-league and two-division starts, promote and relegate two teams each season and show both current and previous tables.
- [x] Test both divisions across cup weeks, club transfers, national selection, season changes and save recovery.
- [x] Add confirmed club simulation to Match Preview with season-end warnings, a saved scorecard, retry protection and a link back to the career.
- [x] Fill vacant positions from available reserves when a small squad includes fewer than ten outfield players.
- [ ] Run career Edit Mode tests and Play Mode tests for international matches, promotion and the transition from simulation to 3D in a licensed Unity runner.

## Dependency and build health

- [ ] Open both Unity projects in their pinned Editor versions, resolve packages, verify Android/project compilation, and commit the generated `Packages/packages-lock.json` files.
- [ ] Resolve `unity_app` package dependencies in Unity 6.0.1f1 and validate Lobby/Relay host and join on two devices.
- [ ] Rerun the Unity Android CI build once a runner is available; the last attempted run did not allocate one.
- [x] Migrate the separate `unity_app` online prototype from standalone Lobby/Relay packages to the Multiplayer Services SDK.
- [x] Clean up lobby membership when online host or join setup fails.
- [x] Align Unity Version Control and Unity Transport package pins with releases for each project's Editor line.

## Mobile quality

- [x] Add a match pause/resume overlay with mobile touch and desktop keyboard controls.
- [x] Share a safe-area layout for goals, match statistics and actions at pause, half time and full time.
- [x] Show scorers, assists, own goals and running scores across both halves. Check final-frame goals before the whistle.
- [ ] Profile the active Unity scene on a mid-range Android device.
- [ ] Tune rendering and input responsiveness after the first on-device review.

## Screen UI and Soccer 27 branding

- [x] Add a separate Soccer 27 home screen with routes to match, career, tournaments, squad, kits, and the player market.
- [x] Share responsive typography, safe-area panels, and button styles across career and match screens.
- [x] Fix the career match preview team-name clipping and match HUD safe-area collisions.
- [ ] Capture and review current Unity screens on phone and desktop builds.
- [ ] Profile rendering and touch response on a mid-range Android device.
