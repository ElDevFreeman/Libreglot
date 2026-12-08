# Feature: Dictionary section
New "/dictionary" section in Libreglot: search words, see course sentences and examples, use an online dictionary when needed, save favorite words.
Branch: feat/dictionary. Unrelated uncommitted content edits in the worktree are the user's; never stage or commit them.

## Specs
- S1: "una nueva seccion en la que pueda buscar las palabras de mi interes, junto a horaciones y ejemplos que me puedan servir" — new page `/dictionary` with a nav entry "Diccionario" in `src/Libreglot.Shared/Layout/NavMenu.razor`; UI copy in Spanish like the rest of the app.
- S2: Search works offline over the current course content: vocabulary (`IVocabularyRepository.GetAllAsync`) matched by term or translation (case- and accent-insensitive), ranked exact > prefix > contains; each result shows term, translation, topic, level, description, picture when available, and a speak button.
- S3: Each word shows example sentences from the course (`ISentenceRepository.GetByLevelAsync(courseId, null)`) that contain the word as a whole word (case-insensitive), with their translation; at most a bounded number (e.g. 5) per word. A query with no vocabulary match still lists course sentences containing it.
- S4: "Puede ser online y ofline" — when online, the user can also query an online dictionary for the searched word: definitions, part of speech, phonetic and example sentences from dictionaryapi.dev (`https://api.dictionaryapi.dev/api/v2/entries/en/<word>`, free, no key), only for the English target language; plus on-demand translation via the existing `ITranslator`. Network failure or not-found shows a friendly message and the offline results remain.
- S5: "Sí, guardar favoritas" — the user can mark/unmark words as favorites; favorites persist via `IPreferenceStore` (key per course), and the page shows a "Mis palabras" list of favorites when the search box is empty.

## Tasks
- T1 [S2,S3,S5] Application: `DictionaryService` (search + examples + favorites) with xUnit tests. route: inline. commit: pending
- T2 [S4] Application: `IOnlineDictionary` + dictionaryapi.dev implementation, DI, tests for JSON parsing and failure. route: worker mxf80i56-4-jyzn (16/16 green; DI registration by parent pending). commit: pending
- T3 [S1,S2-S5] Shared UI: `/dictionary` page + nav item + README mention. route: inline. commit: pending

## Log
- L1: "En la aplicacion me gustaria una nueva seccion en la que pueda buscar las palabras de mi interes, junto a horaciones y ejemplos que me puedan servir"
- L2: Source answer: "Puede ser online y ofline". Favorites answer: "Sí, guardar favoritas".
- L3 (new request, separate feature): "Me gustaria agregar una actividad que consista en escribir lo que escuchas pero siempre vengan con la pista de que Escribe la oracion de acuerdo a lo que escuches basandote en sus iniciales de la oracion y pondra las iniciales con las que empieza, ademas en la misma oracion te explique cual es el subject, verb, proposition, noun y todo lo que la conforma y que todo se pueda hacer con el teclado sin necesidad de usar el mouse para confirmar"
- L4 (new bug report, separate fix): "recienteme probe en un dispositivo android el ejecutable y funciono todo menos la busqueda con youtube me arrojaba que no podia correr fuera de youtube pero con el link funcionaba directamente"
