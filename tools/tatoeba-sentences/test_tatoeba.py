"""Unit tests for tatoeba.py (stdlib only, no network).

Run: uv run --no-project python -m unittest discover -s tools/tatoeba-sentences
"""

from __future__ import annotations

import bz2
import io
import json
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path

import tatoeba

SYLLABUS = """# Temario

| # | Título | Tema | Gramática | Vocabulario | Situación |
|---|---|---|---|---|---|
| 1 | A Fresh Start | Contar | *past simple* | *settle in*, *take over*, *fresh start* | Primer día. |
| 2 | Fresh Air | Aire | *x* | *air*, *far-fetched* | Algo. |
| 10 | Review: The Housewarming | Repaso | Unidades 1–9 | — | Fiesta. |
"""


def write_bz2(path: Path, rows: list[list[str]]) -> None:
    with bz2.open(path, "wt", encoding="utf-8", newline="") as f:
        for row in rows:
            f.write("\t".join(row) + "\n")


class SyllabusTests(unittest.TestCase):
    def test_parses_unit_number_title_and_vocabulary(self):
        units = tatoeba.parse_syllabus(SYLLABUS)
        self.assertEqual(
            units,
            [
                {"unit": 1, "title": "A Fresh Start", "vocabulary": ["settle in", "take over", "fresh start"]},
                {"unit": 2, "title": "Fresh Air", "vocabulary": ["air", "far-fetched"]},
                {"unit": 10, "title": "Review: The Housewarming", "vocabulary": []},
            ],
        )

    def test_ignores_header_separator_and_non_table_lines(self):
        self.assertEqual(tatoeba.parse_syllabus("| # | Título |\n|---|---|\ntext *a*\n"), [])


class MatchingTests(unittest.TestCase):
    def matches(self, item: str, sentence: str) -> bool:
        return tatoeba.match_items([item], tatoeba.tokenize(sentence)) == [item]

    def test_phrase_matches_with_inflected_first_word(self):
        self.assertTrue(self.matches("settle in", "We settled in quickly after the move."))
        self.assertTrue(self.matches("settle in", "They are settling in nicely."))
        self.assertTrue(self.matches("settle in", "She settles in fast."))
        self.assertTrue(self.matches("take over", "He wants to take over the company."))

    def test_phrase_requires_the_whole_phrase_in_order(self):
        self.assertFalse(self.matches("settle in", "In the end we settled."))
        self.assertFalse(self.matches("fresh start", "A fresh new start."))

    def test_only_the_first_word_of_a_phrase_inflects(self):
        self.assertFalse(self.matches("fresh start", "A fresh starts here."))

    def test_whole_word_only(self):
        self.assertFalse(self.matches("air", "Sit on the chair."))
        self.assertFalse(self.matches("air", "She is a fairy."))
        self.assertTrue(self.matches("air", "The air is cold."))

    def test_single_word_inflections(self):
        for form in ("air", "airs", "aired", "airing"):
            self.assertTrue(self.matches("air", f"They {form} it."), form)
        self.assertTrue(self.matches("box", "Two boxes."))
        self.assertTrue(self.matches("bake", "She baked bread."))
        self.assertFalse(self.matches("air", "The airport is far."))

    def test_case_insensitive_and_hyphenated(self):
        self.assertTrue(self.matches("air", "AIR is free."))
        self.assertTrue(self.matches("far-fetched", "That story is Far-Fetched."))
        self.assertFalse(self.matches("far-fetched", "It is far, fetched by him."))

    def test_word_count(self):
        self.assertEqual(tatoeba.word_count("I don't like the air-conditioner, Tom."), 6)


