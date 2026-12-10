# Libreglot

> **Free knowledge for every language.** Conocimiento libre para todos los idiomas.

Libreglot es una app **libre y gratuita** para aprender idiomas: **dictado** con frases estilo series, **lecciones** de gramática, **minijuegos** y seguimiento de **progreso** (XP, niveles y rachas).
Una sola UI en Blazor que corre como **app nativa (.NET MAUI Blazor Hybrid)** y como **web (Blazor WebAssembly)**. Las dos funcionan sin conexión y, con una cuenta, sincronizan el progreso entre dispositivos.

Hoy el contenido es para hispanohablantes que aprenden inglés; la meta es sumar más idiomas (español, francés, japonés…) con ayuda de la comunidad.

**Stack:** .NET 10 · .NET MAUI · Blazor · EF Core (SQLite en el dispositivo, PostgreSQL en el servidor) · ASP.NET Identity · Tailwind CSS v4 · daisyUI 5 · Heroicons · Markdig · xUnit

## Funciones

- **Dictado:** escucha una frase (audio grabado o voz del sistema, velocidad normal o lenta) y escríbela palabra por palabra guiándote por sus iniciales (la puntuación es opcional); la corrección marca cada palabra y muestra cómo se forma la oración (sujeto, verbo, frase preposicional…) con la pronunciación (IPA) y la categoría de cada palabra. Se hace entera con el teclado, y en el celular con botones táctiles.
- **Lecciones:** gramática explicada en español con ejemplos en inglés (Markdown). El curso de inglés sigue una historia continua, "Maple Street": 40 unidades A1 en Monterrey y 40 unidades A2 en Portland; luego 80 unidades B1 con dos historias nuevas, "Lakeshore" (Chicago) y "Harbourside" (Bristol), cada una con lección, dictado, vocabulario, oraciones y verbos irregulares.
- **Diccionario:** busca palabras del curso (sin conexión) por término o traducción, con oraciones de ejemplo; en inglés también consulta en línea definiciones, categoría gramatical y fonética ([Free Dictionary API](https://dictionaryapi.dev)), traduce al momento con traductores gratuitos en cadena (MyMemory hasta ~5.000 caracteres por día, luego Google sin clave, Apertium y, si lo configurás en `LibreTranslate:Url`/`LibreTranslate:Key`, LibreTranslate) y guarda tus palabras favoritas.
- **Minijuegos:** Irregular Verbs, Word Scramble, Sentence Builder y Memory Match.
- **Progreso:** cada ronda se guarda en el dispositivo y suma XP, nivel y racha diaria. Con una cuenta se sincroniza con el servidor.

## Arquitectura

```
src/
├── Libreglot.Domain/                  Entidades y reglas de negocio puras (sin dependencias)
├── Libreglot.Application/             Casos de uso, juegos, interfaces (puertos), cliente de la API y sincronización
├── Libreglot.Content/                 Cursos (JSON + Markdown) y los repositorios que los leen; también corre en el navegador
├── Libreglot.Infrastructure/          EF Core + SQLite (apps), servicios de música; lleva los cursos incrustados
├── Libreglot.Infrastructure.Postgres/ Proveedor PostgreSQL y sus migraciones (servidor)
├── Libreglot.Api/                     Servidor: cuentas, sincronización y búsqueda de canciones
├── Libreglot.Shared/                  UI Razor compartida (páginas, componentes, Tailwind)
├── Libreglot.Web.Client/              Web (Blazor WebAssembly, archivos estáticos)
└── Libreglot/                         App MAUI (Android, iOS, Windows, macOS)
tests/
└── Libreglot.Application.Tests/
```

```
 Web (WASM, hosting estático)      App MAUI (SQLite local)
 progreso en IndexedDB                     │
            └──────── HTTPS ───────┬───────┘
                                   ▼
                    Libreglot.Api (ASP.NET Core)
                                   │
                    Supabase PostgreSQL ──► copia nocturna (GitHub Actions)
```

- La **UI (Shared)** solo conoce **Application**, nunca Infrastructure.
- Las funciones que cambian según la plataforma se definen como interfaces en Application
  (por ejemplo, `ISpeechService`) y cada host registra su propia implementación:
  - Web: `WebSpeechService` (Web Speech API del navegador)
  - MAUI: `MauiSpeechService` (TTS nativo)
- **Sin conexión primero:** el progreso siempre se guarda en el dispositivo (SQLite en la app, IndexedDB en la web) y se
  sube cuando hay conexión. Las rondas solo se agregan; repasos, canciones y preferencias usan "gana el último cambio".
  Sin cuenta todo funciona igual; al iniciar sesión, el progreso del invitado pasa a la cuenta.
- **La web** descarga los cursos como archivos sueltos (`content/…`): abre en cuanto llega lo que pide la primera
  página y baja el resto en segundo plano. El service worker los guarda para usarla sin conexión.

## Requisitos

- .NET SDK 10 o superior, con el workload `maui` (solo para la app)
- Node.js 20 o superior (para Tailwind)
- PostgreSQL 17 (solo para ejecutar la API en local; las pruebas de la API se saltan sin él)

## Cómo ejecutar

```bash
# API (necesita una base PostgreSQL; ver src/Libreglot.Api/appsettings.Development.json). En Debug en Windows arranca sola
# la de %LOCALAPPDATA%\pgsql-17 (tools/start-postgres.ps1); la contraseña va en los secretos de usuario:
#   dotnet user-secrets set ConnectionStrings:Libreglot "Host=localhost;Port=54329;Username=postgres;Password=...;Database=libreglot" --project src/Libreglot.Api
dotnet run --project src/Libreglot.Api --launch-profile https

# Web (usa la API de https://localhost:7300/, ver wwwroot/appsettings.Development.json)
dotnet run --project src/Libreglot.Web.Client

# App de escritorio en Windows (en Debug usa la API de http://localhost:5300/)
dotnet build src/Libreglot/Libreglot.csproj -f net10.0-windows10.0.19041.0 -t:Run

# Android (requiere emulador o dispositivo)
dotnet build src/Libreglot/Libreglot.csproj -f net10.0-android -t:Run

# Pruebas (las de la API usan PostgreSQL si defines LIBREGLOT_TEST_POSTGRES)
LIBREGLOT_TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres" dotnet test
```

Sin API, la web y la app funcionan igual pero sin cuentas: el progreso se queda en el dispositivo.

## Bases de datos

- **App (SQLite):** en `FileSystem.AppDataDirectory`. Se crea sola y aplica las migraciones al arrancar.
- **Servidor (PostgreSQL):** dos esquemas, `libreglot` (progreso) y `accounts` (usuarios de Identity y claves de
  DataProtection). La API aplica las migraciones al arrancar.
- Nuevas migraciones (una por proveedor):

  ```bash
  dotnet tool restore
  dotnet ef migrations add Nombre --project src/Libreglot.Infrastructure --context AppDbContext --output-dir Persistence/Sqlite/Migrations
  dotnet ef migrations add Nombre --project src/Libreglot.Infrastructure.Postgres --output-dir Migrations
  # Cuentas
  dotnet ef migrations add Nombre --project src/Libreglot.Api --context AccountDbContext --output-dir Accounts/Migrations
  ```

## Publicar

### 1. Base de datos (Supabase)

1. Crea un proyecto en [Supabase](https://supabase.com/). Solo se usa su PostgreSQL.
2. En **Connect → Session pooler** copia la cadena de conexión (puerto 5432; el *transaction pooler* no sirve para
   las migraciones).
3. Copias de seguridad: el flujo `.github/workflows/database-backup.yml` hace un `pg_dump` cifrado cada noche.
   Define los secretos del repositorio `SUPABASE_DB_URL` (la URI del session pooler) y `BACKUP_PASSPHRASE`.

### 2. API (Render, Fly.io, Azure App Service…)

El `Dockerfile` de la raíz construye la API; escucha en el puerto 8080. Variables de entorno:

| Variable | Valor |
| --- | --- |
| `ConnectionStrings__Libreglot` | `Host=aws-0-<región>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<proyecto>;Password=…;SSL Mode=Require` |
| `Clients__Origins__0` | Dirección de la web, por ejemplo `https://libreglot.pages.dev` (agrega `__1`, `__2`… para más) |
| `Authentication__Google__ClientId` / `Authentication__Google__ClientSecret` | Opcional, para entrar con Google |

Para Google crea en Google Cloud un cliente OAuth de tipo *Aplicación web* con
`https://<dirección de la API>/signin-google` como URI de redirección autorizada. La app nativa vuelve con
`libreglot://auth` (y en Windows con `http://127.0.0.1:<puerto>`); no hace falta registrarlas en Google.

Comprueba que responde en `https://<dirección de la API>/health`.

### 3. Web (Cloudflare Pages, Netlify, GitHub Pages…)

```bash
dotnet publish src/Libreglot.Web.Client -c Release -o out
```

Sube `out/wwwroot`. Antes, pon la dirección de la API en `out/wwwroot/appsettings.json` (`{ "Api": "https://…/" }`)
y borra `appsettings.json.br`/`.gz` para que el servidor no sirva la versión vieja. El archivo `_redirects` hace que
cualquier ruta abra `index.html` (Cloudflare Pages y Netlify lo leen).

El flujo `.github/workflows/web.yml` hace todo esto en cada push a `main`: define la variable `LIBREGLOT_API_URL` y,
para subirla a Cloudflare Pages, los secretos `CLOUDFLARE_API_TOKEN` y `CLOUDFLARE_ACCOUNT_ID`. Si no, descarga el
artefacto `web` y súbelo donde quieras.

### 4. App

La dirección de la API se fija al compilar:

```bash
dotnet publish src/Libreglot/Libreglot.csproj -f net10.0-android -c Release -p:LibreglotApiUrl=https://<dirección de la API>/
```

Sin `LibreglotApiUrl` la app funciona solo en el dispositivo.

El flujo `.github/workflows/android.yml` compila y firma el APK en cada push a `main` y lo publica en GitHub Releases
como `Libreglot.apk`; el enlace "Descargar la app" de la web apunta a la última versión. Necesita los secretos
`ANDROID_KEYSTORE_BASE64` y `ANDROID_KEYSTORE_PASSWORD` (y, opcional, la variable `LIBREGLOT_API_URL`). Usa siempre la
misma clave: Android solo actualiza una app firmada con la clave con la que se instaló.

## Tailwind + daisyUI

- El CSS de entrada está en `src/Libreglot.Shared/Styles/app.css` y se compila a `wwwroot/app.css`.
- **Se compila solo con cada `dotnet build`** (si no existe `node_modules`, primero corre `npm install`). Usa `-p:SkipTailwind=true` para omitirlo.
- Para el desarrollo con recarga en vivo:

  ```bash
  cd src/Libreglot.Shared
  npm run css:watch
  ```
  y en otra terminal: `dotnet watch --project src/Libreglot.Web.Client -p:SkipTailwind=true`
- Temas: `winter` (claro) y `dracula` (oscuro). Se cambian en `Styles/app.css`.
- Fuentes (de Google Fonts, servidas desde la propia app en `src/Libreglot.Shared/wwwroot/fonts/`, sin conectar con Google): Outfit (texto), Space Grotesk (`font-display`), Exo 2 (`font-numeric`).

## Agregar contenido

Todo el contenido está en archivos JSON y Markdown dentro de `src/Libreglot.Content/Courses/`, sin tocar C#. Cada curso es una carpeta `{idioma que se aprende}-{idioma nativo}`:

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
- [x] Cuentas (correo y contraseña, o Google): el progreso se sincroniza entre la web y la app, y ambas funcionan sin conexión
- [x] Repaso inteligente (SM-2) con lo que fallas
- [x] Canciones: pega un enlace de YouTube o Spotify (o el nombre), escucha línea por línea y escribe la letra (elegir palabra, completar huecos o la línea entera); las palabras que fallas van al Repaso
- [ ] Traducir la interfaz al idioma nativo de cada curso (hoy está en español)
- [ ] Más cursos: francés A2+, portugués, japonés…
- [ ] Escenas de YouTube con subtítulos (IFrame API) para dictado con audio real
- [ ] Práctica de pronunciación con reconocimiento de voz
- [ ] Música solo con APIs oficiales (YouTube Data API, sin scraping):
  - [ ] El código no lleva ninguna clave: cada instalación usa las suyas en variables de entorno (la instancia oficial las suyas; quien la aloje por su cuenta, las suyas)
  - [ ] Sin clave, la app sigue funcionando: el catálogo de canciones, LRCLIB y pegar un enlace de YouTube van igual; solo se pierde la búsqueda automática de videos
  - [ ] La app de Android nunca habla directamente con YouTube ni con Spotify: todo pasa por el servidor, que guarda la clave y la caché

## Licencias

Libreglot es software libre y no tiene fines de lucro. Copyright © 2026 [Cristopher Freeman](https://github.com/ElDevFreeman) ([freemanc.dev@gmail.com](mailto:freemanc.dev@gmail.com)). Ver [NOTICE](NOTICE).

- **Código** (C#, Razor, CSS, JS): [GNU AGPL-3.0](LICENSE). Si modificas Libreglot y lo distribuyes o lo ofreces como servicio web, debes publicar tu código bajo la misma licencia.
- **Contenido educativo** (lecciones, frases, vocabulario, verbos): [CC BY-SA 4.0](LICENSE-CONTENT). Puedes copiarlo, traducirlo y adaptarlo dando crédito y compartiendo con la misma licencia.
- **Nombre y logo**: «Libreglot» y su logo identifican el proyecto original de Cristopher Freeman y no están incluidos en esas licencias. Las versiones modificadas que se distribuyan o se ofrezcan como servicio deben usar otro nombre y otro logo, y no dar a entender que son el proyecto original. Decir que tu proyecto está basado en Libreglot sí está permitido.

Las ilustraciones son de [Flowbite Illustrations](https://flowbite.com/illustrations/) (MIT, © Themesberg), recoloreadas para usar los colores del tema. Están en `src/Libreglot.Shared/Illustrations/`.

Las imágenes de las palabras son emojis de [OpenMoji](https://openmoji.org/) (CC BY-SA 4.0), el proyecto de emojis libres de la HfG Schwäbisch Gmünd, y pictogramas de [Mulberry Symbols](https://mulberrysymbols.org/) (CC BY-SA 4.0, © Steve Lee) para acciones, partes del cuerpo y otras ideas que un emoji no muestra bien. Van incluidas en la app, en `src/Libreglot.Shared/wwwroot/img/words/`, para que funcione sin conexión.

Algunas frases del curso de inglés vienen de [Tatoeba](https://tatoeba.org/) (CC BY 2.0 FR). Sus autores y los enlaces a cada frase están en [src/Libreglot.Content/Courses/en-es/CREDITS.md](src/Libreglot.Content/Courses/en-es/CREDITS.md).

Las letras sincronizadas de las canciones vienen de [LRCLIB](https://lrclib.net/), una base de datos libre de letras; los videos se reproducen desde YouTube con su reproductor oficial. Las canciones pertenecen a sus autores. Libreglot no las redistribuye: la letra se descarga de LRCLIB y se guarda solo en tu dispositivo, para practicar sin conexión. El servidor (y sus copias de seguridad) solo guarda el número de la letra en LRCLIB, el título, el artista, el video y tu progreso; otro dispositivo vuelve a descargar la letra de LRCLIB.

Si eres titular de derechos de alguna canción o contenido y quieres que lo retiremos, escribe a [freemanc.dev@gmail.com](mailto:freemanc.dev@gmail.com?subject=Derechos%20de%20autor). La app incluye la [política de privacidad](src/Libreglot.Shared/Pages/Legal/PrivacyPage.razor) (`/privacy`) y los [términos de uso](src/Libreglot.Shared/Pages/Legal/TermsPage.razor) (`/terms`).

Los audios del dictado (`src/Libreglot.Shared/wwwroot/audio/`) se generan con voces libres y [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache-2.0):

- Inglés: [Kokoro-82M](https://github.com/hexgrad/kokoro) (Apache-2.0).
- Francés: voces [Piper](https://github.com/rhasspy/piper) entrenadas con datos libres: *siwis* ([SIWIS](https://datashare.is.ed.ac.uk/handle/10283/2353), CC BY 4.0), *upmc* jessica y pierre ([UPMC](https://github.com/marytts/upmc-pierre-data), CC BY-SA 4.0), *tom* y *tjiho* ([Tjiho](https://git.bksp.space/Tjiho/French-tts-model-piper), AGPL-3.0).

Cada personaje tiene su propia voz. Para regenerarlos, consulta [tools/generate-audio](tools/generate-audio/README.md). Si falta algún audio, la app usa la voz del sistema.

Otros créditos: iconos [Heroicons](https://heroicons.com/) (MIT) y [Lucide](https://lucide.dev/) (ISC), fuentes Space Grotesk, Outfit, Exo 2, Noto Sans, Noto Sans JP y Vazirmatn (SIL OFL 1.1, de [Google Fonts](https://fonts.google.com/)), componentes de [daisyUI](https://daisyui.com/) (MIT) e interruptor de tema de [Uiverse.io](https://uiverse.io/Galahhad/strong-squid-82) por Galahhad (MIT).

¿Quieres ayudar? Lee [CONTRIBUTING.md](CONTRIBUTING.md).
