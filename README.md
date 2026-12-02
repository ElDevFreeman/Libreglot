# Libreglot

> **Free knowledge for every language.** Conocimiento libre para todos los idiomas.

Libreglot es una app **libre y gratuita** para aprender idiomas: **dictado** con frases estilo series, **lecciones** de gramática, **minijuegos** y seguimiento de **progreso** (XP, niveles y rachas).
Una sola UI en Blazor que corre como **app nativa (.NET MAUI Blazor Hybrid)** y como **web (Blazor Server)**.

Hoy el contenido es para hispanohablantes que aprenden inglés; la meta es sumar más idiomas (español, francés, japonés…) con ayuda de la comunidad.

**Stack:** .NET 10 · .NET MAUI · Blazor · EF Core + SQLite · Tailwind CSS v4 · daisyUI 5 · Heroicons · Markdig · xUnit

## Funciones

- **Dictado:** escucha una frase (TTS, velocidad normal o lenta) y escribe lo que oyes; la corrección marca palabra por palabra.
- **Lecciones:** gramática explicada en español con ejemplos en inglés (Markdown). El curso de inglés sigue una historia continua, "Maple Street": 40 unidades A1 en Monterrey y 40 unidades A2 en Portland, cada una con lección, dictado, vocabulario, oraciones y verbos irregulares.
- **Minijuegos:** Irregular Verbs, Word Scramble, Sentence Builder y Memory Match.
- **Progreso:** cada ronda se guarda en SQLite y suma XP, nivel y racha diaria.

## Arquitectura limpia

```
src/
├── Libreglot.Domain/          Entidades y reglas de negocio puras (sin dependencias)
├── Libreglot.Application/     Casos de uso, lógica de juegos, interfaces (puertos)
├── Libreglot.Infrastructure/  EF Core + SQLite, repositorios, lecciones Markdown
├── Libreglot.Shared/          UI Razor compartida (páginas, componentes, Tailwind)
├── Libreglot.Web/             Host web (Blazor Server)
└── Libreglot/                 Host MAUI (Android, iOS, Windows, macOS)
tests/
└── Libreglot.Application.Tests/
```

Dependencias (siempre apuntan hacia adentro):

```
Web / MAUI ──► Shared ──► Application ──► Domain
     └───────► Infrastructure ──┘
```

- La **UI (Shared)** solo conoce **Application**, nunca Infrastructure.
- Las funciones que cambian según la plataforma se definen como interfaces en Application
  (por ejemplo, `ISpeechService`) y cada host registra su propia implementación:
  - Web: `WebSpeechService` (Web Speech API del navegador)
  - MAUI: `MauiSpeechService` (TTS nativo)

## Requisitos

- .NET SDK 10 o superior, con el workload `maui`
- Node.js 20 o superior (para Tailwind)

## Cómo ejecutar

```bash
# Web
dotnet run --project src/Libreglot.Web

# App de escritorio en Windows
dotnet build src/Libreglot/Libreglot.csproj -f net10.0-windows10.0.19041.0 -t:Run

# Android (requiere emulador o dispositivo)
dotnet build src/Libreglot/Libreglot.csproj -f net10.0-android -t:Run

# Pruebas
dotnet test
```

## Base de datos (SQLite)

- Se crea sola al arrancar y aplica las migraciones pendientes (`InitializeDatabaseAsync`).
- Ubicación: web en `src/Libreglot.Web/App_Data/libreglot.db`; MAUI en `FileSystem.AppDataDirectory`.
- Nueva migración:

  ```bash
  dotnet tool restore
  dotnet ef migrations add NombreDeLaMigracion --project src/Libreglot.Infrastructure --output-dir Persistence/Sqlite/Migrations
  ```

## Tailwind + daisyUI

- El CSS de entrada está en `src/Libreglot.Shared/Styles/app.css` y se compila a `wwwroot/app.css`.
- **Se compila solo con cada `dotnet build`** (si no existe `node_modules`, primero corre `npm install`). Usa `-p:SkipTailwind=true` para omitirlo.
- Para el desarrollo con recarga en vivo:

  ```bash
  cd src/Libreglot.Shared
  npm run css:watch
  ```
  y en otra terminal: `dotnet watch --project src/Libreglot.Web -p:SkipTailwind=true`
- Temas: `winter` (claro) y `dracula` (oscuro). Se cambian en `Styles/app.css`.
- Fuentes (Google Fonts): Outfit (texto), Space Grotesk (`font-display`), Exo 2 (`font-numeric`).

## Agregar contenido

Todo el contenido está en archivos JSON y Markdown dentro de `src/Libreglot.Infrastructure/Content/`, sin tocar C#. Cada curso es una carpeta `{idioma que se aprende}-{idioma nativo}`:

