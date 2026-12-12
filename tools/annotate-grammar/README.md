# annotate-grammar

Dev tool that annotates the grammar of the course sentences with [spaCy](https://spacy.io) (`en_core_web_sm`) and
their pronunciation with the [CMU Pronouncing Dictionary](https://github.com/prosegrinder/python-cmudict) (`cmudict`),
for the grammar breakdown of the Dictation page ("Así se forma la oración").

It reads `dictation.json` (`text`) and `sentences.json` (`sentence`) of a course under
`src/Libreglot.Content/Courses/<course>/` and writes `grammar.json` next to them: one entry per distinct sentence,
with every token's text, lemma, part of speech (`pos`, Universal POS such as `NOUN`, `VERB`, `PUNCT`), dependency
label (`dep`, such as `nsubj`, `ROOT`, `dobj`), `head` index and `ipa` (ARPAbet converted to IPA; left out when the
word is not in the dictionary, such as most names and numbers). Each entry also has `groups`: the parts of the
sentence as `{"role", "start", "end"}` token ranges (end exclusive), taken from the dependency tree of the main clause
and the clauses coordinated with it: `subject` (subject subtree), `verb` (auxiliaries + main verb + negation and
particles), `object`, `indirect_object`, `prepositional` (prepositional phrase subtree), `complement`
(attributes, open and clausal complements) and `adverbial`. The content files are only read, never modified.
The app reads `grammar.json` offline and labels the tags in Spanish (`GrammarLabels`); sentences without an entry
simply show no breakdown.

## Run

Needs only [uv](https://docs.astral.sh/uv/): it fetches Python, spaCy and the model into its own cache
(the dependencies, spaCy, the model and `cmudict`, are declared inline in the script).

```sh
uv run tools/annotate-grammar/annotate.py              # en-es (default)
uv run tools/annotate-grammar/annotate.py --course en-es
```

## When to re-run

After editing `dictation.json` or `sentences.json` (new, changed or removed sentences), then commit the regenerated
`grammar.json`. The test `GrammarFileTests.English_course_annotates_every_dictation_phrase_and_sentence` fails while
a sentence lacks its annotation. Only English courses have a model configured.
