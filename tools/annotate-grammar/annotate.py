# /// script
# requires-python = ">=3.10,<3.13"
# dependencies = [
#   "spacy>=3.8,<3.9",
#   "cmudict>=1.0.13",
#   "en_core_web_sm @ https://github.com/explosion/spacy-models/releases/download/en_core_web_sm-3.8.0/en_core_web_sm-3.8.0-py3-none-any.whl",
# ]
# ///
"""Annotates the grammar of the course sentences with spaCy (see README.md).

Reads dictation.json ("text") and sentences.json ("sentence") of a course and writes grammar.json:
one entry per distinct sentence, sorted by text, with every token (punctuation included, pos PUNCT), its IPA
pronunciation (CMU Pronouncing Dictionary, omitted when the word is unknown) and the sentence parts ("groups":
role + token range [start, end), derived from the dependency tree). The content files are only read, never modified.
"""

from __future__ import annotations

import argparse
import unicodedata
import json
from pathlib import Path

import cmudict
import spacy

ROOT = Path(__file__).resolve().parents[2]
COURSES = ROOT / "src" / "Libreglot.Content" / "Courses"
MODELS = {"en": "en_core_web_sm"}


def read_texts(course: Path) -> list[str]:
    texts: set[str] = set()
    for file, key in (("dictation.json", "text"), ("sentences.json", "sentence")):
        path = course / file
        if not path.exists():
            continue
        for item in json.loads(path.read_text(encoding="utf-8")):
            text = (item.get(key) or "").strip()
            if text:
                texts.add(text)
    return sorted(texts)


# ARPAbet (CMU dictionary) -> IPA. Vowels carry a stress digit: 0 unstressed, 1 primary, 2 secondary.
ARPABET = {
    "AA": "ɑ", "AE": "æ", "AH": "ʌ", "AO": "ɔ", "AW": "aʊ", "AY": "aɪ", "EH": "ɛ", "ER": "ɝ", "EY": "eɪ",
    "IH": "ɪ", "IY": "i", "OW": "oʊ", "OY": "ɔɪ", "UH": "ʊ", "UW": "u",
    "B": "b", "CH": "tʃ", "D": "d", "DH": "ð", "F": "f", "G": "ɡ", "HH": "h", "JH": "dʒ", "K": "k", "L": "l",
    "M": "m", "N": "n", "NG": "ŋ", "P": "p", "R": "r", "S": "s", "SH": "ʃ", "T": "t", "TH": "θ", "V": "v",
    "W": "w", "Y": "j", "Z": "z", "ZH": "ʒ",
}
UNSTRESSED = {"AH": "ə", "ER": "ɚ"}
# spaCy splits contractions ("don't" -> "do" + "n't"); the CMU dictionary only knows whole words.
CONTRACTIONS = {"n't": "nt", "'re": "ɚ", "'ve": "v", "'d": "d", "'ll": "l", "'s": "z", "'m": "m"}


def to_ipa(phones: list[str]) -> str:
    out = []
    for phone in phones:
        base, stress = phone.rstrip("012"), phone[len(phone.rstrip("012")):]
        out.append(UNSTRESSED.get(base, ARPABET[base]) if stress == "0" else ARPABET[base])
    return "".join(out)


def ipa_of(pronunciations: dict, token) -> str | None:
    if token.is_punct or token.is_space:
        return None
    word = token.text.lower().replace("’", "'")
    if word in CONTRACTIONS:
        return CONTRACTIONS[word]
    # Names written with accents (Sofía, Bogotá) are in the dictionary without them.
    plain = unicodedata.normalize("NFKD", word).encode("ascii", "ignore").decode()
    phones = pronunciations.get(word) or pronunciations.get(plain)
    return to_ipa(phones[0]) if phones else None


# Sentence parts: which dependents of a clause verb start a group, and its role.
PART_OF = {
    "nsubj": "subject", "nsubjpass": "subject", "csubj": "subject", "expl": "subject",
    "dobj": "object",
    "dative": "indirect_object", "iobj": "indirect_object",
    "prep": "prepositional", "agent": "prepositional",
    "attr": "complement", "acomp": "complement", "oprd": "complement", "xcomp": "complement", "ccomp": "complement",
    "advmod": "adverbial", "npadvmod": "adverbial", "advcl": "adverbial",
}
VERB_PARTS = {"aux", "auxpass", "neg", "prt"}


def runs(indexes: list[int]) -> list[tuple[int, int]]:
    """Contiguous runs of token indexes as [start, end) ranges ("Do you like" -> "Do", "like")."""
    result: list[tuple[int, int]] = []
    for i in sorted(indexes):
        if result and result[-1][1] == i:
            result[-1] = (result[-1][0], i + 1)
        else:
            result.append((i, i + 1))
    return result


def span(doc, token) -> tuple[int, int]:
    """The subtree of a token, without punctuation at its edges."""
    start, end = token.left_edge.i, token.right_edge.i + 1
    while start < end and doc[start].is_punct:
        start += 1
    while end > start and doc[end - 1].is_punct:
        end -= 1
    return start, end


def groups_of(doc) -> list[dict]:
    """Subject, verb (auxiliaries + main verb + negation), objects, prepositional phrases, complements and
    adverbials of the main clause and of the clauses coordinated with it ("..., but the hotel is ...")."""
    heads = [t for t in doc if t.dep_ == "ROOT"]
    for head in list(heads):
        heads.extend(t for t in head.conjuncts if t.pos_ in ("VERB", "AUX"))

    found: list[tuple[int, int, str]] = []
    for head in heads:
        if head.pos_ not in ("VERB", "AUX"):
            continue
        verb = [head.i] + [c.i for c in head.children if c.dep_ in VERB_PARTS]
        found.extend((start, end, "verb") for start, end in runs(verb))
        for child in head.children:
            if child.dep_ in PART_OF:
                start, end = span(doc, child)
                if start < end:
                    found.append((start, end, PART_OF[child.dep_]))

    result: list[dict] = []
    for start, end, role in sorted(found):
        if result and start < result[-1]["end"]:
            continue  # never overlap (a part nested in a previous one)
        if result and role == "adverbial" and result[-1]["role"] == role and result[-1]["end"] == start:
            result[-1]["end"] = end  # "all" + "day" -> "all day"
            continue
        result.append({"role": role, "start": start, "end": end})
    return result


def annotate(nlp, pronunciations: dict, text: str) -> dict:
    doc = nlp(text)
    tokens = []
    for t in doc:
        token = {"text": t.text, "lemma": t.lemma_, "pos": t.pos_, "dep": t.dep_, "head": t.head.i}
        if (ipa := ipa_of(pronunciations, t)) is not None:
            token["ipa"] = ipa
        tokens.append(token)
    return {"text": text, "tokens": tokens, "groups": groups_of(doc)}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--course", default="en-es", help="course folder under src/Libreglot.Content/Courses")
    args = parser.parse_args()

    course = COURSES / args.course
    language = args.course.split("-")[0]
    if language not in MODELS:
        raise SystemExit(f"No spaCy model configured for '{language}'.")

    nlp = spacy.load(MODELS[language])
    pronunciations = cmudict.dict()
    entries = [annotate(nlp, pronunciations, text) for text in read_texts(course)]

    # One sentence per line: stable, reviewable diffs when the content changes.
    lines = [json.dumps(e, ensure_ascii=False, separators=(",", ":")) for e in entries]
    out = course / "grammar.json"
    out.write_text("[\n" + ",\n".join(lines) + "\n]\n", encoding="utf-8", newline="\n")
    print(f"{len(entries)} sentences -> {out.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
