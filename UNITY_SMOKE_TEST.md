# Soccer 27 Unity smoke-test checklist

Use this checklist on a clean Editor run and again on an Android build. Record the Unity version, device model, build commit and any failure before changing gameplay code.

## Test record

- Date/time:
- Git commit:
- Unity Editor: 6000.3.24f1
- Target: Editor / Android
- Device and Android version (Android only):
- Tester:
- Result: Pass / Fail / Blocked

## Clean project and boot

- [ ] Open `unity/FC2026Unity` in Unity 6000.3.24f1.
- [ ] Wait for Package Manager resolution and script compilation to finish.
- [ ] Confirm there are no compile errors, missing-script components or missing scene references.
- [ ] Open `Assets/Scenes/Bootstrap.unity` and enter Play Mode.
- [ ] Confirm the bootstrap completes and the home/career entry screen is responsive.
- [ ] Exit Play Mode, reopen it, and confirm the second boot behaves the same.

## Home and career navigation

- [ ] Try 568 × 320, 320 × 568 and 1280 × 720 in the Game view, then check a phone with a screen cutout. Check all eight home actions with and without a saved career. Settings and Donate should stay clear of Kit Room and Transfers.
- [ ] Open Squad, Competitions, Kit Room and Transfers from both Home and Career. Check the same order, left and right margins and top-left arrow. Follow a nested route such as Squad → Standings and check that each tap of the arrow goes back one level.
- [ ] Compare the selected tabs in Squad, Transfers, Browse World, Kit Room, Nations Cup and Match Reports. Check the cyan underline stays clear of the text. Confirm that an action uses dark text on bright cyan and a destructive action uses red.
- [ ] Pick an away shirt and a different goalkeeper kit. Reopen Kit Room, check Away is selected and compare both shirts with the match preview and the players on the pitch.
- [ ] In Settings, page through the touch, keyboard and display instructions. Resize the window on the last page and check the text and Back button remain visible.
- [ ] Browse all six confederations and scroll to the last country and club. Check both division tabs and Single League. Tap a club twice in the same spot. Check the replacement still needs confirmation, then cancel it. Check that the arrow takes you from clubs to countries before leaving the browser.
- [ ] Open Career on a short screen. Tap the fixture and each of the eight shortcuts, returning to the dashboard between taps. Check the club name, budget and position are readable.

## Match loop

- [ ] Start a match from a valid fixture.
- [ ] Confirm both teams, the ball, goals, camera and HUD appear.
- [ ] With long team names, check that names or club codes stay clear of the score, clock and Pause. Check both halves and a corner with the radar open.
- [ ] In the Editor, check the keyboard hints change when the other team wins the ball and during corner setup.
- [ ] Move the controlled player in all four directions and diagonally.
- [ ] Sprint, release sprint, and confirm movement returns to normal.
- [ ] Hold Pass or E while aiming left and right. Check the green ring and the shirt number on the player strip agree. Check that the meter fills as the label changes to LOB, and yellow follows the actual receiver after release.
- [ ] Pause while charging a pass or shot. Release while paused. Resume and confirm the player keeps the ball.
- [ ] Pass, through-pass, shoot, chip, finesse and tackle.
- [ ] Aim a finesse shot at each post from just outside the box. Repeat after changing ends. Check the initial angle, curl, keeper reaction and the shots on target count in Pause → Match Stats.
- [ ] Play a pass to an offside runner and shoot first time. Confirm the whistle stops the shot. Take a restart and try to clear it again before another player touches it. Check both decisions give the opposition an indirect free kick.
- [ ] Switch controlled players repeatedly, including while the ball is moving.
- [ ] Confirm possession changes correctly after a pass, interception and tackle.
- [ ] Score from a cross. Confirm the celebration shows the scorer and the player who crossed. Check the same minute, players and score in Pause → Goals after kickoff.
- [ ] Turn an off-target effort into your own net. Check the opponent gains the goal and the defender receives no celebration or assist.
- [ ] Score on the whistle. Confirm the celebration goes straight to the break. Check a direct throw-in entering the goal cannot score on that frame.
- [ ] On a short landscape phone, compare Goals and Match Stats at pause, half time and full time. Check Older and Newer show each goal once, the action buttons stay clear and both team totals survive the change of ends.
- [ ] Cancel a restart and confirm the history stays intact. Confirm a restart clears both the goals and the score.
- [ ] Finish a tied cup match. Verify shootout kicks appear separately and the winning team advances after saving.
- [ ] Test a goal kick, corner and throw-in restart.
- [ ] During corner setup, sprint diagonally into the edge of the positioning area. Keep moving along the line, release the stick and reverse. Check for a smooth stop and no jump in speed. Repeat with Shield held.
- [ ] Pause and resume during live play; confirm no stuck movement/action input.
- [ ] Open a phone overlay while charging a pass, then return. Confirm the live match stays paused until you tap Resume and the pass does not fire.
- [ ] Drag off a tap button and release. Check the highlight disappears and the action is cancelled. Repeat with Sprint and confirm it remains active until release.
- [ ] Interrupt a joystick drag, then start a fresh drag in the opposite direction. Confirm the first new touch works and a second thumb cannot steal a continuing drag.
- [ ] Complete a half or full match and confirm the result screen/exit path works.

