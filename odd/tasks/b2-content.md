# Feature: B2 content for en-es
B2 syllabus (80 units) plus sourcing tools for free, license-compatible content (Tatoeba sentences, Common Voice, VOA).
Branch: feat/b2-content (from feat/dictionary); unrelated uncommitted edits (DictationPage.razor, MemoryMatchPage.razor, audio.js) are the user's; never stage or commit them.

## Specs
- S1: "el temario lo quiero de 80 lecciones, quiero que uses temarios publicos solo para saber el orden de los temas y que informacion usar, despues crearas los temas en base a eso" — `docs/syllabus/en-es-b2.md`: 80 units, each with theme, grammar, vocabulary and story situation; public syllabi (British Council–EAQUALS Core Inventory B2, CEFR Companion Volume) only for order/coverage.
- S2: "entonces el vocabulario es exclusivo?" — each unit's vocabulary column is unique across B2 units and does not repeat any word already assigned to an A1/A2/B1 unit in `src/Libreglot.Content/Courses/en-es/vocabulary.json`.
- S3: "Tatoeba como fuente de frases ... Conviene un script que filtre las frases por longitud y por el vocabulario de cada unidad. Las frases importadas tienen que llevar crédito (CC BY)." — a tool under `tools/tatoeba-sentences/` that, from Tatoeba per-language exports, outputs en–es pairs for each B2 unit filtered by length and by that unit's vocabulary, each pair carrying Tatoeba sentence IDs, author usernames and license for attribution.
- S4: "agrega mas frases Unidades con pocas frases: las 33, 36 y 78 tienen 1 sola, y las 18, 19, 47, 53 y 56 tienen 2. Hay que agregar palabras más comunes o subir el máximo de palabras por frase."
- S5: "tambien termina el siguiente paso y haz una nueva branch" — next step = pass the units to lessons.json and write the first block-1 lessons with curated Tatoeba sentences, on a new branch.
- S6: "termina con esto Los bloques 2 a 8 del B2." — units 11-80 written like block 1: lesson markdown in the B1/B2 format (scene, Gramática, Vocabulario 12 rows, Frases útiles, Pronunciación, Practica + Respuestas, Tip), lessons.json entry, 6 sentences.json (~3 credited Tatoeba from tools/tatoeba-sentences/out/en-es-b2.json, with `source`), 8 dictation.json, 12 vocabulary rows per content unit (syllabus terms + support-bank words, all with `image`), CREDITS.md rows; vocabulary stays exclusive (S2).
- S7: "El audio de las lecciones nuevas." — run tools/generate-audio (Kokoro, en-es) so the new B2 dialogue, dictation and sentence lines have mp3 files; only new/changed lines.

