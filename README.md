# Soccer 27

**[Play the browser demo](https://fc2026-ten.vercel.app/)** · [Unity screens](#unity-screens) · [Mobile screenshots](#mobile-gallery) · [Desktop screenshots](#latest-desktop-gameplay) · [Run the 3D game](#open-and-run)

Take a club through a season, build your squad and play the next fixture. The 3D Android game runs in **Unity 6.3 LTS**. The browser demo has its own 2D match engine and saves your club on this device.

## Unity screens

Tesu Stars are second in the Uganda Top Flight. Review their 4–1 win over Saman United, then set up the squad for a trip to Teso City in week six. Select any preview to see it at full size.

[![Home showing Tesu Stars, the season record and the trip to Teso City](ui-previews/unity/home.png)](ui-previews/unity/home.png)

| Career | Squad & tactics |
| --- | --- |
| [![Career dashboard with the last five results and next fixture](ui-previews/unity/dashboard.png)](ui-previews/unity/dashboard.png) | [![Starting eleven in a 4-3-3 formation with substitutes beside the pitch](ui-previews/unity/squad.png)](ui-previews/unity/squad.png) |
| **Squad list** | **Player profile** |
| [![Chalo Achieng selected in goal for the next match with 82% fitness](ui-previews/unity/squad-list.png)](ui-previews/unity/squad-list.png) | [![Faua Ndegwa's attributes and the fitness cost of a passing session](ui-previews/unity/player-profile.png)](ui-previews/unity/player-profile.png) |
| **Match statistics** | **Goals and assists** |
| [![Possession, shots and tackles for Tesu Stars and Saman United](ui-previews/unity/match-stats.png)](ui-previews/unity/match-stats.png) | [![Goal times, scorers and assists beside the recent results](ui-previews/unity/match-reports.png)](ui-previews/unity/match-reports.png) |
| **Kit room** | **Match preview** |
| [![Tesu Stars home colours and kit presets](ui-previews/unity/kit-room.png)](ui-previews/unity/kit-room.png) | [![Tesu Stars and Teso City with the options to simulate or kick off](ui-previews/unity/match-preview.png)](ui-previews/unity/match-preview.png) |

<details>
<summary><strong>See the Unity screens in portrait</strong></summary>

| Home | Career | Squad |
| --- | --- | --- |
| [![Club and next opponent above the Play button](ui-previews/unity/portrait-home.png)](ui-previews/unity/portrait-home.png) | [![Career shortcuts and next match](ui-previews/unity/portrait-dashboard.png)](ui-previews/unity/portrait-dashboard.png) | [![Squad list with player ratings and fitness](ui-previews/unity/portrait-squad.png)](ui-previews/unity/portrait-squad.png) |
| **Player profile** | **Kit room** | **Match preview** |
| [![Player attributes and training choices on a phone](ui-previews/unity/portrait-player-profile.png)](ui-previews/unity/portrait-player-profile.png) | [![Home kit and alternate colours](ui-previews/unity/portrait-kit-room.png)](ui-previews/unity/portrait-kit-room.png) | [![Away match at Teso Stadium with lowest starting fitness highlighted](ui-previews/unity/portrait-match-preview.png)](ui-previews/unity/portrait-match-preview.png) |

| Match statistics | Goals and assists |
| --- | --- |
| [![Match statistics above a list of past fixtures](ui-previews/unity/portrait-match-stats.png)](ui-previews/unity/portrait-match-stats.png) | [![Scorers and assists on separate lines on a narrow phone](ui-previews/unity/portrait-match-reports.png)](ui-previews/unity/portrait-match-reports.png) |

</details>

These are layout previews rendered from the [Unity menu code](unity/FC2026Unity/Assets/Scripts/Core/CareerHubManager.cs) outside the Editor. Fonts and portrait shading are approximate. The native squad scrollbar is omitted.

## Browser screenshots

Jump to the [phone gallery](#mobile-gallery) to compare the controls in attack and defence. The desktop screenshots come from the deployed browser game.

[Open Soccer 27](https://fc2026-ten.vercel.app/) and select **Play Match → Kick Off**. On a phone, use the joystick and action buttons. On a keyboard, move with **WASD** or the arrow keys, pass (or switch defenders) with **Space**, shoot with **J** and tackle with **K**. **Shift** sprints toward goal in attack or toward the ball in defence.

Live matches start at halfway. The opponent presses with an outfielder and attacks only when it wins the ball. Gold outlines identify the ball carrier or selected player. When defending, **PASS** becomes **SWITCH**; tap it (or tap a blue player) to select a defender. Move close and tackle to recover possession. Passing favours open lanes and shooting favours close, central chances. Tap any blue teammate to pass directly to them, or use **PASS / Space** to let the engine choose. Goals restart at halfway, the away side starts the second half, and saved or missed shots change possession.

The match preview shows each opponent's game-defined playing style: possession teams seek forward passes, high-press teams close down faster, and counter-attack teams carry the ball forward more quickly. Both live and simulated fixtures use these opponent profiles. These styles and ratings are gameplay settings, not real-world club statistics.

For a quick result, choose **Play Match → Simulate → Confirm Simulation**. The game uses your starting eleven, fitness, formation and tactics. Each starter spends up to eight fitness points. You can cancel before confirming. Drawn cup ties go to penalties. The standalone Penalty Shootout stays manual.

### Latest desktop gameplay

**Match preview with opponent playing style**

[![Match preview showing the opponent's playing style and the starting XI's fitness](ui-previews/ui-match-preview-desktop.jpg)](ui-previews/ui-match-preview-desktop.jpg)

**Live match in defence**

[![The opponent carries the ball, Switch and Tackle are available and Shoot is disabled](ui-previews/ui-defending-desktop.jpg)](ui-previews/ui-defending-desktop.jpg)

**Full-time match report**

[![Actual simulated result with both teams' possession, shots, passing accuracy and tackles](ui-previews/ui-report-desktop.jpg)](ui-previews/ui-report-desktop.jpg)

### Mobile gallery

These screenshots come from the [browser game](public/index.html) running in Chromium with touch enabled at 390 × 844. Select a screenshot for the full-size view. The [landscape match](ui-previews/ui-match-landscape.png) shows the same defensive play at 667 × 375.

| Club hub | Match preview | Live match |
| --- | --- | --- |
| [![Club hub with the next fixture and club budget](ui-previews/ui-home-mobile.png)](ui-previews/ui-home-mobile.png) | [![Match preview with both teams and the kick-off button](ui-previews/ui-kickoff-mobile.png)](ui-previews/ui-kickoff-mobile.png) | [![Browser match with clock, fitness, joystick and four actions](ui-previews/ui-match-mobile.png)](ui-previews/ui-match-mobile.png) |

| Defending | Pause menu | Penalty shootout |
| --- | --- | --- |
| [![Barcelona in possession with Switch and Tackle active](ui-previews/ui-defending-mobile.png)](ui-previews/ui-defending-mobile.png) | [![Paused at 0–0 with options to resume, change the squad or open settings](ui-previews/ui-pause-mobile.png)](ui-previews/ui-pause-mobile.png) | [![The taker faces the keeper for the first penalty](ui-previews/ui-shootout-mobile.png)](ui-previews/ui-shootout-mobile.png) |

Use **Match Preview → Squad & Tactics** to change the team and return to the same fixture. During a match, open **Pause → Squad & Tactics** or wait for half-time. When you resume, the ball stays where you left it, even after a reload.

**Career → Results** keeps the last 34 completed matches on this device, newest first. Tap a result to review the goals, substitutions and both teams' possession, shots, pass attempts, pass accuracy and tackles won. Older reports retain their original home-side summaries. The form strip shows your last five results with the newest on the right. Older saves start recording results from the next completed match.

| Recent form | Results | Match report |
| --- | --- | --- |
| [![Career showing the last five results and upcoming fixtures](ui-previews/ui-career-mobile.png)](ui-previews/ui-career-mobile.png) | [![Five saved league results, newest first](ui-previews/ui-results-mobile.png)](ui-previews/ui-results-mobile.png) | [![A 2–0 win over Girona with possession, shots, passing accuracy, tackles and goals](ui-previews/ui-report-mobile.png)](ui-previews/ui-report-mobile.png) |

<details>
<summary><strong>See how to pick the starting XI, make a substitution and choose a captain</strong></summary>

- **Auto Select** favours natural positions, then compares fitness and rating. Review the proposed eleven before choosing **Apply XI**. Changing formation alone keeps the same eleven on the pitch.
- **Sub On** lets you choose who comes off. You can also tap a starter and choose **Choose Substitute**. Only another goalkeeper can replace the keeper. Check the names before you confirm.
- **Captain** lets you choose a starter. A gold **C** marks the captain. If the captain comes off, the replacement takes the armband.
- Tap a substitute's name to inspect attributes, train or restore fitness. Players who spend a whole league fixture on the bench recover 12 fitness points, up to 100%.

| Squad | Auto Select | Confirm a substitution |
| --- | --- | --- |
| [![Starting eleven with the captain marked and substitutes below](ui-previews/ui-squad-mobile.png)](ui-previews/ui-squad-mobile.png) | [![Suggested starters with two players coming off the bench](ui-previews/ui-auto-select-mobile.png)](ui-previews/ui-auto-select-mobile.png) | [![Endrick selected to replace Mbappé before confirmation](ui-previews/ui-substitution-mobile.png)](ui-previews/ui-substitution-mobile.png) |

| Player profile | Kit room |
| --- | --- |
| [![Captain's shirt, fitness, training and attributes](ui-previews/ui-player-mobile.png)](ui-previews/ui-player-mobile.png) | [![Kit selection and equipped shirt](ui-previews/ui-kit-mobile.png)](ui-previews/ui-kit-mobile.png) |

</details>

<details>
<summary><strong>See competitions, the store and wider screens</strong></summary>

| Tournaments | Player market |
| --- | --- |
| [![Competitions and cup entry](ui-previews/ui-tournament-mobile.png)](ui-previews/ui-tournament-mobile.png) | [![Player prices and featured pack](ui-previews/ui-store-mobile.png)](ui-previews/ui-store-mobile.png) |

**Landscape match**

[![Landscape match with the controls below the pitch](ui-previews/ui-match-landscape.png)](ui-previews/ui-match-landscape.png)

**Desktop club hub**

[![Browser demo home screen with a sidebar, next match and club summary](ui-previews/ui-home-desktop.jpg)](ui-previews/ui-home-desktop.jpg)

</details>

<details>
<summary><strong>Refresh the gallery after a UI change</strong></summary>

**Unity** — Set the Game view to 960 × 540 or 390 × 844 and open the desired screen in Play Mode. Choose **Soccer 27 → Capture Game View...** and save the PNG in [ui-previews/unity](ui-previews/unity). Keep the existing filename to update its preview.

**Browser** — Run the following from the repository root. The [capture script](tools/capture_previews.py) opens the local demo in a fresh Chromium profile, navigates through the screens and checks that match controls fit before replacing the screenshots.

```sh
python3 -m pip install playwright
python3 -m playwright install chromium
python3 -B tools/test_browser_game.py
python3 tools/capture_previews.py
```

To update only the phone and landscape images, run `python3 tools/capture_previews.py --mobile-only`. The script plays through a change of possession, pauses the match and opens a separate penalty shootout.

</details>

## Project status

| Project | Role |
| --- | --- |
| [Unity 3D](unity/FC2026Unity) | Active football match, player movement, ball physics, match AI, camera, and Android build |
| [Football World Unity project](unity_app) | Separate career and roster experiment for Unity 6000.0.1f1 |
| [Flutter experiment](flutter_app) | Mobile interface and widget tests |
| [Browser demo](https://fc2026-ten.vercel.app/) | Playable club hub and 2D matches with browser saves |

The Android build comes from Unity 3D. The browser demo runs directly from HTML, CSS and JavaScript.

## Unity match prototype

The current 3D build includes:

- Regulation pitch with flat painted lines, mowing bands, worn goalmouths and floodlights
- Corner flags sit at the line intersections, clear of the restart ball. All four share one animated fabric mesh.
- Four stepped stands use one mesh each. Supporters wear the match kit colours, sway during play and raise scarves when their team scores. Devices without the crowd shader use static stands.
- A cyan ring follows the controlled player. Their portrait, shirt number and surname stay beside the stamina bar while it switches to shot power or a queued one-touch action. Soft contact shadows help judge ball height and player position.
- Match shirts carry each starter’s squad number on both sides, with contrasting trim and a chest crest. Goalkeepers wear chevrons, and conflicting kits switch colours for the match.
- Players retain their roster hairstyles through transfers. Off the ball they turn to follow passes and look up at crosses, with faster tracking for the intended receiver.
- Players have tapered sleeves, forearms, thighs, contoured calves and flat-soled boots. Paired limbs share geometry. Elbows flex on the forward arm swing and extend on the backswing.
- Directional running, side steps and backpedalling with bending knees, planted boots and left- or right-footed kick follow-through
- Players open the inside of the boot for ground passes and lift the foot for crosses. Short, low passes directly behind an outfield player can use a backheel.
- Shot animations turn the hips and planted boot toward the launch direction. Low drives extend forward, chips lift the toe, and finesse shots sweep sideways.
- A 32-panel match ball rolls with ground travel and shows backspin on lofted deliveries. A short trail follows fast shots.
- Double-sided goal nets ripple where a scoring shot lands. The camera holds on the net, then arcs in front of the scorer for the celebration. The normal broadcast view returns at kickoff.
- Rigidbody football physics, passing, shooting, tackling, goalkeeper behavior, and positional AI
- Keepers read the spin on a shot and time their dives for where the ball will reach them. A keeper off the line meets the ball earlier in its curve.
- Goalkeepers catch some fast low shots based on defending skill and parry others into live rebound areas
- Keepers cradle clean catches with both gloves through landing and recovery. Tackles cannot dislodge a held ball, and AI keepers drop the ball to their preferred boot before choosing a pass or clearance.
- Outfield players cushion low passes with the near boot and lift a knee for bouncing deliveries. Queued one-touch actions take priority.
- Throw-in takers hold the ball overhead with both hands, plant their feet and turn toward the receiver. The ball launches from between the palms.
- Crosses into space, timed player headers, and curved runs that respect the offside line
- Automatic wide support sends one nearby defender on an outside overlap or midfielder on an inside underlap, with the run kept onside
- Manually aimed and charged ground and through dink passes
- Failed rear tackles can draw free kicks or penalties, with more foul risk from aggressive CPU pressing
- Pressure-aware clearances from CPU defenders near their own goal
- AI goalkeepers face upfield, use ground passes when free and lofted passes under pressure, and clear toward the less crowded flank if outlets are unsafe. Clean keeper passes transfer control to your receiver unless you switch manually.
- Goalkeepers can sweep out for safe loose balls inside their penalty area while keeping shot reactions ahead of collection
- Teammate defenders hold a goal-side contain distance so the user can switch in and tackle manually
- Defenders share interception duties. One player moves to meet the ball while a separate defender tracks the intended receiver from the goal side. Holding Pressure still designates the presser.
- AI outfield defenders have shorter control reach on opponent-touched loose balls, while a user-controlled defender keeps full interception reach
- CPU opponents have deterministic, club-specific tactical identities and shift between balanced, high-press, and counter-attacking approaches as the score changes
- Balance, agility, and dribbling affect stumble recovery and ball control when a carrier rides a shoulder challenge
- Rating-earned PlayStyles appear as badges on career player profiles and add small gameplay strengths: Rapid sprinting, Technical close control, Finesse Shot accuracy and curl, Intercept loose-ball reach, Aerial heading, and Pinged Pass range/accuracy. CPU players also use Finesse Shot and Pinged Pass strengths when choosing actions
- keyboard and Android touch controls
- The broadcast camera follows the intended receiver and adjusts for high crosses. It widens to include both posts near goal on landscape screens and prioritises the ball in portrait.
- Goal celebrations show the scorer, shirt number, minute and assist. The match review tracks goals and statistics across both halves.
- generated fictional clubs, players, and kits
- a career in any of 128 countries with one or two divisions, up to 4,096 fictional clubs and 102,400 generated players, domestic cups, the Nations Cup, transfers, scouting, contracts and career saves

The match AI and physics are still being improved. Current work is focused on more deliberate attacking choices, better defensive shape, and less rigid ball control.

## Current priorities

- Check narrow screens, touch targets and text sizing on Android devices.
- Compare the layout previews with Game View captures and add on-device screenshots of the 3D match.
- Complete Android playtesting and profiling, including the remaining items in [TODO.md](TODO.md).

## Open and run

Use Unity **6000.3.24f1** with Android Build Support, Android SDK & NDK Tools, and OpenJDK installed.

1. Open Unity Hub.
2. Select **Add > Add project from disk**.
3. Open `unity/FC2026Unity`.
4. Open `Assets/Scenes/Bootstrap.unity` and press **Play**.

See [UNITY_3D.md](UNITY_3D.md) for Android builds and the project details.

## Controls

Open **Settings** from the home screen for the touch and keyboard controls. On smaller screens, use the arrows to page through the guide. During a match, long team names switch to club codes when space is tight.

### Windows and Unity Editor

- **WASD / Arrow keys** — move
- **Shift** — sprint
- **Hold Space** — charge a shot; release to shoot or head a reachable aerial ball
- **E** — ground pass; hold briefly for a lofted pass; tap to throw overhead at a throw-in
- **R** — lofted pass
- **Hold T** — charge a manual dink pass; aim with **WASD / Arrow keys**, release to pass
- While holding **T**, press **Q** to choose a manual dinked through pass
- **Hold F** — charge a cross from a wide attacking position; aim with **WASD / Arrow keys**, release to deliver
- **Enter** — confirm corner positioning and take control of the corner taker
- **Hold Z** — avoid opponents during corner setup; **hold V** to shield your position
- **G** — trigger a curved teammate run; hold **E** and tap **G** to arm Pass & Follow
- **Q** — through ball
- **X** — tackle
- **Hold Left Alt** — jockey with a low stance and quick side steps. The defender tracks the carrier through small touches and turns toward an exposed ball.
- **C** — call a teammate to pressure the ball carrier while held
- **V** — shield the ball while held
- **B** — low-driven shot
- **M** — collapse or reopen the tactical radar
- **Tab** — switch to an outfielder near the projected ball position
- **1 / 2 / 3** — balanced, high-press, or counter-attack team tactics
- **4 / 5 / 6** — easy, standard, or hard opponent CPU difficulty
- **7 / 8 / 9** — easy, standard, or hard teammate AI difficulty
- **P / Esc** — pause or resume

Steer left or right as you shoot to choose a side of the goal. Keep the stick centred or release the direction keys for assisted placement.

Run with a through ball to cushion it and reduce the chance of a heavy touch. Both teams can contest a targeted pass after 0.06 seconds. The kicker still has to wait at least 0.24 seconds. First-time passes, shots, headers and clearances count as touches for offside and restart decisions.

**Pass preview** — Hold **E** or **Pass** while in possession. The player strip shows the likely receiver’s shirt number and the radar draws a green ring around them. Steer to change the target. The meter fills until the pass becomes a lob. If you see **NO TARGET**, change your aim or wait for a teammate to get open. The game checks the lane again when you kick. Yellow marks the intended receiver once the ball is in flight.

Aim with the movement keys or joystick when passing. Aiming back lets you pick a deeper defender or goalkeeper. On a clean reception by your intended outfield teammate, control and the camera move to that player. Use Pass & Follow to keep controlling the passer during the run. Switching while the ball travels overrides the automatic handoff.

**Standing tackles** — Defenders reach with the near boot for wide challenges and favour their preferred foot for central ones. Face the ball and approach from the exposed side. A carrier holding Shield can block a tackle from directly behind. CPU defenders step around the carrier to find another angle. On mobile, the Tackle button shows recovery time. Collecting a loose ball does not add to tackles won.

**Dribbling** — Sprint straight ahead for a longer touch. Ease off or cut across your running direction to bring the ball closer. Hold V or Shield to lower your stance, brace against pressure and keep the ball on the far foot. Along the touchline the automatic sideways touch shortens, but you can still run the ball out.

**Off-ball movement** — Runners anticipate where they can meet a pass. After a short completed pass, the previous ball carrier briefly offers a diagonal return option. A manually triggered run takes priority.

**One-touch passing** — While your pass is travelling, aim and release Pass or Lob, or tap THRU, within 0.35 seconds of reception. The intended outfielder plays your latest command immediately after a clean touch. If no teammate is available, you keep possession. A block, manual switch or pause cancels the command. Holding Pass across the reception keeps charging the lob.

**Headers** — Aim a cross near an onside teammate in the box. Use more power for a long delivery. Release Shoot in the last 0.35 seconds before the ball reaches them. The receiver uses your aim and power if the ball comes within 0.85 metres and is 1.25 to 2.35 metres high. A high delivery prompts a jump and a low one prompts a stoop. The receiver turns toward the incoming cross and nods along the shot direction. You take control after the header.

**Finesse shots** — Aim for a corner. The shooter starts the ball inside the intended line to allow for curl. Pressure, shooting skill and the foot used still affect accuracy. The shot counter follows the predicted bend to the goal line.

**First-time shots** — Release Shoot within 0.35 seconds before your intended teammate controls a pass. Aim as you release. The receiver uses your direction and charge on a clean reception. You can also tap Chip, Finesse or Low on mobile, or press B for a low shot on desktop. Your latest pass or shot replaces the previous command. Keep holding Shoot through reception to finish charging after the switch. The stamina strip briefly shows shot power or the queued first-time action.

### Android

Start a drag on the joystick and steer in the direction you want to move on screen. You can drag beyond its rim. Use another finger to hold **Sprint**, tap **Switch** or collapse the radar while you run. Tap **MAP** to reopen it. The map stays north-up in both halves. Cyan circles mark your team, coral squares mark opponents and white marks the ball.

- **Pass** plays a ground pass. Hold until the label changes to **LOB** for a lofted pass. At a throw-in, tap **Throw**.
- Tap **THRU** to play into space. Hold **Dink**, aim and release for a shallow pass. Tap **THRU** while holding **Dink** to lead the runner.
- Hold **Shoot** for power or tap it to head a reachable cross. **Low**, **Finesse** and **Chip** provide other finishes. In wide attacking positions, hold **Cross** in place of **Chip**, aim and release.
- Tap **Run** to send a teammate forward or **Follow** to run after your own pass. Hold **Shield** to protect possession.
- Use **Tackle** to challenge for the ball, **Press** to call a teammate and **Jockey** to face the carrier as you move.
- At corners, steer along the goal line or touchline to find space. Hold **Avoid** to slip through opponents or **Shield** to stand your ground, then tap **Deliver** to control the taker.
- A mobile interruption pauses live play and clears charged actions. Tap **Resume** when you return. During corner setup, press the controls again to continue positioning the attacker.
- Tap buttons dim if you slide off them. Release inside the button to confirm the tap. You can keep holding a sprint or charging a shot beyond the button edge.
- Use the pause menu to change tactics, opponent difficulty and teammate difficulty independently.

### Career menus

**Home** and **Career** share four shortcuts in the same order. Choose **Squad**, **Competitions**, **Kit Room** or **Transfers**. The top-left arrow takes you back one screen. For example, opening Standings from Squad takes you back to Squad when you tap the arrow.

A cyan underline marks the selected tab. On small screens **Competitions** and **Match Reports** may appear as **Compete** and **Reports**.

In **Squad & Tactics**, **XI OVR** is the average rating of the players selected to start. The list shows the starters in formation order, then the substitutes. **NEXT** marks your **Start Next** pick. Fitness below 85% shows in amber. Open the list or player profile to read a long name in full on a small screen.

In **Kit Room**, choose Home, Away or Third to set your match shirt. Choose Goalkeeper to change the keeper’s colours separately. Reopening the room shows the active outfield kit.

### Reviewing a match

Open **Pause** during play, or wait for half time or full time. Choose **Goals** to see the latest goal first, with the score after each finish. Use **Older** and **Newer** to page through a long list. **Match Stats** compares possession, shots, shots on target and tackles won. Your team stays on the left after the change of ends.

A shot aimed on target stays with the shooter through a deflection. An off-target effort turned in by a defender counts as an own goal. Clean passes, crosses and first-time finishes can earn assists. A fresh shot after a rebound does not carry the previous assist. Shootout kicks appear separately from match goals.

### Play or simulate a club fixture

With a career loaded, choose **Play Match** or open the next fixture on the career dashboard. In **Match Preview**, choose **Kick Off** to play in 3D or **Simulate** to get an instant result.

- **Confirm** saves one result and opens its match report. **Cancel** returns to the preview without spending fitness or using a **Start Next** selection.
- The simulation uses the starting elevens, fitness, formation, team mentality and venue. Attacking creates more shooting opportunities for both teams. Defensive reduces them. The same fixture and team selection produce the same result on retry.
- On a cup week, the league game comes first. You can simulate the league match and play the cup tie in 3D, or the other way around. A drawn cup game goes to penalties. The confirmation warns you if the season will end while the Nations Cup is still open.
- If a save fails, choose **Retry**. If you changed the team or fixture elsewhere, choose **Reload** to return to the latest saved career.

### Career results

On the dashboard, **Form** shows up to five saved club matches. Read left to right, with the latest result on the right. **W**, **D** and **L** mean win, draw and loss. A shootout counts as a win or loss.

After playing in 3D, choose **Save Result & Return** at full time. Simulated games save automatically when confirmed and carry a **SIM** label. Open **Career → Match Reports** or **Competitions → Match Reports** to review your last 34 saved club fixtures. Choose a match beside the statistics or below them on a narrow screen. Use **Older** and **Newer** or the arrows in the match list to change fixtures. The controls under the goal list move through the goals in the selected fixture.

The score always shows your team first, even away from home. Penalty kicks appear separately below the score. Reports keep the original scorers, shirt numbers and assists through transfers and season changes.

Saves from before version 9 retain their career progress and start with an empty report list. Quick matches without a career and abandoned matches stay out of the list. If saving fails, the full-time screen stays open for a retry. Leaving without saving requires confirmation.

### Transfers and contracts

Open **Transfers** from Home or Career. Tap **Position** to cycle through goalkeepers, defenders, midfielders and forwards. Tap **Any Price** to show only players your club can sign within its transfer budget, weekly wage limit and 26-player squad limit. Tap **Affordable** to see all prices again.

Use **Scout** to choose a country and club. The back arrow returns one level at a time. On very short screens, use **Next Region** to change confederations.

Select a player to review the fee, weekly wages, contract and the budget you would have left. In **My Squad**, select a player and choose **Renew**, **Sell** or **Release** to review the change. Releasing a player earns no fee. Selling or releasing your chosen starter clears the pick when you confirm.

If saving fails, choose **Retry** or **Cancel**. Your current squad stays intact until the game saves the deal. If another change has already been saved, the game cancels the old offer and loads the updated career.

### Promotion and relegation

In **Browse World**, choose a country. **Single League** keeps the original 16-club format. **Start in D1** and **Start in D2** enable two divisions and show the clubs available in your chosen division. Select a club to begin. If you already have a career, the game asks before replacing it. Older saves keep their existing format.

- Open **Career → Standings** to follow both divisions in your country. Green marks the two promotion places in Division 2. Red marks the two relegation places in Division 1.
- Play 30 league games, one at home and one away against every other club in your division. Each division has its own 16-club knockout cup. Cup games leave both tables unchanged.
- After the last league match and any pending cup final, the top two in Division 2 swap places with the bottom two in Division 1. You stay with your club. The new division sets your next opponents, cup draw and transfer market.
- From season two, **Last Season** shows the final tables. If your club moved, the view follows it back to its previous division. **This Season** returns to the live tables.
- Use **Transfers → Scout** to sign from either division. A player at another club in your country costs the domestic premium even if that club plays in the other division. Both divisions supply players for international selection.

### Nations Cup

Open **Competitions → Nations Cup** to manage the country where your club plays. For example, choose a Ugandan club to manage Uganda. Each season brings a new eight-country draw. **View Draw** shows all seven ties, including the results of the other teams.

| Round | Opens in club week |
| --- | ---: |
| Quarter-final | 1 |
| Semi-final | 11 |
| Final | 21 |

The tournament is optional. Win to advance. An unlocked tie stays available until the club season ends, so you can catch up if you start late. After a loss you can follow the remaining rounds in **View Draw**.

1. Open **Call-Ups**. Select a starter, then a replacement in the same position. On narrow screens the replacements appear below the starting eleven. **My Club Only** shows eligible teammates. Players retain their original nationality after transfers, releases and changes of division. Promoted academy players are eligible too.
2. Choose **Save XI** to keep your 4-3-3 lineup for this season. To let the game pick the highest-rated available players by position, choose **Auto XI** and save. **Back** discards unconfirmed changes.
3. Choose **Kick Off** to play in 3D or **Simulate** to confirm an instant result. A draw goes to a simulated penalty shootout. In 3D, choose **Save Cup Result** at full time. Abandoning a game leaves the tie open.

Your international players start each game with full stamina. Club fitness, the club calendar, standings, match reports and any **Start Next** pick stay unchanged. The tournament keeps its own scores and title count. New seasons reset call-ups and the bracket while retaining past titles. Older saves start with an empty campaign in the current season.

### Youth academy

Open **Squad → Academy**. Select a player from the list or use the arrows to compare players on a small screen. Each season brings a goalkeeper, defender, midfielder and forward aged 16–18. Compare their current rating (OVR), potential (POT), attributes and weekly wages. You can leave the screen and come back to the same players until the season ends.

Choose **Promote to First Team** and confirm. The player signs a three-year deal with no transfer fee. A new squad normally has 25 players and room for one more. You can promote more prospects if you free up space under the 26-player limit and have enough wage budget. Graduates can train, transfer and become free agents. Selling or releasing a graduate keeps them out of the intake. Any unpromoted prospects leave at season end.

### Choosing a starter

Promotion opens the player profile. Choose **Start Next** there or on any squad member’s profile to guarantee one player a place in the next starting eleven. If necessary, the player replaces the lowest-rated starter in the same position. **Replace Pick** changes the choice and **Undo Start** restores automatic selection.

The pick survives a reload or an abandoned match. Saving the result clears it, even when a cup tie follows in the same week. Selling or releasing the chosen player also clears the pick.

### Club facilities

Open **Career → Facilities** to see your transfer budget, training ground and youth academy. Each facility starts at level 0. Choose an upgrade to see the balance you would have left. Confirm the purchase or cancel to keep your budget. The **Club Honours** button opens your trophies.

| Level | Training ground cost | Points per normal session | Academy cost | Next intake bonus |
| --- | ---: | ---: | ---: | --- |
| 0 | Included | 25 | Included | None |
| 1 | 1,500,000 | 30 | 2,000,000 | +1 overall, +2 potential |
| 2 | 3,000,000 | 35 | 4,000,000 | +2 overall, +4 potential |
| 3 | 6,000,000 | 40 | 8,000,000 | +3 overall, +6 potential |

Each price pays for one step. The effects shown are totals at that level. Training improves immediately for unused sessions. Academy upgrades apply to new intakes from next season, with potential capped at 99. An academy upgrade leaves existing prospects and graduates unchanged. You can buy several levels in the same season. Upgrades use your transfer budget and leave your wage limit unchanged.

### Training and match fitness

In **Squad & Tactics**, select a player aged 29 or younger. Choose a **Focus** and tap **Load** to change intensity. The profile shows the points earned and the player's fitness after training. Each player can train once per matchweek, even when a league game and a cup tie share a week.

| Load | Points at level 0 | Fitness cost | Starting fitness after training from 100% |
| --- | ---: | ---: | ---: |
| Light | 15 | 3 | 97% |
| Normal | 25 | 8 | 92% |
| Intense | 35 | 15 | 85% |

Every training ground level adds five points to each load. Each 100 points improves the chosen attribute by one. For example, earning 35 points from 90 improves the attribute and leaves 25 points. Every third improvement can raise the overall rating until the player reaches their potential. **Switch & Train** replaces partial progress in the previous focus.

In **Facilities → Squad Training**, tap the intensity at the top to preview a different load. Tap a ready player to rest them and tap again to include them. **Train** applies to the displayed number of players across all pages using their saved focus. Resting skips this session only. Closing the planner clears your choices. A failed save lets you retry.

Check **FIT** in the squad list and the lowest starting fitness in **Match Preview**. Fitness sets both the starting stamina and how far stamina can recover during the match. Each saved start costs five fitness points. A new matchweek restores 12 points and the off-season restores full fitness. Training that would take a player below 70% is blocked.

For example, a fully fit starter who trains intensely begins the league game at 85%. If a cup tie follows in the same week, they start it at 80%. After both starts and the weekly recovery, they have 87% fitness.

### Ageing and retirement

Players age one year per season. Outfield players start losing one point each in pace and agility after 32. Goalkeepers start after 35. Physical and overall ratings drop by one every second season of decline. Loading an older career preserves current ages and ratings. Ageing begins at the next season change.

Age 39 is the final playing season. A contract cannot extend beyond it. At retirement a new 19-year-old takes the same position at the current club with a fresh contract and training record. A retiring free agent's replacement enters the free agent pool.

## Android builds

The Unity Editor provides **Soccer 27 > Build Android Debug APK**. Unity GitHub Actions can also build the debug APK and release AAB. Release signing values belong in GitHub Actions secrets; do not commit signing keys or passwords.

## Assets and public release

The Unity career world uses generated fictional clubs, players, cities, stadiums, and kits. Generated portraits are not licensed athlete likenesses. Any release using real club names, badges, player likenesses, kits, or league branding needs the relevant rights.

## Finding the code

Start in [Assets/Scripts](unity/FC2026Unity/Assets/Scripts) for the active game. Each large Unity component keeps its fields and lifecycle in the file named after the class. Companion files use the same partial class, so changing a screen or a player action does not require another component in the scene.

| To change | Start here |
| --- | --- |
| Menu layout and colours | [HubLayout](unity/FC2026Unity/Assets/Scripts/Core/HubLayout.cs) defines margins, the header and action rows. [HubTheme](unity/FC2026Unity/Assets/Scripts/Core/HubTheme.cs) supplies the common styles, tab markers and text sizing. Check new layouts against [the hub tests](unity/FC2026Unity/Assets/Tests/EditMode/HubLayoutTests.cs). |
| Career navigation and screens | [CareerHubManager](unity/FC2026Unity/Assets/Scripts/Core/CareerHubManager.cs) selects the current page. Each page has its own file, including [the dashboard](unity/FC2026Unity/Assets/Scripts/Core/CareerHubManager.Dashboard.cs) and [scouting](unity/FC2026Unity/Assets/Scripts/Core/CareerHubManager.Scouting.cs). |
| Transfer fees, wages and sorting | [CareerTransferSystem.Market](unity/FC2026Unity/Assets/Scripts/Core/CareerTransferSystem.Market.cs) supplies both the market and the scout screen. |
| Simulated fixtures | [CareerClubSimulation](unity/FC2026Unity/Assets/Scripts/Core/CareerClubSimulation.cs) checks the preview, runs the match and records the result. Keep random draws in order so the same fixture remains reproducible. |
| Live matches | [MatchManager3D](unity/FC2026Unity/Assets/Scripts/Core/MatchManager3D.cs) runs the match. Referee decisions, restarts, teams, stadium construction and the HUD live in companion files. |
| Player and ball movement | [Gameplay](unity/FC2026Unity/Assets/Scripts/Gameplay) contains the player controller, AI, animation, ball flight and possession rules. |
| Android packaging | [AndroidBuilder](unity/FC2026Unity/Assets/Editor/AndroidBuilder.cs) contains the build methods used by GitHub Actions. |

The [browser demo](public/index.html) and its [second deployment entry](flutter_app/public/index.html) use the same page and player artwork. Each Vercel root deploys its own `public` directory. Keep the HTML and `images` directories in sync and run the Python checks.

## License

This repository uses the [MIT License](LICENSE). Third-party libraries, real-world club names, badges, player likenesses, and trademarks remain subject to their respective rights holders.

## Development planning

- [Technical Audit](TECHNICAL_AUDIT.md) — static review, risks and release gates.
- [Development Roadmap](ROADMAP.md) — phased priorities and measurable exit criteria.

## Running checks

From the repository root, run the following commands.

```sh
python3 -B -m unittest discover -s tests -v
node --test tools/test_match_engine.mjs
python3 unity_app/Tools/validate_football_world.py
dotnet test tests/WorldDeterminism.Tests/WorldDeterminism.Tests.csproj --configuration Release
```

The Python suite checks the project links, both web pages, Flutter image paths and catalogue validation. The catalogue command also checks the actual league, club, player and competition records in `unity_app`.

The Node match-engine tests exercise the live browser game's possession, shooting, passing, opponent profiles, recovery, simulated statistics and kickoff rules with lightweight pitch markers. Run the Playwright suite above for the full UI and input checks.

The .NET 8 tests compile the engine-independent code in [Soccer.Rules](tests/Soccer.Rules/Soccer.Rules.csproj). Add a compile entry there when you split a rule across files. The suite covers world generation, scoring, pitch boundaries, transfers, player development and career progression. The simulation tests cover lineups, tactics, fatigue, shootouts, repeatability and stale previews.

For the active build, run the Edit Mode and Play Mode suites in the Unity Test Runner. A fast rebound between two frames still needs an on-pitch check because the match manager samples the ball once per frame. Follow [the smoke test](UNITY_SMOKE_TEST.md) before an Android release.

Use Unity 6000.0.1f1 for the separate `unity_app` Editor tests. The [Flutter instructions](flutter_app/README.md) cover the mobile interface.

## Support the developer

[Donate via Telegram](https://t.me/willinh023) · Message @willinh023 for donation details.