## Career and persistence

- [ ] Start a new career and confirm a managed club and league are selected.
- [ ] Advance one fixture and confirm the result updates the table and calendar.
- [ ] Save, return to the hub, and reload the career.
- [ ] Open Career → Match Reports and Competitions → Match Reports. Check a scoreless game, an away win with assists and a cup shootout. Compare both tabs against the original match. Check the team you manage stays on the left.
- [ ] Navigate more than three reports, then page through goals within one match. Verify each set of buttons changes only the intended list and Back returns to the previous screen.
- [ ] Start with a version 8 save. Check the existing standings and training survive and reports begin empty. Play into the next season and confirm the oldest report drops off only after the 35th saved fixture.
- [ ] Simulate a failed save on a test career. Retry at full time and confirm the calendar advances once. Check that cancellation preserves the unsaved report and confirmed discard leaves the career unchanged.
- [ ] On a small landscape screen, inspect a player, scroll through the six attributes and train. With a level 0 training ground and Normal load, confirm progress increases by 25 once per week, even on cup weeks. Check the focus change warning and a failed training save followed by a retry.
- [ ] Load a version 9 save. Check that reports, standings, contracts and training carry over and no starter is selected.
- [ ] Open Squad → Academy on a narrow landscape phone and a tablet. Compare four players. Tap Promote twice in the same place and check the player remains in the academy. Cancel the promotion, reload and check the names, positions, potential and wages stay the same.
- [ ] Confirm a promotion. Check the new shirt number, three-year contract, unchanged transfer budget, increased wages and training profile. Check full-squad and insufficient-wage messages. Force a failed save and retry once.
- [ ] Choose Start Next on a reserve. Check the pitch preview and live match agree after a formation change. Abandon the match and check the pick remains. Try Replace Pick and Undo Start, then save a league result before a cup tie. Confirm the pick clears between games.
- [ ] Sell or release a nominated graduate. Verify the pick clears and the player stays out of the academy. Play into a new season and check that the four new prospects replace the previous intake.
- [ ] Load a version 10 career. Open Career → Facilities, check both facilities start at level 0 and open Club Honours. Check that Back returns to Facilities and that the competition screen still opens trophies.
- [ ] Cancel a training ground upgrade and verify the transfer budget stays unchanged. Buy level 1 and check that exactly 1,500,000 is deducted. Reopen the career and confirm the level and balance. Check that a failed save allows one retry and a repeated confirmation cannot buy a second level.
- [ ] Test all three levels, a balance just below the price and a balance equal to the price. Check that max-level facilities offer no further upgrades.
- [ ] Compare the same club in two test careers. Upgrade the academy in one, check the existing intake stays identical and then advance both to next season. Check +1 overall and +2 potential per level, capped at 99. Confirm an older graduate keeps the same ratings after a transfer.
- [ ] Train one player manually. In Facilities → Squad Training, check that player sits out. Page through all players, confirm the squad session and verify the displayed number trained across all pages. Check 90 points plus 35 leaves 25 and raises the attribute once. Force a failed save, retry and play a same-week cup tie. Nobody should train twice.
- [ ] On a level 0 training ground, cycle Load on a fully fit player. Compare Light, Normal and Intense previews with 15, 25 and 35 points and 97%, 92% and 85% fitness. Check that the top-left arrow leaves the profile without spending the session.
- [ ] In Squad Training, rest a ready player on page one. Change pages and load, check the count, then confirm. Reload and verify that the rested player can still train. Try a load that would drop fitness below 70% and check the lighter option.
- [ ] Start a fully fit player after Intense training in a league game and the same week's cup tie. Verify the squad list, Match Preview and in-match stamina agree at 85%, then 80%. Sprint, recover and change ends. Check the ceiling holds and next week starts at 87%. Check that abandoning a fixture costs nothing.
- [ ] Open a version 11 save several seasons in. Compare ages, ratings and progress before and after loading. Advance a season and verify one year of ageing and full fitness. Check the first pace loss at 33 for an outfielder and 36 for a goalkeeper.
- [ ] Check a 39-year-old's final season notice and contract cap. Advance, then reload. Verify a 19-year-old in the same position with a new name, fresh training record and no inherited starter pick. Repeat for a signed player, academy graduate and free agent.
- [ ] Confirm managed club, season, matchweek, standings, budget and squad state persist.
- [ ] Repeat after a second save to exercise backup creation.
- [ ] If migration fixtures are available, load each supported legacy schema and verify the migrated career.
- [ ] If recovery fixtures are available, verify invalid-primary/valid-backup recovery and future-schema protection.

