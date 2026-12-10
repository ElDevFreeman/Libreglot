"""Selects Tatoeba en-es sentence pairs for each unit of a syllabus (see README.md).

Reads the unit tables of the syllabus markdown (column 5 holds the unit's vocabulary as *word* items) and the
Tatoeba per-language exports (English and Spanish detailed sentences plus the eng-spa links), and writes, per unit,
English sentences that contain at least one vocabulary item (whole word/phrase, simple inflections), have a word
count within the limits and an authored Spanish translation. Every pair carries Tatoeba IDs, authors and license
(CC BY 2.0 FR) so it can be credited. The output is a candidate list to curate by hand.

Standard library only: uv run --no-project tools/tatoeba-sentences/tatoeba.py
"""

from __future__ import annotations

import argparse
import bz2
import csv
import json
import re
import sys
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
DEFAULT_SYLLABUS = ROOT / "docs" / "syllabus" / "en-es-b2.md"
DEFAULT_CACHE = HERE / ".cache"
DEFAULT_OUT = HERE / "out" / "en-es-b2.json"

EXPORTS = "https://downloads.tatoeba.org/exports/per_language"
FILES = {
    "eng_sentences_detailed.tsv.bz2": f"{EXPORTS}/eng/eng_sentences_detailed.tsv.bz2",
    "spa_sentences_detailed.tsv.bz2": f"{EXPORTS}/spa/spa_sentences_detailed.tsv.bz2",
    "eng-spa_links.tsv.bz2": f"{EXPORTS}/eng/eng-spa_links.tsv.bz2",
}
LICENSE = "CC BY 2.0 FR"
SHOW_URL = "https://tatoeba.org/en/sentences/show/{}"

UNIT_ROW = re.compile(r"^\|\s*(\d+)\s*\|")
ITEM = re.compile(r"\*([^*]+)\*")
# A word: letters/digits, optionally joined by apostrophes or hyphens ("don't", "far-fetched").
WORD = re.compile(r"[^\W_]+(?:['’\-][^\W_]+)*")


# --- syllabus ---------------------------------------------------------------------------------------------------

def parse_syllabus(markdown: str) -> list[dict]:
    """Unit rows `| N | Title | Theme | Grammar | *w1*, *w2* | Situation |` -> unit, title, vocabulary."""
    units = []
    for line in markdown.splitlines():
        if not UNIT_ROW.match(line):
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if len(cells) < 5:
            continue
        vocabulary = [m.strip() for m in ITEM.findall(cells[4]) if m.strip()]
        units.append({"unit": int(cells[0]), "title": cells[1], "vocabulary": vocabulary})
    return units


# --- matching ---------------------------------------------------------------------------------------------------

def tokenize(text: str) -> list[str]:
    return [w.lower().replace("’", "'") for w in WORD.findall(text)]


def word_count(text: str) -> int:
    return len(WORD.findall(text))


def forms(word: str) -> set[str]:
    """The word plus simple inflections: -s, -es, -ed, -ing, -d (and -ing dropping a final e: settle -> settling)."""
    result = {word, word + "s", word + "es", word + "ed", word + "ing", word + "d"}
    if word.endswith("e") and len(word) > 2:
        result.add(word[:-1] + "ing")
    return result


def match_items(items: list[str], tokens: list[str]) -> list[str]:
    """The items found in the tokens as whole words/phrases; only the first word of an item inflects."""
    found = []
    for item in items:
        words = tokenize(item)
        if not words:
            continue
        first, rest = forms(words[0]), words[1:]
        for i, token in enumerate(tokens):
            if token in first and tokens[i + 1:i + 1 + len(rest)] == rest:
                found.append(item)
                break
    return found


def index_units(units: list[dict]) -> dict[str, list[tuple[int, int, str, list[str]]]]:
    """Form of an item's first word -> (unit, item position, item, rest of the item's words)."""
    index: dict[str, list[tuple[int, int, str, list[str]]]] = {}
    for u in units:
        for position, item in enumerate(u["vocabulary"]):
            words = tokenize(item)
            if words:
                for form in forms(words[0]):
                    index.setdefault(form, []).append((u["unit"], position, item, words[1:]))
    return index


def match_units(index: dict, tokens: list[str]) -> dict[int, list[str]]:
    """Unit -> matched items (in vocabulary order), same rules as match_items but in one pass over the tokens."""
    hits: dict[int, dict[int, str]] = {}
    for i, token in enumerate(tokens):
        for unit, position, item, rest in index.get(token, ()):
            if tokens[i + 1:i + 1 + len(rest)] == rest:
                hits.setdefault(unit, {})[position] = item
    return {unit: [items[p] for p in sorted(items)] for unit, items in hits.items()}


# --- Tatoeba exports --------------------------------------------------------------------------------------------