## Tasks
- T1 [S1] Write the B2 syllabus. route: inline. commit: pending (not committed)
- T2 [S2] Make vocabulary exclusive and verify with a script against vocabulary.json (289 items, 0 repeats). route: inline. commit: pending
- T3 [S3] Tatoeba filter tool + README + tests. route: worker; 16 tests green, real run 778 pairs (reviews 0; units 33,36,78 have 1). commit: pending
- T4 [S4] Thin units: add exclusive vocabulary to units 3,8,11,18,19,28,33,36,47,53,56,67,78; default --max-words 16. route: inline; 327 items 0 repeats; 927 pairs, every content unit >=5 (18/19/33/36/47/53/56/78 now 15,15,7,15,15,7,15,15). commit: b8883ac
- T5 [S5] Block 1 (units 1-10): lessons.json entries + lesson markdown + sentences/dictation/vocabulary with curated Tatoeba pairs credited; new speakers in course.json and voices. route: worker. ; 478 passed, 0 failed, 18 skipped. commit: "feat(content): add B2 block 1 lessons" (slice: ~1.9k lines of content data for one block)
- T6 [S6] Block 2 (units 11-20). route: worker (parallel, staging); 478 passed, 0 failed, 18 skipped. commit: "feat(content): add B2 block 2 lessons"
- T7 [S6] Block 3 (21-30). route: worker (staging); B1 'spread' row moved to B2 u28; 478 passed, 0 failed, 18 skipped. commit: "feat(content): add B2 block 3"
- T8 [S6] Block 4 (31-40). route: worker (staging); 478 passed, 0 failed, 18 skipped. commit: "feat(content): add B2 blocks 4 and 5" (merged together: shared JSON files)
- T9 [S6] Block 5 (41-50). route: worker (staging); 478 passed, 0 failed, 18 skipped. commit: "feat(content): add B2 blocks 4 and 5" (merged together: shared JSON files)
- T10 [S6] Block 6 (51-60). route: worker (staging); B1 protest/vote rows moved to B2 u56; 478 passed, 0 failed, 18 skipped. commit: "feat(content): add B2 block 6"
- T11 [S6] Block 7 (61-70). route: worker (staging); 478 passed, 0 failed, 18 skipped. commit: "feat(content): add B2 block 7"
- T12 [S6] Block 8 (71-80). route: worker (staging); 478 passed, 0 failed, 18 skipped. commit: "feat(content): add B2 block 8"
- T13 [S6] (done: merge.py, append-only; per-block commits ee818a1 91a3e6a 19d3854 0b13730 400d8a3 + block 8) Merge staging into content files, regenerate grammar.json, run tests. route: inline. commit: one per block
- T14 [S7] Generate audio for B2 lines. route: inline (background). commit: pending

## Log
- L1: "prosigue con Temario B2 primero (lo más importante). Unas 40 unidades armadas a partir de los descriptores B2 del CEFR Companion Volume y del vocabulario NGSL/NAWL. Para cada unidad: tema, gramática, vocabulario y la situación de la historia. Con eso decidís todo lo demás. Tatoeba como fuente de frases. Es la fuente que más rinde porque trae pares en/fr/es ya traducidos, y sirve directo para los ejercicios de traducción y orden de palabras. Conviene un script que filtre las frases por longitud y por el vocabulario de cada unidad. Las frases importadas tienen que llevar crédito (CC BY). Common Voice para los dictados. Agrega audio real con distintos acentos, y es CC0, así que no exige atribución. VOA Learning English para las lecturas de B2. Es dominio público, viene con audio y tiene el nivel justo. Adaptalo, pero no lo copies entero. C1 después. Ahí sí entran Wikinews, Gutenberg y OpenStax, cuando haga falta texto auténtico y denso. Hoy no es la prioridad.  pero el temario lo quiero de 80 lecciones, quiero que uses temarios publicos solo para saber el orden de los temas y que informacion usar, despues crearas los temas en base a eso"
- L2: "prosigue, entonces el vocabulario es exclusivo?"
- L3: NGSL/NAWL official lists not downloaded; NAWL site shows no license — vocabulary not yet cross-checked against them.
- L4: "agrega mas frases Unidades con pocas frases: las 33, 36 y 78 tienen 1 sola, y las 18, 19, 47, 53 y 56 tienen 2. Hay que agregar palabras más comunes o subir el máximo de palabras por frase., tambien termina el siguiente paso y haz una nueva branch"
- L5: lessons.json entries require a non-empty markdown file (ContentFilesTests), so only written units get entries; B2 units 1-10 first.
- L6: "termina con esto Los bloques 2 a 8 del B2.\nEl audio de las lecciones nuevas."
- L7: Parallel writers can't share the JSON files: each block writes `.lg-staging/block-N/` (lessons.json, sentences.json, dictation.json, vocabulary.json, credits.md fragments) plus its own lesson markdown; the parent merges. Unassigned B2 bank words are split into `.lg-staging/bank-block-N.txt` so blocks never claim the same word. Femi (male, voice 5), Isla (female, 3), Ms Costa (female, sid 2 tweaked) added to course.json and voices.en.json.