## Squad and transfers

- [ ] On a 568 × 320 screen, open Squad, change both tactics and reload the career. Check that a failed save restores the previous choices. At desktop size, select every player in each formation and switch between pitch and list.
- [ ] On a 320 × 568 screen, open a profile, scroll through all six attributes and check the training preview, starter selection and focus warning stay visible.
- [ ] In Transfers, select Affordable and cycle all positions. Open Scout, choose another country, then a club. Check the same filters there. Scroll to the last row, open an offer and tap the same spot again. Check that the deal still needs confirmation.
- [ ] Compare the quoted fee, wages and squad size with the saved amounts after signing. Check that a full squad shows no affordable signings.
- [ ] Review a sale, release and renewal for the nominated starter. Cancel each and confirm the pick stays. Force a save failure, retry and reload. Only a completed sale or release should clear the pick.
- [ ] Change the saved career while an offer is open. Confirm the offer and verify the newer career loads without the proposed deal.

## Club match simulation

- [ ] With no career, choose Play Match and verify a 3D quick match starts. Load a career and check that Play Match, the home fixture card and the career fixture card each open Match Preview.
- [ ] On a short landscape phone and a tall screen with safe insets, check the two names, venue, fitness, kit and controls. Choose Simulate and double tap the same spot. Confirm no result has been saved. Check Cancel and the back arrow preserve the selected starter.
- [ ] Pick a reserve using Start Next, then simulate a week 8 league game. Check the saved SIM report, shots, goals and assists. Reload, play the pending cup tie in 3D and confirm both reports appear with the correct week. The nominated start should be consumed only by the league game.
- [ ] Reverse the order of play methods in another cup week. Check a simulated drawn tie shows penalties separately. Confirm the league table counts one match per club and the calendar advances once.
- [ ] Interrupt a test save. Retry and confirm the result appears once. Change the saved lineup after opening a preview and verify the old confirmation is rejected. Choose Reload and check the updated team.
- [ ] In week 30, leave the Nations Cup open. Verify the season warning is shown on the final remaining club fixture. After confirming it, check the last report, new season, final tables and honours.

## Promotion and relegation

