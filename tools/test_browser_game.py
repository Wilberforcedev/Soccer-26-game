"""Play through the local browser demo in a clean save for every test."""

import os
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


class MatchControlsTests(BrowserGame):
    def setUp(self):
        super().setUp()
        self.page.locator(".hero-actions .primary").tap()
        self.page.locator("#kickoff").tap()
        expect(self.page.locator("#matchClock")).to_have_text("00:00")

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
        page.evaluate("Object.assign(game.match, {minute: 44, second: 45})")
        page.clock.run_for(1000)
        self.assert_frozen("#halftime")
        page.locator("#halftimeFormation").tap()
        page.locator("#returnToMatch").tap()
        self.assert_frozen("#halftime")
        page.locator("#secondHalf").tap()
        page.clock.run_for(1000)
        expect(page.locator("#matchClock")).to_have_text("45:15")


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
        result = self.saved()
        self.assertEqual(len(result["reports"]), 1)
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
            Object.assign(game.match, {minute: 89, secondHalf: true, nextOpponentAttack: 99});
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