```text
Content/
└── en-es/                  inglés para hispanohablantes
    ├── course.json         idiomas, título, saludo y voz (speechLocale)
    ├── lessons.json        lista de lecciones, en orden
    ├── lessons/{slug}.md   texto de cada lección
    ├── dictation.json      frases de dictado
    ├── sentences.json      oraciones (Sentence Builder)
    ├── vocabulary.json     vocabulario (Word Scramble, Memory Match)
    └── irregular-verbs.json
```

Para crear un curso nuevo (por ejemplo, portugués para hispanohablantes) copia `fr-es` como `pt-es`, edita `course.json` y traduce los archivos. El curso aparece solo en el menú. `dotnet test` comprueba que todos los archivos se puedan leer.

## Próximos pasos (roadmap)

- [x] Minijuegos: Sentence Builder y Memory Match
- [x] Persistencia con SQLite y EF Core (progreso, XP, rachas)
- [x] Soporte multilenguaje: cursos con idioma que se aprende + idioma nativo, progreso separado por curso
- [x] Contenido en archivos JSON/Markdown por curso (`Content/en-es/`…) para que la comunidad contribuya sin tocar C#
- [x] Audios pregenerados con voces libres distintas por personaje (Kokoro, Piper)
- [x] Palabras nuevas con imagen (OpenMoji y Mulberry Symbols): adivina, escucha y practica la que no sabes
- [x] Ejercicios al final de cada lección con el vocabulario de su unidad
- [x] Curso de francés A1 (40 unidades, historia «Rue des Tilleuls»)
- [x] Cuentas en la web (correo y contraseña, o Google): el progreso te sigue en cualquier navegador
- [x] Repaso inteligente (SM-2) con lo que fallas
- [x] Canciones: pega un enlace de YouTube o Spotify (o el nombre), escucha línea por línea y escribe la letra (elegir palabra, completar huecos o la línea entera); las palabras que fallas van al Repaso
- [ ] Traducir la interfaz al idioma nativo de cada curso (hoy está en español)
- [ ] Más cursos: francés A2+, portugués, japonés…
- [ ] Escenas de YouTube con subtítulos (IFrame API) para dictado con audio real
- [ ] Práctica de pronunciación con reconocimiento de voz

## Licencias

Libreglot es software libre y no tiene fines de lucro.

- **Código** (C#, Razor, CSS, JS): [GNU AGPL-3.0](LICENSE). Si modificas Libreglot y lo distribuyes o lo ofreces como servicio web, debes publicar tu código bajo la misma licencia.
- **Contenido educativo** (lecciones, frases, vocabulario, verbos): [CC BY-SA 4.0](LICENSE-CONTENT). Puedes copiarlo, traducirlo y adaptarlo dando crédito y compartiendo con la misma licencia.

Las ilustraciones son de [Flowbite Illustrations](https://flowbite.com/illustrations/) (MIT, © Themesberg), recoloreadas para usar los colores del tema. Están en `src/Libreglot.Shared/Illustrations/`.

Las imágenes de las palabras son emojis de [OpenMoji](https://openmoji.org/) (CC BY-SA 4.0), el proyecto de emojis libres de la HfG Schwäbisch Gmünd, y pictogramas de [Mulberry Symbols](https://mulberrysymbols.org/) (CC BY-SA 4.0, © Steve Lee) para acciones, partes del cuerpo y otras ideas que un emoji no muestra bien. Van incluidas en la app, en `src/Libreglot.Shared/wwwroot/img/words/`, para que funcione sin conexión.

Las letras sincronizadas de las canciones vienen de [LRCLIB](https://lrclib.net/), una base de datos libre de letras; los videos se reproducen desde YouTube con su reproductor oficial. Libreglot no guarda ni redistribuye las canciones: pertenecen a sus autores.

Los audios del dictado (`src/Libreglot.Shared/wwwroot/audio/`) se generan con voces libres y [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache-2.0):

- Inglés: [Kokoro-82M](https://github.com/hexgrad/kokoro) (Apache-2.0).
- Francés: voces [Piper](https://github.com/rhasspy/piper) entrenadas con datos libres: *siwis* ([SIWIS](https://datashare.is.ed.ac.uk/handle/10283/2353), CC BY 4.0), *upmc* jessica y pierre ([UPMC](https://github.com/marytts/upmc-pierre-data), CC BY-SA 4.0), *tom* y *tjiho* ([Tjiho](https://git.bksp.space/Tjiho/French-tts-model-piper), AGPL-3.0).

Cada personaje tiene su propia voz. Para regenerarlos, consulta [tools/generate-audio](tools/generate-audio/README.md). Si falta algún audio, la app usa la voz del sistema.

Otros créditos: iconos [Heroicons](https://heroicons.com/) (MIT), fuente [Space Grotesk](https://fonts.google.com/specimen/Space+Grotesk) (OFL), componentes de [daisyUI](https://daisyui.com/) (MIT) e interruptor de tema de [Uiverse.io](https://uiverse.io/Galahhad/strong-squid-82) por Galahhad (MIT).

¿Quieres ayudar? Lee [CONTRIBUTING.md](CONTRIBUTING.md).