- [ ] Load a version 13 career during a cup week. Confirm the same team, opponent, standings and national selection. Check there is only one division.
- [ ] In Browse World, select Uganda, switch between Single League, Start in D1 and Start in D2, and scroll to the last club. Cancel a replacement and check the saved career remains intact. Use a separate test save for the following steps.
- [ ] Begin in Division 2. Open Career → Standings. Check the top two positions are marked green. Switch to Division 1 and check the bottom two are marked red. On a small landscape screen scroll to row 16 in both tables.
- [ ] Complete week 8. Check all 32 clubs played eight league matches. Quit and reload the pending cup fixture. Save the cup result and verify the tables still show eight games.
- [ ] Open Scout and view both divisions at home and abroad. Verify domestic clubs across divisions charge the domestic premium. Check both tiers appear in national Call-Ups.
- [ ] Use a test career about to finish in the top two of Division 2. Save week 30 and any pending cup final. Confirm promotion, the old cup and title honours if earned, the new draw and a Division 1 opponent. Check Last Season shows the final Division 2 position. Play and save the new fixture in 3D, restart and check the report and table.
- [ ] Repeat from the bottom two of Division 1. Check relegation, both previous tables and the new Division 2 schedule. Confirm the club, facilities, current contracts and eligible academy players carry over.

## Nations Cup

- [ ] Load a version 12 career after week 11. Confirm club progress and fitness survive. Open Competitions → Nations Cup. Check the user country matches the club's country and View Draw contains eight different countries.
- [ ] On a narrow phone and tablet, scroll both Call-Ups lists to the bottom. Check they stack in portrait and sit side by side in landscape. Choose a goalkeeper, switch My Club Only on and off, and replace a forward. Check that Back discards the draft. Retry with Save XI, reload and compare the players and shirt numbers. Try Auto XI.
- [ ] Call up a promoted graduate, transfer the player abroad and reload. Confirm the player stays eligible and shows the current club. Check the new owner's roster and the original club's roster.
- [ ] Nominate a tired player for club and country. In a 3D international, check the saved team, 4-3-3 positions and full stamina. Abandon and replay. Check that a draw gives the same penalty tally on the results screen and the draw after a reload.
- [ ] Confirm the return to the tournament, then play the pending club match. Check formation, stamina, starting pick, league table and match reports. Compare with a career that skipped the tournament.
- [ ] Cancel a simulation. Then confirm and verify one result only. Check a loss ends the campaign. In a winning campaign check the semi-final and final unlock at weeks 11 and 21. Force a save failure on a final, retry and confirm a single title.
- [ ] Cross the season boundary and check that the title count remains, the draw changes and the XI returns to automatic selection.

## Android device checks

- [ ] Install and cold-launch the APK.
- [ ] Confirm landscape orientation and UI safe areas.
- [ ] Verify every touch control responds and touch targets do not overlap.
- [ ] Push up in each half and check movement is towards the top of the screen. Drag beyond the rim, then release. Check movement stops only on release.
- [ ] Steer and sprint while switching players. Check the new player keeps moving and the camera follows immediately.
- [ ] Keep steering while collapsing and reopening the radar in open play and corner setup. Check for a single toggle per tap.
- [ ] Hold Dink, tap THRU with another finger and release Dink. Check for a single through pass.
- [ ] Drag a tackle touch onto Shoot and release it. Confirm neither action fires.
- [ ] Play continuously for at least 10 minutes.
- [ ] Record average and worst observed frame rate/frame time, memory use and device temperature.
- [ ] Background and resume the app; verify the match and controls remain usable.
- [ ] Force-stop and relaunch; verify career save persistence.

## Defect report

For every failure, record:
1. Exact steps to reproduce.
2. Expected result and actual result.
3. Frequency (always / intermittent / once).
4. Screenshot or short recording, if available.
5. Unity Editor log or Android logcat excerpt.
6. Whether it reproduces on the previous known-good commit.

Do not mark a checklist item as passed based only on static code inspection. Keep failed or blocked items open and fix the highest-severity reproducible defect first.