def read_tsv(path: Path):
    with bz2.open(path, "rt", encoding="utf-8", newline="") as f:
        yield from csv.reader(f, delimiter="\t", quoting=csv.QUOTE_NONE)


def author(username: str) -> str:
    username = (username or "").strip()
    return "" if username in ("", "\\N") else username


def read_links(path: Path) -> dict[int, list[int]]:
    links: dict[int, list[int]] = {}
    for row in read_tsv(path):
        if len(row) >= 2 and row[0].isdigit() and row[1].isdigit():
            links.setdefault(int(row[0]), []).append(int(row[1]))
    return links


def read_sentences(path: Path, keep=None):
    """(id, text, author) of authored sentences, optionally only ids for which keep(id) is true."""
    for row in read_tsv(path):
        if len(row) < 4 or not row[0].isdigit():
            continue
        sentence_id = int(row[0])
        if keep is not None and not keep(sentence_id):
            continue
        name = author(row[3])
        if name:
            yield sentence_id, row[2], name


def build(units: list[dict], cache: Path, min_words: int = 5, max_words: int = 16, per_unit: int = 15) -> list[dict]:
    links = read_links(cache / "eng-spa_links.tsv.bz2")

    candidates: dict[int, list[tuple[int, int, str, str, list[str]]]] = {u["unit"]: [] for u in units}
    needed_es: set[int] = set()
    index = index_units(units)
    for en_id, text, en_author in read_sentences(cache / "eng_sentences_detailed.tsv.bz2", links.__contains__):
        count = word_count(text)
        if not min_words <= count <= max_words:
            continue
        for unit, matched in match_units(index, tokenize(text)).items():
            candidates[unit].append((en_id, count, text, en_author, matched))
            needed_es.update(links[en_id])

    spanish = {i: (t, a) for i, t, a in read_sentences(cache / "spa_sentences_detailed.tsv.bz2", needed_es.__contains__)}

    result = []
    for u in units:
        chosen = []
        ranked = sorted(candidates[u["unit"]], key=lambda c: (-len(c[4]), c[1], c[0]))
        for en_id, _, text, en_author, matched in ranked:
            translations = sorted(i for i in links[en_id] if i in spanish)
            if not translations:
                continue
            es_id = translations[0]
            es_text, es_author = spanish[es_id]
            chosen.append({
                "en": text,
                "es": es_text,
                "matched": matched,
                "source": {
                    "name": "Tatoeba",
                    "enId": en_id,
                    "esId": es_id,
                    "enAuthor": en_author,
                    "esAuthor": es_author,
                    "license": LICENSE,
                    "url": SHOW_URL.format(en_id),
                },
            })
            if len(chosen) >= per_unit:
                break
        result.append({"unit": u["unit"], "title": u["title"], "sentences": chosen})
    return result


# --- download ---------------------------------------------------------------------------------------------------

def download(cache: Path, force: bool = False) -> None:
    cache.mkdir(parents=True, exist_ok=True)
    for name, url in FILES.items():
        target = cache / name
        if target.exists() and not force:
            continue
        print(f"Downloading {url}", flush=True)
        partial = target.with_name(target.name + ".part")
        with urllib.request.urlopen(url, timeout=60) as response, open(partial, "wb") as f:
            while chunk := response.read(1 << 20):
                f.write(chunk)
        partial.replace(target)


# --- cli --------------------------------------------------------------------------------------------------------

def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("command", nargs="?", choices=("build", "download"), default="build",
                        help="build (default; downloads missing exports first) or download (re-fetch the exports)")
    parser.add_argument("--syllabus", type=Path, default=DEFAULT_SYLLABUS, help="syllabus markdown")
    parser.add_argument("--cache", type=Path, default=DEFAULT_CACHE, help="folder for the Tatoeba exports")
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT, help="output JSON file")
    parser.add_argument("--min-words", type=int, default=5, help="minimum words per English sentence (inclusive)")
    parser.add_argument("--max-words", type=int, default=16, help="maximum words per English sentence (inclusive)")
    parser.add_argument("--per-unit", type=int, default=15, help="maximum sentence pairs per unit")
    args = parser.parse_args(argv)
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")  # titles with "…" on Windows consoles

    if args.command == "download":
        download(args.cache, force=True)
        return

    download(args.cache)
    units = parse_syllabus(args.syllabus.read_text(encoding="utf-8"))
    result = build(units, args.cache, args.min_words, args.max_words, args.per_unit)

    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")

    for u in result:
        print(f"Unit {u['unit']}: {len(u['sentences'])}  {u['title']}")
    zero = [str(u["unit"]) for u in result if not u["sentences"]]
    total = sum(len(u["sentences"]) for u in result)
    print(f"{total} pairs in {len(result)} units -> {args.out}")
    print(f"zero matches: {', '.join(zero) if zero else 'none'}")


if __name__ == "__main__":
    main(sys.argv[1:])