class SelectionFixture(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.dir = Path(self.tmp.name)

    def build(self, eng: list[list[str]], spa: list[list[str]], links: list[list[str]], **options):
        write_bz2(self.dir / "eng_sentences_detailed.tsv.bz2", eng)
        write_bz2(self.dir / "spa_sentences_detailed.tsv.bz2", spa)
        write_bz2(self.dir / "eng-spa_links.tsv.bz2", links)
        units = tatoeba.parse_syllabus(SYLLABUS)
        return tatoeba.build(units, self.dir, **options)


def eng(id_: int, text: str, user: str = "alice") -> list[str]:
    return [str(id_), "eng", text, user, "2010-01-01 00:00:00", "2010-01-01 00:00:00"]


def spa(id_: int, text: str, user: str = "bruno") -> list[str]:
    return [str(id_), "spa", text, user, "2010-01-01 00:00:00", "2010-01-01 00:00:00"]


def unit(result, number):
    return next(u for u in result if u["unit"] == number)


class SelectionTests(SelectionFixture):
    def test_length_filter_boundaries_are_inclusive(self):
        result = self.build(
            [
                eng(1, "The air is cold."),  # 4 words
                eng(2, "The air is very cold."),  # 5 words
                eng(3, "The air is very cold today."),  # 6 words
                eng(4, "The air is very very cold today."),  # 7 words
            ],
            [spa(101, "a"), spa(102, "b"), spa(103, "c"), spa(104, "d")],
            [["1", "101"], ["2", "102"], ["3", "103"], ["4", "104"]],
            min_words=5,
            max_words=6,
        )
        self.assertEqual([s["source"]["enId"] for s in unit(result, 2)["sentences"]], [2, 3])

    def test_requires_a_spanish_translation(self):
        result = self.build([eng(1, "The air is very cold.")], [spa(101, "a")], [])
        self.assertEqual(unit(result, 2)["sentences"], [])

    def test_skips_sentences_without_author(self):
        result = self.build(
            [eng(1, "The air is very cold.", ""), eng(2, "The air is very cold here.", "\\N"),
             eng(3, "The air is cold up there.")],
            [spa(101, "a"), spa(102, "b"), spa(103, "c", "")],
            [["1", "101"], ["2", "102"], ["3", "103"]],
        )
        self.assertEqual(unit(result, 2)["sentences"], [])

    def test_uses_an_authored_translation_when_one_lacks_an_author(self):
        result = self.build(
            [eng(1, "The air is very cold.")],
            [spa(101, "sin autor", ""), spa(102, "El aire está muy frío.")],
            [["1", "101"], ["1", "102"]],
        )
        self.assertEqual(unit(result, 2)["sentences"][0]["es"], "El aire está muy frío.")

    def test_cap_and_deterministic_order(self):
        rows = [
            eng(5, "The air here is cold and far-fetched."),  # 2 items, 7 words
            eng(4, "The air is very cold today."),  # 1 item, 6 words
            eng(3, "The air is very cold."),  # 1 item, 5 words, id 3
            eng(2, "The cold air is nice."),  # 1 item, 5 words, id 2
            eng(1, "This idea is very far-fetched indeed."),  # 1 item, 6 words
        ]
        spa_rows = [spa(100 + i, f"es{i}") for i in range(1, 6)]
        links = [[str(i), str(100 + i)] for i in range(1, 6)]
        result = self.build(rows, spa_rows, links, per_unit=4)
        self.assertEqual([s["source"]["enId"] for s in unit(result, 2)["sentences"]], [5, 2, 3, 1])
        again = self.build(list(reversed(rows)), spa_rows, list(reversed(links)), per_unit=4)
        self.assertEqual(again, result)

    def test_output_carries_attribution(self):
        result = self.build(
            [eng(7, "We settled in quickly after the move.")],
            [spa(70, "Nos instalamos rápido después de la mudanza.")],
            [["7", "70"]],
        )
        self.assertEqual(
            unit(result, 1),
            {
                "unit": 1,
                "title": "A Fresh Start",
                "sentences": [
                    {
                        "en": "We settled in quickly after the move.",
                        "es": "Nos instalamos rápido después de la mudanza.",
                        "matched": ["settle in"],
                        "source": {
                            "name": "Tatoeba",
                            "enId": 7,
                            "esId": 70,
                            "enAuthor": "alice",
                            "esAuthor": "bruno",
                            "license": "CC BY 2.0 FR",
                            "url": "https://tatoeba.org/en/sentences/show/7",
                        },
                    }
                ],
            },
        )
        self.assertEqual(unit(result, 10), {"unit": 10, "title": "Review: The Housewarming", "sentences": []})


class CliTests(SelectionFixture):
    def test_writes_json_and_prints_summary_including_zero_matches(self):
        write_bz2(self.dir / "eng_sentences_detailed.tsv.bz2", [eng(1, "The air is very cold.")])
        write_bz2(self.dir / "spa_sentences_detailed.tsv.bz2", [spa(101, "El aire está muy frío.")])
        write_bz2(self.dir / "eng-spa_links.tsv.bz2", [["1", "101"]])
        syllabus = self.dir / "syllabus.md"
        syllabus.write_text(SYLLABUS, encoding="utf-8")
        out = self.dir / "out" / "result.json"
        stdout = io.StringIO()
        with redirect_stdout(stdout):
            tatoeba.main(["build", "--syllabus", str(syllabus), "--cache", str(self.dir), "--out", str(out)])
        data = json.loads(out.read_text(encoding="utf-8"))
        self.assertEqual([len(u["sentences"]) for u in data], [0, 1, 0])
        text = stdout.getvalue()
        self.assertIn("Unit 1", text)
        self.assertIn("Unit 2", text)
        self.assertIn("Unit 10", text)
        self.assertIn("zero matches: 1, 10", text)


if __name__ == "__main__":
    unittest.main()
