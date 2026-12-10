# tatoeba-sentences

Dev tool that picks English–Spanish sentence pairs from [Tatoeba](https://tatoeba.org) for each unit of a syllabus,
filtered by sentence length and by that unit's vocabulary, as raw material for translation and word-order exercises.

It reads the unit tables of the syllabus markdown (default `docs/syllabus/en-es-b2.md`; rows
`| N | Title | Theme | Grammar | *w1*, *w2* | Situation |`, column 5 holds the vocabulary as `*word*` items) and the
Tatoeba per-language exports:

- `https://downloads.tatoeba.org/exports/per_language/eng/eng_sentences_detailed.tsv.bz2`
- `https://downloads.tatoeba.org/exports/per_language/spa/spa_sentences_detailed.tsv.bz2`
- `https://downloads.tatoeba.org/exports/per_language/eng/eng-spa_links.tsv.bz2`

For each unit it keeps English sentences that:

- contain at least one vocabulary item as a whole word or phrase, case-insensitive (`air` does not match `chair`).
  The item's first word may carry a simple inflection, `-s`, `-es`, `-ed`, `-ing`, `-d` (also `-ing` after dropping a
  final `e`), so `settle in` matches `settled in` and `settling in`; the rest of a phrase must match exactly;
- have between `--min-words` and `--max-words` words (both inclusive);
- have a username (sentences without an author to credit are skipped) and a linked Spanish translation that also has
  a username (the lowest such Spanish id is used).

Sentences matching more items come first, then shorter ones, then lower ids, so the output is deterministic. At most
`--per-unit` pairs per unit. Units without vocabulary (reviews) get no sentences.

## Run

Needs only [uv](https://docs.astral.sh/uv/); the script uses the Python standard library only.

```sh
uv run --no-project tools/tatoeba-sentences/tatoeba.py             # downloads missing exports, then builds
uv run --no-project tools/tatoeba-sentences/tatoeba.py download    # re-download the exports
uv run --no-project tools/tatoeba-sentences/tatoeba.py --per-unit 30 --max-words 10
```

Options:

| Option | Default | Meaning |
|---|---|---|
| `--syllabus` | `docs/syllabus/en-es-b2.md` | syllabus markdown |
| `--cache` | `tools/tatoeba-sentences/.cache/` | where the exports are stored (git-ignored) |
| `--out` | `tools/tatoeba-sentences/out/en-es-b2.json` | output JSON (git-ignored) |
| `--min-words` | 5 | minimum English words, inclusive |
| `--max-words` | 16 | maximum English words, inclusive |
| `--per-unit` | 15 | maximum pairs per unit |

Output: a list of `{unit, title, sentences: [{en, es, matched, source}]}`, where `source` is
`{name: "Tatoeba", enId, esId, enAuthor, esAuthor, license: "CC BY 2.0 FR", url}` (`url` is the English sentence page,
`https://tatoeba.org/en/sentences/show/<enId>`). A per-unit count is printed, including the units with zero matches.

Tests (no network): `uv run --no-project python -m unittest discover -s tools/tatoeba-sentences`

## License and attribution

Tatoeba sentences are licensed [CC BY 2.0 FR](https://creativecommons.org/licenses/by/2.0/fr/). Any sentence copied
into the course must keep its credit: the author usernames (`enAuthor`, `esAuthor`), the Tatoeba sentence ids and a
link to the sentence, plus the license. Do not commit the downloaded exports or the output.

The output is a candidate list to curate by hand: check that each sentence fits the unit (the match is purely
lexical, `air` the noun and `air` the verb look the same), that the translation is right and natural, and that the
content is appropriate. Do not paste it into the course blindly.
