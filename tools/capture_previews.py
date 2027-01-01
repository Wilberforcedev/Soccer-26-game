"""Refresh the README screenshots by playing through the local browser demo."""

import argparse
from pathlib import Path
from tempfile import TemporaryDirectory

from playwright.sync_api import expect, sync_playwright


ROOT = Path(__file__).resolve().parents[1]
DEMO = (ROOT / "public/index.html").as_uri()
PREVIEWS = ROOT / "ui-previews"


def capture(page, folder, screen, filename):
    # A route change can finish before its entry animation. Check the destination
    # first so a broken link cannot silently replace Squad with another Home image.
    expect(page.locator(".screen.active")).to_have_id(screen)
    if page.evaluate("document.documentElement.scrollWidth > innerWidth"):
        raise RuntimeError(f"{screen} extends beyond the viewport")
    page.screenshot(path=folder / filename, animations="disabled")


def capture_phone(page, folder):
    # Keep the same instant on screen through orientation changes. Advance the
    # game's own timers between captures so the controls reflect live play.
    page.clock.install(time="2026-01-01T12:00:00Z")
    page.clock.pause_at("2026-01-01T12:01:00Z")
    page.goto(DEMO)
    page.locator(".player-art").evaluate("image => image.decode()")

    def phone(screen, name=None):
        capture(page, folder, screen, f"ui-{name or screen}-mobile.png")

    def navigate(screen):
        page.locator(f'.mobile-nav [data-page="{screen}"]').click()

    phone("home")
    for screen in ("tournaments", "store", "squad"):
        navigate(screen)
        phone(screen, "tournament" if screen == "tournaments" else screen)

    page.locator("#autoSelect").click()
    expect(page.locator("#squadOptions .squad-option")).to_have_count(11)
    phone("squad", "auto-select")
    page.locator("#cancelSquad").click()

    page.locator("#pitch .captain").click()
    phone("player")
    page.locator("#swapBtn").click()
    page.locator("#squadOptions button").filter(has_text="Endrick").click()
    expect(page.locator("#applySquad")).to_be_enabled()
    phone("player", "substitution")
    page.locator("#cancelSquad").click()
    navigate("home")
    page.locator('.mode-card[data-page="kit"]').click()
    phone("kit")

    navigate("home")
    page.locator(".hero-actions .primary").click()
    page.wait_for_load_state("networkidle")
    expect(page.locator("#opponentStyle")).to_have_text("AWAY · POSSESSION")
    phone("prematch", "kickoff")
    page.locator("#kickoff").click()
    check_match_controls(page)
    expect(page.locator("#pass")).to_have_text("PASS")
    phone("match")

    # Let the keeper distribute a missed shot. This gives the gallery a
    # defensive phase with a real ball carrier and the Switch action.
    page.evaluate("Math.random = () => .99")
    page.locator("#shoot").click()
    # Move across to cover the left side while the keeper plays out.
    page.clock.run_for(200)
    page.keyboard.down("ArrowLeft")
    page.clock.run_for(1800)
    page.keyboard.up("ArrowLeft")
    page.clock.run_for(600)
    expect(page.locator("#pass")).to_have_text("SWITCH")
    expect(page.locator("#tackle")).to_be_enabled()
    expect(page.locator(".opponent.carrier")).to_have_count(1)
    phone("match", "defending")
    page.locator("#pauseBtn").click()
    expect(page.locator("#resume")).to_be_visible()
    phone("match", "pause")
    page.locator("#resume").click()
    page.set_viewport_size({"width": 667, "height": 375})
    check_match_controls(page)
    capture(page, folder, "match", "ui-match-landscape.png")


def check_match_controls(page):
    for target in ("#pauseBtn", "#moveJoystick", "#pass", "#sprint", "#tackle", "#shoot"):
        expect(page.locator(target)).to_be_in_viewport(ratio=1)


def capture_shootout(page, folder):
    page.goto(DEMO)
    page.locator('.mobile-nav [data-page="tournaments"]').click()
    entry = page.locator(".tournament-row").filter(has_text="Penalty Shootout").locator("button")
    entry.click()
    entry.click()
    page.locator("#kickoff").click()
    expect(page.locator("#penaltyBanner")).to_be_visible()
    expect(page.locator(".match-player:visible")).to_have_count(2)
    expect(page.locator("#shoot")).to_have_text("TAKE PENALTY")
    expect(page.locator("#shoot")).to_be_in_viewport(ratio=1)
    capture(page, folder, "match", "ui-shootout-mobile.png")


