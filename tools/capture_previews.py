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
    page.goto(DEMO)
    page.locator(".player-art").evaluate("image => image.decode()")

    def phone(screen, name=None):
        capture(page, folder, screen, f"ui-{name or screen}-mobile.png")

    def navigate(screen):
        page.locator(f'.mobile-nav [data-page="{screen}"]').click()

    phone("home")
    for screen in ("career", "tournaments", "store", "squad"):
        navigate(screen)
        phone(screen, "tournament" if screen == "tournaments" else screen)

    page.locator("#pitch .player-token").first.click()
    phone("player")
    navigate("home")
    page.locator('.mode-card[data-page="kit"]').click()
    phone("kit")

    navigate("home")
    page.locator(".hero-actions .primary").click()
    page.wait_for_load_state("networkidle")
    phone("prematch", "kickoff")
    page.locator("#kickoff").click()
    for size in ({"width": 390, "height": 844}, {"width": 667, "height": 375}):
        page.set_viewport_size(size)
        for target in ("#pauseBtn", "#moveJoystick", "#pass", "#sprint", "#tackle", "#shoot"):
            expect(page.locator(target)).to_be_in_viewport(ratio=1)
        if size["width"] < size["height"]:
            phone("match")
        else:
            capture(page, folder, "match", "ui-match-landscape.png")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--chromium", help="Use an existing Chromium executable")
    args = parser.parse_args()

    # Only replace the committed set after every screen has loaded successfully.
    with TemporaryDirectory(dir=PREVIEWS) as tmp, sync_playwright() as playwright:
        folder = Path(tmp)
        browser = playwright.chromium.launch(executable_path=args.chromium)
        desktop = browser.new_page(viewport={"width": 1366, "height": 810})
        desktop.goto(DEMO)
        desktop.locator(".player-art").evaluate("image => image.decode()")
        capture(desktop, folder, "home", "ui-home-desktop.jpg")
        desktop.close()

        phone = browser.new_page(viewport={"width": 390, "height": 844}, has_touch=True)
        errors = []
        phone.on("pageerror", lambda error: errors.append(str(error)))
        capture_phone(phone, folder)
        browser.close()
        if errors:
            raise RuntimeError("\n".join(errors))

        for screenshot in sorted(folder.iterdir()):
            screenshot.replace(PREVIEWS / screenshot.name)
            print(screenshot.name)


if __name__ == "__main__":
    main()
