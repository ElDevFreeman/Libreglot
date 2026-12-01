# Libreglot

> **Free knowledge for every language.** Conocimiento libre para todos los idiomas.

Libreglot es una app **libre y gratuita** para aprender idiomas: **dictado** con frases estilo series, **lecciones** de gramática, **minijuegos** y seguimiento de **progreso** (XP, niveles y rachas).
Una sola UI en Blazor que corre como **app nativa (.NET MAUI Blazor Hybrid)** y como **web (Blazor Server)**.

Hoy el contenido es para hispanohablantes que aprenden inglés; la meta es sumar más idiomas (español, francés, japonés…) con ayuda de la comunidad.

**Stack:** .NET 10 · .NET MAUI · Blazor · EF Core + SQLite · Tailwind CSS v4 · daisyUI 5 · Heroicons · Markdig · xUnit

## Funciones

- **Dictado:** escucha una frase (TTS, velocidad normal o lenta) y escribe lo que oyes; la corrección marca palabra por palabra.
- **Lecciones:** gramática explicada en español con ejemplos en inglés (Markdown).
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
- Temas: `cupcake` (claro, personalizado) y `dracula` (oscuro). Se cambian en `Styles/app.css`.
- Fuentes (Google Fonts): Outfit (texto), Space Grotesk (`font-display`), Exo 2 (`font-numeric`).

## Agregar contenido

| Qué | Dónde |
|-----|-------|
| Lección nueva | Crea `Infrastructure/Content/Lessons/{slug}.md` y regístrala en `EmbeddedLessonRepository.Catalog` |
| Frases de dictado | `InMemoryDictationRepository` |
| Oraciones (Sentence Builder) | `InMemorySentenceRepository` |
| Verbos irregulares | `InMemoryIrregularVerbRepository` |
| Vocabulario (Word Scramble, Memory Match) | `InMemoryVocabularyRepository` |

## Próximos pasos (roadmap)

- [x] Minijuegos: Sentence Builder y Memory Match
- [x] Persistencia con SQLite y EF Core (progreso, XP, rachas)
- [ ] Soporte multilenguaje: idioma que se aprende + idioma nativo (`LanguagePair`)
- [ ] Contenido en archivos por idioma (`content/en/`, `content/fr/`…) para que la comunidad contribuya sin tocar C#
- [ ] Repetición espaciada (SM-2 o FSRS) con las palabras que fallas
- [ ] Escenas de YouTube con subtítulos (IFrame API) para dictado con audio real
- [ ] Práctica de pronunciación con reconocimiento de voz

## Licencias

Libreglot es software libre y no tiene fines de lucro.

- **Código** (C#, Razor, CSS, JS): [GNU AGPL-3.0](LICENSE). Si modificas Libreglot y lo distribuyes o lo ofreces como servicio web, debes publicar tu código bajo la misma licencia.
- **Contenido educativo** (lecciones, frases, vocabulario, verbos): [CC BY-SA 4.0](LICENSE-CONTENT). Puedes copiarlo, traducirlo y adaptarlo dando crédito y compartiendo con la misma licencia.

¿Quieres ayudar? Lee [CONTRIBUTING.md](CONTRIBUTING.md).
