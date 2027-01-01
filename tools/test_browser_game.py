"""Play through the local browser demo in a clean save for every test."""

import os
from itertools import combinations
from math import hypot
from pathlib import Path
import unittest

from playwright.sync_api import expect, sync_playwright


DEMO = (Path(__file__).resolve().parents[1] / "public/index.html").as_uri()


class BrowserGame(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        playwright = sync_playwright().start()
        cls.addClassCleanup(playwright.stop)
        cls.browser = playwright.chromium.launch(executable_path=os.environ.get("CHROMIUM"))
        cls.addClassCleanup(cls.browser.close)

    def setUp(self):
        self.page = self.browser.new_page(
            viewport={"width": 390, "height": 844}, has_touch=True, reduced_motion="reduce"
        )
        self.addCleanup(self.page.close)
        # Advance the production timers explicitly, even on a slow test runner.
        self.page.clock.install(time="2026-01-01T12:00:00Z")
        self.page.clock.pause_at("2026-01-01T12:01:00Z")
        self.page.set_default_timeout(4000)
        self.errors = []
        self.page.on("pageerror", lambda error: self.errors.append(str(error)))
        self.page.goto(DEMO)

    def tearDown(self):
        self.assertEqual(self.errors, [])

    def saved(self):
        return self.page.evaluate("JSON.parse(localStorage.getItem(saveKey))")


class SquadTests(BrowserGame):
    def open_squad(self):
        self.page.locator('.mobile-nav [data-page="squad"]').tap()

    def auto_select(self):
        self.page.locator("#autoSelect").tap()
        self.page.locator("#applySquad").tap()
        return self.saved()

    def test_lineup_follows_each_shape_without_losing_players(self):
        self.open_squad()
        roster = self.page.evaluate("[...game.players, ...game.bench]")
        # The starting squad has wingers but no specialist wide midfielders.
        shapes = {
            "4-3-3": "GK LB CB CB RB CM CM CAM LW ST RW",
            "4-4-2": "GK LB CB CB RB LW CM CM RW ST ST",
            "3-5-2": "GK CB CB CB LW CM CAM CM RW ST ST",
        }
        for formation, roles in shapes.items():
            with self.subTest(formation=formation):
                squad = self.auto_select()
                self.assertEqual(squad["formation"], formation)
                self.assertEqual([p["role"] for p in squad["players"]], roles.split())
                self.assertCountEqual(squad["players"] + squad["bench"], roster)
                self.assertEqual(self.auto_select()["players"], squad["players"])
                self.page.locator('[data-action="formation"]').tap()
                self.assertCountEqual(self.saved()["players"], squad["players"])

    def test_cover_is_chosen_after_natural_starters(self):
        names = self.page.evaluate("""() => {
            const roster = [...game.players, ...game.bench].filter(p => p.role !== 'LB');
            roster.find(p => p.name === 'Courtois').fitness = 20;
            return selectLineup(roster, '4-3-3').map(p => p.name);
        }""")
        # The fit keeper starts and the third centre-back covers the vacant left side.
        self.assertEqual(names[:5], ["Lunin", "Militão", "Rüdiger", "Alaba", "Carvajal"])

    def test_auto_select_needs_one_keeper_and_ten_outfield_players(self):
        results = self.page.evaluate("""() => {
            const roster = [...game.players, ...game.bench];
            const keepers = roster.filter(p => p.role === 'GK');
            const field = roster.filter(p => p.role !== 'GK');
            return [selectLineup(field, game.formation),
                    selectLineup([...keepers, ...field.slice(0, 9)], game.formation)];
        }""")
        self.assertEqual(results, [None, None])

    def test_goalkeeper_swap_requires_confirmation(self):
        self.open_squad()
        page = self.page
        page.locator("#pitch .player-token").filter(has_text="Courtois").tap()
        before = page.evaluate("game")
        page.locator("#swapBtn").tap()
        expect(page.locator("#applySquad")).to_be_disabled()
        expect(page.locator("#squadOptions button b")).to_have_text(["Lunin"])
        page.locator("#squadOptions button").tap()
        page.locator("#cancelSquad").tap()
        self.assertEqual(page.evaluate("game"), before)
        page.locator("#swapBtn").tap()
        expect(page.locator("#applySquad")).to_be_disabled()
        page.locator("#squadOptions button").tap()
        page.locator("#applySquad").tap()
        self.assertEqual(self.saved()["players"][0]["name"], "Lunin")

    def test_selected_captain_survives_auto_select(self):
        self.open_squad()
        page = self.page
        page.locator('[data-action="roles"]').tap()
        page.locator("#squadOptions button").filter(has_text="Valverde").tap()
        page.locator("#applySquad").tap()
        self.assertEqual(self.saved()["captain"], "Valverde")
        before = self.saved()
        page.locator("#autoSelect").tap()
        page.keyboard.press("Escape")
        self.assertEqual(self.saved(), before)
        self.assertEqual(page.evaluate("game.players"), before["players"])
        self.assertEqual(self.auto_select()["captain"], "Valverde")
        expect(page.locator("#pitch .captain")).to_contain_text("Valverde")

    def test_training_a_substitute_keeps_the_starting_eleven(self):
        self.open_squad()
        page = self.page
        before = page.evaluate("game")
        endrick = next(p for p in before["bench"] if p["name"] == "Endrick")
        profile = page.locator("#bench .bench-profile").filter(has_text="Endrick")
        profile.tap()
        expect(page.locator("#playerSlot")).to_have_text("SUBSTITUTE")
        page.locator("#trainBtn").tap()
        after = self.saved()
        self.assertEqual(after["coins"], before["coins"] - 10000)
        self.assertEqual(after["players"], before["players"])
        trained = next(p for p in after["bench"] if p["name"] == "Endrick")
        self.assertEqual(trained["rating"], endrick["rating"] + 1)
        self.assertEqual(trained["shoot"], endrick["shoot"] + 1)
        page.reload()
        self.open_squad()
        profile.tap()
        expect(page.locator("#playerRating")).to_have_text(str(trained["rating"]))

    def test_paused_substitution_transfers_control_and_keeps_outgoing_fitness(self):
        page = self.page
        page.locator(".hero-actions .primary").tap()
        page.locator("#kickoff").tap()
        page.locator("#sprint").tap()
        expect(page.locator("#matchStamina")).to_have_text("96")
        page.locator("#pauseBtn").tap()
        page.locator('#pause [data-page="squad"]').tap()
        before = self.saved()
        page.get_by_role("button", name="Bring on Endrick").tap()
        options = page.locator("#squadOptions button")
        expect(options.filter(has_text="Courtois")).to_have_count(0)
        options.filter(has_text="Mbappé").tap()
        self.assertEqual(self.saved(), before)
        page.locator("#applySquad").tap()
        self.assertTrue(self.saved()["match"]["paused"])
        page.locator("#returnToMatch").tap()
        expect(page.locator("#matchStamina")).to_have_text("100")
        expect(page.locator("#controlledName")).to_have_text("#10 · Endrick")
        after = self.saved()
        match = after["match"]
        self.assertFalse(match["paused"])
        self.assertEqual(match["playerName"], "Endrick")
        self.assertEqual(after["players"][match["controlledIndex"]]["name"], "Endrick")
        self.assertEqual(after["captain"], "Endrick")
        self.assertCountEqual(after["players"] + after["bench"], before["players"] + before["bench"])
        outgoing = next(p for p in after["bench"] if p["name"] == "Mbappé")
        self.assertEqual(outgoing["fitness"], 96)

    def test_reviewing_a_cup_lineup_returns_to_the_same_fixture(self):
        page = self.page
        page.locator('.mobile-nav [data-page="tournaments"]').tap()
        cup = page.locator('.tournament-row').filter(has_text="UEFA Champions League").locator("button")
        cup.tap()
        cup.tap()
        page.locator("#previewSquad").tap()
        page.locator('[data-action="formation"]').tap()
        page.locator("#pitch .player-token").first.tap()
        page.locator('#player [data-page="squad"]').tap()
        page.locator("#returnToPreview").tap()
        expect(page.locator("#prematchOpponent")).to_have_text("PARIS SAINT-GERMAIN")
        expect(page.locator("#homeTactics")).to_contain_text("4-4-2")
        page.locator("#kickoff").tap()
        self.assertEqual(self.saved()["match"]["roundLabel"], "Round of 16")

    def test_only_unused_substitutes_recover_after_a_league_game(self):
        page = self.page
        page.evaluate("game.bench.forEach(player => player.fitness = 80)")
        page.locator(".hero-actions .primary").tap()
        page.locator("#kickoff").tap()
        # Finish the first half with a tired captain and bring on a forward.
        page.evaluate("Object.assign(game.match, {minute: 44, second: 45, stamina: 75})")
        page.clock.run_for(1000)
        page.locator("#halftimeFormation").tap()
        page.locator("#pitch .captain").tap()
        page.locator("#swapBtn").tap()
        page.locator("#squadOptions button").filter(has_text="Endrick").tap()
        page.locator("#applySquad").tap()
        page.locator("#returnToMatch").tap()
        page.locator("#secondHalf").tap()
        page.evaluate("Object.assign(game.match, {minute: 89, second: 45})")
        page.clock.run_for(1000)
        bench = {p["name"]: p["fitness"] for p in self.saved()["bench"]}
        self.assertEqual(bench["Mbappé"], 75)
        self.assertEqual(bench["Lunin"], 92)
        page.reload()
        page.locator('.mobile-nav [data-page="career"]').tap()
        page.locator("#recentForm").tap()
        page.locator(".result-row").first.tap()
        expect(page.locator("#reportChanges time")).to_have_text("45′")
        expect(page.locator("#reportChanges div span").first).to_have_text("Endrick")
        expect(page.locator("#reportChanges small span")).to_have_text("Mbappé")


class MatchControlsTests(BrowserGame):
    def setUp(self):
        super().setUp()
        self.page.locator(".hero-actions .primary").tap()
        self.page.locator("#kickoff").tap()
        expect(self.page.locator("#matchClock")).to_have_text("00:00")

    def test_kickoff_keeps_every_shirt_visible(self):
        page = self.page
        # Measure the final positions, skipping the transition after a goal.
        page.add_style_tag(content=".match-player { transition: none !important }")
        for width, height in ((390, 844), (667, 375)):
            page.set_viewport_size({"width": width, "height": height})
            for formation in page.evaluate("Object.keys(positions)"):
                for side in ("home", "away"):
                    with self.subTest(width=width, formation=formation, kickoff=side):
                        shirts = page.evaluate("""([formation, side]) => {
                            game.formation = formation;
                            restartKickoff(side);
                            return [...document.querySelectorAll('.match-player')].map(player => {
                                const {x, y, width} = player.getBoundingClientRect();
                                return [x, y, width, player.getAttribute('aria-label')];
                            });
                        }""", [formation, side])
                        self.assertEqual(len(shirts), 22)
                        for (x, y, diameter, name), (other_x, other_y, _, other) in combinations(shirts, 2):
                            self.assertGreaterEqual(hypot(x - other_x, y - other_y), diameter, f"{name} overlaps {other}")

    def assert_frozen(self, dialog):
        page = self.page
        expect(page.locator(dialog)).to_be_visible()
        snapshot = "[game.match, positionOf(getControlledPlayer()), positionOf(byId('matchBall'))]"
        before = page.evaluate(snapshot)
        for key in ("ArrowRight", "Shift", "Space", "j", "k"):
            page.keyboard.press(key)
        page.clock.run_for(2000)
        self.assertEqual(page.evaluate(snapshot), before)
        self.assertTrue(page.evaluate("JSON.parse(localStorage.getItem(saveKey)).match.paused"))

    def test_settings_and_pause_wait_for_explicit_resume(self):
        page = self.page
        page.locator("#settingsButton").tap()
        self.assert_frozen("#settingsModal")
        page.locator("#closeSettings").tap()
        self.assert_frozen("#pause")
        page.locator("#resume").tap()
        page.clock.run_for(1000)
        expect(page.locator("#matchClock")).to_have_text("00:15")

    def hold_touch(self, selector):
        # A tap ends immediately. Hold just right of centre through Pause and Resume.
        touch = self.page.context.new_cdp_session(self.page)
        box = self.page.locator(selector).bounding_box()
        point = {"x": box["x"] + box["width"] * 0.75, "y": box["y"] + box["height"] / 2}
        touch.send("Input.dispatchTouchEvent", {"type": "touchStart", "touchPoints": [point]})
        return touch

    def test_held_stick_and_key_do_not_restart_after_resume(self):
        page = self.page
        x = "positionOf(getControlledPlayer()).x"
        page.keyboard.down("ArrowRight")
        before = page.evaluate(x)
        touch = self.hold_touch("#moveJoystick")
        page.clock.run_for(150)
        moved = page.evaluate(x)
        self.assertGreater(moved, before)
        page.keyboard.press("Escape")
        page.locator("#resume").click()
        page.keyboard.down("ArrowRight")  # Auto-repeat from the original press.
        page.clock.run_for(150)
        self.assertEqual(page.evaluate(x), moved)
        page.keyboard.up("ArrowRight")
        touch.send("Input.dispatchTouchEvent", {"type": "touchEnd", "touchPoints": []})

    def test_shoot_release_after_pause_needs_a_fresh_press(self):
        page = self.page
        touch = self.hold_touch("#shoot")
        page.keyboard.press("Escape")
        page.locator("#resume").click()
        touch.send("Input.dispatchTouchEvent", {"type": "touchEnd", "touchPoints": []})
        self.assertEqual(page.evaluate("game.match.shots"), 0)
        page.locator("#shoot").tap()
        self.assertEqual(page.evaluate("game.match.shots"), 1)

    def test_half_time_survives_a_trip_to_the_squad(self):
        page = self.page
        # Concede on the last tick of the half to exercise the unnamed scorer
        # in both the saved event and the in-memory timeline.
        page.evaluate("""() => {
            Object.assign(game.match, {minute: 44, second: 45});
            const carrier = opponentsOnPitch()[9];
            setPosition(carrier, 50, 79);
            givePossession('away', carrier);
            game.match.possessionTicks = 2;
            Math.random = () => 0;
        }""")
        page.clock.run_for(1000)
        self.assert_frozen("#halftime")
        self.assertEqual(self.saved()["match"]["events"], page.evaluate("game.match.events"))
        self.assertEqual(self.saved()["match"]["away"], 1)
        page.locator("#halftimeFormation").tap()
        page.locator("#returnToMatch").tap()
        self.assert_frozen("#halftime")
        page.locator("#secondHalf").tap()
        resumed = self.saved()["match"]
        self.assertEqual(resumed["possessionTeam"], "away")
        self.assertEqual(resumed["awayCarrier"], 9)
        self.assertEqual(resumed["pitch"]["away"][9], {"x": 50, "y": 50})
        self.assertEqual(resumed["away"], 1)
        page.clock.run_for(1000)
        expect(page.locator("#matchClock")).to_have_text("45:15")

    def test_pause_and_reload_preserve_pitch_positions_across_rotation(self):
        page = self.page
        page.keyboard.press("ArrowLeft")
        page.keyboard.press("ArrowDown")
        page.clock.run_for(2000)  # Give the nearest opponent time to press.
        page.locator("#pauseBtn").tap()
        pitch = self.saved()["match"]["pitch"]
        self.assertEqual(pitch["home"][9], {"x": 47, "y": 53})
        self.assertEqual(pitch["ball"], {"x": 49, "y": 50})
        page.reload()
        page.set_viewport_size({"width": 667, "height": 375})
        page.locator(".hero-actions .primary").tap()
        self.assertEqual(self.saved()["match"]["pitch"], pitch)


    def test_teammate_tap_passes_to_that_player(self):
        page = self.page
        page.evaluate("""() => {
            // Create an unambiguous tap target away from the other markers.
            setPosition(homePlayersOnPitch()[1], 12, 66);
            Math.random = () => .99;
        }""")
        page.locator('.match-player.blue[data-player-index="1"]').tap()
        match = self.saved()["match"]
        self.assertEqual(match["controlledIndex"], 1)
        self.assertEqual(match["passes"], 1)
        expect(page.locator("#controlledName")).to_have_text("#2 · Mendy")

    def test_held_pass_does_not_switch_defender_after_turnover(self):
        page = self.page
        touch = self.hold_touch("#pass")
        before = self.saved()["match"]["controlledIndex"]
        page.evaluate("""() => {
            givePossession('away', opponentsOnPitch()[9]);
            saveGame();
            updateMatch();
        }""")
        expect(page.locator("#pass")).to_have_text("SWITCH")
        touch.send("Input.dispatchTouchEvent", {"type": "touchEnd", "touchPoints": []})
        self.assertEqual(self.saved()["match"]["controlledIndex"], before)
        page.locator("#pass").tap()
        self.assertNotEqual(self.saved()["match"]["controlledIndex"], before)

    def test_shot_hands_over_possession_and_switches_the_controls(self):
        page = self.page
        page.evaluate("Math.random = () => .99")
        page.locator("#shoot").tap()
        expect(page.locator("#shoot")).to_be_disabled()
        expect(page.locator("#pass")).to_have_text("SWITCH")
        expect(page.locator("#tackle")).to_be_enabled()
        self.assertEqual(self.saved()["match"]["awayCarrier"], 0)
        page.keyboard.press("j")
        self.assertEqual(self.saved()["match"]["shots"], 1)
        before = self.saved()["match"]["controlledIndex"]
        page.locator("#pass").tap()
        self.assertNotEqual(self.saved()["match"]["controlledIndex"], before)
        self.assertEqual(self.saved()["match"]["possessionTeam"], "away")

    def test_away_carrier_moves_and_survives_reload(self):
        page = self.page
        page.evaluate("""() => {
            givePossession('away', opponentsOnPitch()[9]);
            saveGame();
            updateMatch();
        }""")
        before = self.saved()["match"]["pitch"]["ball"]
        page.clock.run_for(1000)
        match = self.saved()["match"]
        self.assertGreater(match["pitch"]["ball"]["y"], before["y"])
        self.assertEqual(match["opponentShots"], 0)
        self.assertEqual(match["awayCarrier"], 9)
        page.locator("#pauseBtn").tap()
        page.reload()
        page.locator(".hero-actions .primary").tap()
        expect(page.locator("#pass")).to_have_text("SWITCH")
        self.assertEqual(self.saved()["match"]["pitch"], match["pitch"])
        expect(page.locator(".opponent.carrier")).to_have_count(1)

    def test_keeper_stays_in_goal_and_no_shot_without_possession(self):
        page = self.page
        page.evaluate("""() => {
            Math.random = () => .99;
            game.match.minute = 30;
        }""")
        page.clock.run_for(10000)
        match = self.saved()["match"]
        self.assertEqual(match["opponentShots"], 0)
        self.assertEqual(match["possessionTeam"], "home")
        self.assertEqual(match["possessions"], 100)
        self.assertEqual(match["pitch"]["away"][0]["y"], 12)

    def test_tackle_returns_home_possession_to_the_selected_defender(self):
        page = self.page
        page.evaluate("""() => {
            const carrier = opponentsOnPitch()[9];
            const defender = homePlayersOnPitch()[2];
            setPosition(carrier, 50, 65);
            setPosition(defender, 50, 65);
            givePossession('away', carrier);
            switchDefender(defender);
            Math.random = () => 0;
        }""")
        page.locator("#tackle").tap()
        match = self.saved()["match"]
        self.assertEqual(match["possessionTeam"], "home")
        self.assertIsNone(match["awayCarrier"])
        self.assertEqual(match["controlledIndex"], 2)
        self.assertEqual(match["tackles"], 1)
        expect(page.locator("#pass")).to_have_text("PASS")
        expect(page.locator("#shoot")).to_be_enabled()


class MatchResultsTests(BrowserGame):
    def open_cup(self, name):
        self.page.locator('.mobile-nav [data-page="tournaments"]').tap()
        button = self.page.locator(".tournament-row").filter(has_text=name).locator("button")
        button.tap()  # Enter the competition.
        button.tap()  # Open its first fixture.
        return button

    def test_cancel_and_confirm_with_an_older_save(self):
        page = self.page
        page.evaluate("""() => {
            const old = freshState();
            old.coins = 17200;
            old.players[0].fitness = 34;
            delete old.reports;
            delete old.match.events;
            localStorage.setItem(saveKey, JSON.stringify(old));
        }""")
        page.reload()
        page.locator('.mobile-nav [data-page="career"]').tap()
        expect(page.locator("#recentForm")).to_contain_text("No results yet")
        page.locator("[data-fixture-index]").first.tap()
        before = self.saved()
        self.assertEqual(before["coins"], 17200)
        page.locator("#simulate").tap()
        page.locator("#cancelSimulate").tap()
        self.assertEqual(self.saved(), before)

        page.locator("#simulate").tap()
        page.locator("#confirmSimulate").tap()
        expect(page.locator("#reportMode")).to_have_text("SIMULATED")
        expect(page.locator("#reportStats")).to_contain_text("PASS ACCURACY")
        expect(page.locator("#reportTotals")).to_be_hidden()
        result = self.saved()
        self.assertEqual(len(result["reports"]), 1)
        report = result["reports"][0]
        self.assertTrue(report["twoTeamStats"])
        self.assertGreater(report["opponentPasses"], 0)
        self.assertLessEqual(report["opponentPassesLost"], report["opponentPasses"])
        self.assertEqual(result["season"]["played"], before["season"]["played"] + 1)
        self.assertEqual([p["fitness"] for p in result["players"]], [34] + [92] * 10)
        self.assertEqual(result["bench"], before["bench"])
        page.evaluate("finishMatch()")  # A delayed second final whistle.
        self.assertEqual(self.saved(), result)

        # Browsing an older report must not replace or finish a new live game.
        page.reload()
        page.locator(".hero-actions .primary").tap()
        page.locator("#kickoff").tap()
        page.locator('.mobile-nav [data-page="career"]').tap()
        live = self.saved()
        page.locator("#recentForm").tap()
        page.locator(".result-row").tap()
        expect(page.locator("#reportOpponent")).to_have_text("BARCELONA")
        expect(page.locator("#reportContinue")).to_be_hidden()
        page.locator("#allResults").tap()
        self.assertEqual(self.saved(), live)
        self.assertTrue(live["match"]["inProgress"])
        self.assertEqual(live["match"]["opponent"], "Sevilla")

    def test_live_goal_and_abandoned_match(self):
        page = self.page
        page.locator(".hero-actions .primary").tap()
        page.locator("#kickoff").tap()
        page.locator("#pauseBtn").tap()
        page.locator("#quit").tap()
        self.assertEqual(self.saved()["reports"], [])

        page.locator(".hero-actions .primary").tap()
        page.locator("#kickoff").tap()
        # Force one successful shot just before full time, then let the clock finish.
        page.evaluate("""() => {
            Object.assign(game.match, {minute: 89, secondHalf: true});
            setPosition(getControlledPlayer(), 50, 20);
            placeBall(getControlledPlayer());
            Math.random = () => 0;
        }""")
        page.locator("#shoot").tap()
        page.clock.run_for(4000)
        expect(page.locator("#reportScore")).to_have_text("1 – 0")
        expect(page.locator("#reportEvents")).to_contain_text("90′")
        event = self.saved()["reports"][0]["events"][0]
        self.assertEqual(event["scorer"], "Mbappé")
        self.assertEqual(event["side"], "home")

    def test_opponent_rotation_does_not_rewind_the_calendar(self):
        page = self.page
        page.locator('.mobile-nav [data-page="career"]').tap()
        page.locator('[data-career="fixtures"]').tap()
        page.locator("[data-fixture-index]").last.tap()
        expect(page.locator("#prematchDetails")).to_contain_text("JUN 07")
        expect(page.locator("#opponentStyle")).to_have_text("AWAY · COUNTER ATTACK")
        page.locator("#simulate").tap()
        page.locator("#confirmSimulate").tap()
        page.reload()
        expect(page.locator("#homeOpponentName")).to_have_text("BARCELONA")
        expect(page.locator("#homeFixtureMeta")).to_contain_text("JUN 14")

    def test_cup_draw_has_a_winner_without_advancing_the_league(self):
        page = self.page
        cup = self.open_cup("UEFA Champions League")
        before = self.saved()["season"]
        page.locator("#simulate").tap()
        # No shot reaches the goal in normal time. Penalties decide the tie.
        page.evaluate("Math.random = () => 0.96")
        page.locator("#confirmSimulate").tap()
        report = self.saved()["reports"][0]
        self.assertEqual(report["home"], report["away"])
        self.assertNotEqual(report["homePens"], report["awayPens"])
        self.assertEqual(self.saved()["season"], before)
        expect(page.locator("#reportPenalties")).to_contain_text("PENS")
        page.locator("#reportContinue").tap()
        won = report["homePens"] > report["awayPens"]
        expect(cup).to_have_text("PLAY QUARTER-FINAL" if won else "RE-ENTER")
        page.locator('.mobile-nav [data-page="career"]').tap()
        expect(page.locator("#recentForm .result-mark")).to_have_text("W" if won else "L")

    def test_shootout_setup_survives_reload_and_clears_for_league_play(self):
        page = self.page
        self.open_cup("Penalty Shootout")
        page.locator("#kickoff").tap()
        for width, height in ((390, 844), (667, 375)):
            page.set_viewport_size({"width": width, "height": height})
            expect(page.locator("#shoot")).to_be_in_viewport(ratio=1)
            expect(page.locator(".match-player:visible")).to_have_count(2)
            keeper = page.locator(".opponent:visible").bounding_box()
            goal = page.locator(".goal-area:visible").bounding_box()
            ball = page.locator("#matchBall").bounding_box()
            taker = page.locator("#controlledPlayer").bounding_box()
            banner = page.locator("#penaltyBanner").bounding_box()
            self.assertAlmostEqual(keeper["y"] + keeper["height"] / 2, goal["y"], delta=1)
            self.assertLess(keeper["y"] + keeper["height"], ball["y"])
            self.assertLess(ball["y"] + ball["height"], taker["y"])
            self.assertLess(taker["y"] + taker["height"], banner["y"])
            page.locator("#shoot").tap()
            page.reload()
            page.locator(".hero-actions .primary").tap()

        expect(page.locator("#matchClock")).to_have_text("KICK 3")
        page.set_viewport_size({"width": 390, "height": 844})
        page.locator("#pauseBtn").tap()
        page.locator("#quit").tap()
        page.locator('.mobile-nav [data-page="career"]').tap()
        page.locator("[data-fixture-index]").first.tap()
        page.locator("#kickoff").tap()
        expect(page.locator(".match-player:visible")).to_have_count(22)
        expect(page.locator(".goal-area:visible")).to_have_count(2)
        expect(page.locator("#penaltyBanner")).to_be_hidden()
        expect(page.locator("#shoot")).to_have_text("SHOOT")

    def test_standalone_shootout_shows_each_pair_of_kicks(self):
        page = self.page
        self.open_cup("Penalty Shootout")
        expect(page.locator("#simulate")).to_be_hidden()
        page.locator("#kickoff").tap()
        # Three goals against three saves end the shootout after the third pair.
        page.evaluate("() => { let kick = 0; Math.random = () => kick++ % 2 ? 0.99 : 0; }")
        for _ in range(3):
            page.locator("#shoot").tap()
        expect(page.locator("#reportScore")).to_have_text("3 – 0")
        expect(page.locator("#reportTotals")).to_be_hidden()
        expect(page.locator(".goal-line")).to_have_count(3)
        self.assertEqual(self.saved()["reports"][0]["penaltyWinner"], "home")

    def test_archive_limit_and_score_progression(self):
        # Use the engine directly to cover more than a full history in one test.
        page = self.page
        page.evaluate("""() => {
            for (let i = 0; i < 36; i++) {
                game.match = createMatch();
                simulateFixture(game.match);
                finishMatch();
            }
        }""")
        page.reload()
        page.locator('.mobile-nav [data-page="career"]').tap()
        reports = self.saved()["reports"]
        self.assertEqual(len(reports), 34)
        self.assertEqual(reports[-1]["stage"], "Matchday 35")
        form = []
        for report in reports:
            home = away = minute = 0
            for event in report["events"]:
                self.assertTrue(minute < event["minute"] <= 90)
                minute = event["minute"]
                home += event["side"] == "home"
                away += event["side"] == "away"
                self.assertEqual((event["home"], event["away"]), (home, away))
            self.assertEqual((home, away), (report["home"], report["away"]))
            self.assertTrue(home <= report["onTarget"] <= report["shots"])
            self.assertTrue(away <= report["opponentOnTarget"] <= report["opponentShots"])
            form.append("W" if home > away else "L" if home < away else "D")
        expect(page.locator("#recentForm .result-mark")).to_have_text(form[:5][::-1])
        page.locator("#recentForm").tap()
        expect(page.locator(".result-row .result-mark")).to_have_text(form)


if __name__ == "__main__":
    unittest.main()