def seed_chances(page):
    # Replay the same chances for screenshot refreshes. Results are still
    # generated and saved by the actual game.
    page.evaluate("""() => {
        let seed = 27;
        Math.random = () => {
            seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
            return seed / 4294967296;
        };
    }""")


def capture_desktop(page, folder):
    # Keep the live clock still while taking the screenshots so the controls
    # cannot change from Pass to Switch between the check and the capture.
    page.clock.install(time="2026-01-01T12:00:00Z")
    page.clock.pause_at("2026-01-01T12:01:00Z")
    page.goto(DEMO)
    page.locator(".player-art").evaluate("image => image.decode()")
    capture(page, folder, "home", "ui-home-desktop.jpg")
    page.locator(".hero-actions .primary").click()
    expect(page.locator("#opponentStyle")).to_contain_text("AWAY")
    capture(page, folder, "prematch", "ui-match-preview-desktop.jpg")

    seed_chances(page)
    page.locator("#simulate").click()
    page.locator("#confirmSimulate").click()
    expect(page.locator("#reportStats")).to_contain_text("PASS ACCURACY")
    capture(page, folder, "report", "ui-report-desktop.jpg")

    page.locator('.nav[data-page="home"]').click()
    page.locator(".hero-actions .primary").click()
    page.locator("#kickoff").click()
    page.evaluate("Math.random = () => .99")
    page.locator("#shoot").click()  # A missed shot transfers the ball to the away keeper.
    expect(page.locator("#pass")).to_have_text("SWITCH")
    expect(page.locator("#shoot")).to_be_disabled()
    check_match_controls(page)
    capture(page, folder, "match", "ui-defending-desktop.jpg")


def capture_results(page, folder):
    page.goto(DEMO)
    seed_chances(page)
    page.locator('.mobile-nav [data-page="career"]').click()
    for index in range(5):
        page.locator("[data-fixture-index]").first.click()
        page.locator("#simulate").click()
        page.locator("#confirmSimulate").click()
        if index == 4:
            expect(page.locator("#reportStats")).to_contain_text("PASS ACCURACY")
            capture(page, folder, "report", "ui-report-mobile.png")
        page.locator("#reportContinue").click()
    expect(page.locator("#recentForm .result-mark")).to_have_count(5)
    capture(page, folder, "career", "ui-career-mobile.png")
    page.locator("#recentForm").click()
    expect(page.locator(".result-row")).to_have_count(5)
    capture(page, folder, "career", "ui-results-mobile.png")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--chromium", help="Use an existing Chromium executable")
    parser.add_argument("--mobile-only", action="store_true", help="Keep the desktop previews unchanged")
    args = parser.parse_args()

    # Only replace the committed set after every screen has loaded successfully.
    with TemporaryDirectory(dir=PREVIEWS) as tmp, sync_playwright() as playwright:
        folder = Path(tmp)
        browser = playwright.chromium.launch(executable_path=args.chromium)
        errors = []
        if not args.mobile_only:
            desktop = browser.new_page(viewport={"width": 1363, "height": 936}, reduced_motion="reduce")
            desktop.on("pageerror", lambda error: errors.append(str(error)))
            capture_desktop(desktop, folder)
            desktop.close()

        # Give each route its own save. The live match stays in progress at
        # the end of capture_phone and would otherwise block simulation.
        for route in (capture_phone, capture_results, capture_shootout):
            phone = browser.new_page(viewport={"width": 390, "height": 844}, has_touch=True,
                                     is_mobile=True, reduced_motion="reduce")
            phone.on("pageerror", lambda error: errors.append(str(error)))
            route(phone, folder)
            phone.close()
        browser.close()
        if errors:
            raise RuntimeError("\n".join(errors))

        for screenshot in sorted(folder.iterdir()):
            screenshot.replace(PREVIEWS / screenshot.name)
            print(screenshot.name)


if __name__ == "__main__":
    main()
