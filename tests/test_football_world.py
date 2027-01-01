"""Small, isolated fixtures for the legacy Unity catalogue validator."""

import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from unity_app.Tools.validate_football_world import load_catalogue, validate


class FootballWorldTests(unittest.TestCase):
    def setUp(self):
        self.leagues = {"top": {"clubCount": 1}, "empty": {"clubCount": 0}}
        self.clubs = {"city": {"leagueId": "top"}}
        self.players = {"captain": {"clubId": "city", "overall": 99}}
        self.competitions = {"cup": {"eligibleLeagueIds": ["top"]}}

    def errors(self):
        return list(validate(self.leagues, self.clubs, self.players, self.competitions))

    def test_rating_limits_and_empty_league(self):
        for rating in (1, 99):
            with self.subTest(rating=rating):
                self.players["captain"]["overall"] = rating
                self.assertEqual(self.errors(), [])

    def test_invalid_rating_names_the_player(self):
        # Python treats True as an int. A range check alone would accept it as a rating of 1.
        for rating in (0, 100, 4.5, "84", None, True):
            with self.subTest(rating=rating):
                self.players["captain"]["overall"] = rating
                self.assertEqual(self.errors(), [f"Player captain has invalid overall {rating}"])

    def test_all_broken_references_are_reported_together(self):
        # Moving the only club breaks two checks at once. Its new league is unknown and the old
        # league is now one club short.
        self.clubs["city"]["leagueId"] = "missing"
        self.players["captain"]["clubId"] = "gone"
        self.competitions["cup"]["eligibleLeagueIds"] = ["missing"]
        self.assertCountEqual(self.errors(), [
            "Club city references unknown league missing",
            "Player captain references unknown club gone",
            "Competition cup references unknown league missing",
            "League top declares 1 clubs but has 0",
        ])

    def test_invalid_eligible_leagues_do_not_hide_other_errors(self):
        self.competitions["cup"]["eligibleLeagueIds"] = None
        self.leagues["top"]["clubCount"] = 2
        self.assertEqual(len(self.errors()), 2)

    def test_bad_catalogue_reports_file_and_row(self):
        cases = [
            ([], "array"),
            ({"clubs": {}}, "array"),
            ({"clubs": [None]}, "row 1"),
            ({"clubs": [{"id": " "}]}, "row 1"),
            ({"clubs": [{"id": "city"}, {"id": "city"}]}, "row 2 repeats ID 'city'"),
        ]
        with TemporaryDirectory() as temp:
            path = Path(temp) / "clubs.json"
            for payload, reason in cases:
                with self.subTest(payload=payload):
                    path.write_text(json.dumps(payload), encoding="utf-8")
                    with self.assertRaisesRegex(ValueError, rf"clubs\.json.*{reason}"):
                        load_catalogue(path.parent, "clubs")
