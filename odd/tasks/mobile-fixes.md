# Feature: Mobile fixes across modules
Fix the phone problems found by the audit of every module (390 px, touch, on-screen keyboard, MAUI Android WebView). Dictation is out of scope (already done in cbd8eed).
Branch: feat/dictionary. Unrelated uncommitted user edits exist in README.md, NavMenu.razor (SocialLinks block), Components/SocialLinks.razor, src/Libreglot.Content/Courses/en-es/*.json, tools/generate-audio/voices.en.json: never stage or commit them; NavMenu edits must leave the user's SocialLinks lines untouched.

## Specs
User request: "analiza todos los modulos para que funcionen en celular"; chosen: "Importantes y medios (1 a 10)".
- S1 (zoom): src/Libreglot/wwwroot/index.html viewport drops `maximum-scale=1.0, user-scalable=no` (keep width=device-width, initial-scale=1.0, viewport-fit=cover); boot screens use `min-height: 100dvh` with a 100vh fallback in both index.html files.
- S2 (external links): links with target="_blank" (SongPage "Ver en YouTube", Dictionary online source link, SocialLinks, Download, Privacy, Terms) open in the system browser/app on MAUI Android instead of inside the WebView; WASM keeps opening a new tab. Preferred: MAUI host intercepts external navigation (BlazorWebView `UrlLoading` → `UrlLoadingStrategy.OpenExternally` for non-app origins) so no page markup changes are needed.
- S3 (keyboard popping up): SpellingBee, TimeAttack and VerbBattle do not re-focus the input (and reopen the on-screen keyboard) on every new word on touch devices; on desktop (fine pointer) they keep focusing as today. TimeAttack keeps focus during a round if it already has it. Dictionary search box does not autofocus on touch devices. The global autofocus.js does not focus inputs on touch-only devices (`matchMedia('(pointer: coarse)')` without fine) until the user has interacted; desktop behavior unchanged.
- S4 (crossword): on phones the puzzle stays usable with the on-screen keyboard: moving between cells works by tapping cells and clues (already) and by the soft keyboard (typing a letter advances; Backspace on an empty cell goes back, handled via input/beforeinput, not keydown keyCode 229); the active cell scrolls into view above the keyboard (scrollIntoView block center / scroll-margin); cells keep at least ~32 px.
- S5 (word search): cells get `touch-action: manipulation` and the grid is at least 40 px per cell where it fits, otherwise the grid can scroll horizontally inside its container instead of shrinking under ~32 px.
- S6 (small buttons): word tiles in Review and SentenceBuilder (and similar `btn-sm md:btn-md` tiles) are at least 40 px tall on phones.
- S7 (hangman): the letter keyboard fits 360 px without crowding (e.g. grid-cols-6 below sm, 7 from sm) with targets ≥40 px.
- S8 (microphone): MAUI `MauiSpeechRecognizer.CheckAvailabilityAsync` reports missing microphone/speech permission before the user taps (so Speaking and SayIt show the notice up front), without prompting the permission dialog on page load.
- S9 (progress): the hover-only tooltip on the progress bars is removed (the value is already shown above each bar).
- S10 (menu): the sidebar drawer is at most 85vw wide on phones (w-72 elsewhere).
- S11 (cosmetic, included): karaoke box uses dvh instead of vh; the YouTube URL input in SongPage gets `inputmode="url" enterkeyhint="go"`; Dictionary search gets `inputmode="search" enterkeyhint="search"`; IrregularVerbs and VerbBattle inputs get `enterkeyhint`.

## Tasks
- T1 [S1-S11] All fixes, one worker, tests where logic is testable, browser check at 390 px. route: worker. worker: builds (Shared, Web.Client, Android) 0 warnings, 372 tests; parent re-measured 8 pages at 390 px (no overflow, hangman 44 px, tiles 40 px, grid cells 32 px). S2, S3, S4, S8 need a real Android device. commit: see git log (fix(mobile))

## Log
- L1: "analiza todos los modulos para que funcionen en celular"
- L2: Audit (explore mxfbaj2c-c-d28u + parent measurement of 29 routes at 390 px: no horizontal overflow anywhere). User chose "Importantes y medios (1 a 10)".
