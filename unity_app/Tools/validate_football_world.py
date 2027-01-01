#!/usr/bin/env python3
"""Check the legacy Unity football catalogues without starting the editor."""

from collections import Counter
import json
from pathlib import Path
import sys

CATALOGUE_DIR = Path(__file__).resolve().parents[1] / "Assets/Data/FootballWorld"


def load_catalogue(directory, name):
    """Index the catalogue by ID and identify bad records at their source."""
    path = directory / f"{name}.json"
    with path.open(encoding="utf-8") as stream:
        data = json.load(stream)
    rows = data.get(name) if isinstance(data, dict) else None
    if not isinstance(rows, list):
        raise ValueError(f"{path.name} must contain an array called '{name}'")

    records = {}
    for number, row in enumerate(rows, start=1):
        key = row.get("id") if isinstance(row, dict) else None
        if not isinstance(key, str) or not key.strip():
            raise ValueError(f"{path.name} row {number} needs a non-empty string ID")
        # Reject duplicates before indexing. Overwriting the first row could hide a broken
        # club or league reference when validate walks the dictionary.
        if key in records:
            raise ValueError(f"{path.name} row {number} repeats ID '{key}'")
        records[key] = row
    return records


def validate(leagues, clubs, players, competitions):
    """Report independent errors together so they can be fixed in one pass."""
    counts = Counter()
    for key, club in clubs.items():
        league = club.get("leagueId")
        if not isinstance(league, str) or league not in leagues:
            yield f"Club {key} references unknown league {league}"
        else:
            counts[league] += 1

    for key, player in players.items():
        club = player.get("clubId")
        if not isinstance(club, str) or club not in clubs:
            yield f"Player {key} references unknown club {club}"
        rating = player.get("overall")
        # The Unity field stores an integer. JSON booleans are also ints in Python.
        if type(rating) is not int or not 1 <= rating <= 99:
            yield f"Player {key} has invalid overall {rating}"

    for key, competition in competitions.items():
        eligible = competition.get("eligibleLeagueIds", [])
        if not isinstance(eligible, list):
            yield f"Competition {key} needs an array of eligible league IDs"
            continue
        for league in eligible:
            if not isinstance(league, str) or league not in leagues:
                yield f"Competition {key} references unknown league {league}"

    # The Unity importer warns about mismatched counts. This offline check also fails
    # the command so stale league totals surface before import.
    for key, league in leagues.items():
        declared = league.get("clubCount")
        if type(declared) is not int or declared != counts[key]:
            yield f"League {key} declares {declared} clubs but has {counts[key]}"


def main():
    try:
        catalogues = {
            name: load_catalogue(CATALOGUE_DIR, name)
            for name in ("leagues", "clubs", "players", "competitions")
        }
    except (OSError, ValueError) as error:
        print(f"FAILED: {error}", file=sys.stderr)
        return 1

    for name, records in catalogues.items():
        print(f"{name.title()}: {len(records)}")

    errors = list(validate(**catalogues))
    if errors:
        print(f"FAILED: {len(errors)} validation error(s)")
        print("\n".join(errors))
        return 1

    print("PASS: unique IDs, club and player references, competitions, ratings and club counts")
    return 0


if __name__ == "__main__":
    sys.exit(main())
