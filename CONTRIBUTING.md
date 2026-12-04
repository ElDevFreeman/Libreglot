# Cómo contribuir a Libreglot

¡Gracias por querer ayudar! Libreglot es libre y lo construye la comunidad. Hay dos formas principales de contribuir:

## Cómo se aceptan los cambios

Todas las contribuciones entran por **pull request** y las revisa y aprueba el responsable del proyecto
([@ElDevFreeman](https://github.com/ElDevFreeman)) antes de unirlas a `main`:

1. Haz un fork del repositorio y trabaja en una rama de tu fork.
2. Abre un pull request hacia `main` explicando qué cambia y por qué (la plantilla te guía).
3. Las pruebas automáticas de tu pull request corren cuando el responsable las autoriza.
4. Si hay comentarios, sube los cambios a la misma rama; cada cambio nuevo necesita una nueva aprobación.

Nadie puede subir cambios directamente a `main`. Si tienes una idea grande, abre primero un *issue* para comentarla.

## 1. Contenido (no necesitas saber programar mucho)

Lecciones, frases de dictado, oraciones, vocabulario y verbos irregulares.

- Todo está en `src/Libreglot.Content/Courses/{curso}/` (por ejemplo `en-es`): archivos JSON para frases, oraciones, vocabulario y verbos, y archivos Markdown para las lecciones. Ve la sección *Agregar contenido* del README.
- Para empezar un idioma nuevo, copia la carpeta `en-es` con el nombre del curso nuevo (`fr-es`, `en-pt`…) y traduce los archivos.
- Ejecuta `dotnet test`: una prueba revisa que los archivos JSON sean válidos y que cada lección tenga su archivo `.md`.
- Escribe las explicaciones en el idioma nativo del estudiante y los ejemplos en el idioma que se aprende.
- Revisa la ortografía y que las traducciones sean naturales, no literales.
- Indica un nivel CEFR realista (A1–C2).

Al contribuir contenido aceptas publicarlo bajo **CC BY-SA 4.0** (ver `LICENSE-CONTENT`). No copies textos de libros, cursos o sitios con copyright.

## 2. Código

1. Haz un fork y crea una rama: `git checkout -b feature/mi-cambio`.
2. Respeta la arquitectura limpia (ver README): la UI no referencia Infrastructure y la lógica va en Application o Domain.
3. Agrega pruebas en `tests/Libreglot.Application.Tests` para la lógica nueva.
4. Antes de abrir el pull request:

   ```bash
   dotnet build Libreglot.slnx
   dotnet test
   ```

   Las pruebas de la API y de la sincronización necesitan PostgreSQL: define `LIBREGLOT_TEST_POSTGRES`
   (por ejemplo `Host=localhost;Port=5432;Username=postgres`). Sin esa variable se saltan.

5. Si cambias el modelo de datos, crea la migración en **los dos** proveedores, SQLite y PostgreSQL (ver README).
   Si cambias lo que se sincroniza, actualiza también `LocalStore` (la web) y los contratos de `Application/Sync`.
6. Para probar la web como en producción, publícala (`dotnet publish src/Libreglot.Web.Client -c Release`) y sirve
   `wwwroot` con cualquier servidor estático: el service worker solo cachea en la versión publicada.

Al contribuir código aceptas publicarlo bajo **GNU AGPL-3.0** (ver `LICENSE`).

## Estilo

- Interfaz en el idioma nativo del estudiante; frases y ejemplos en el idioma que se aprende.
- Componentes visuales con daisyUI y Tailwind; iconos de Heroicons (`Blazor.Heroicons`).
- Mensajes de commit cortos y en imperativo: `Agrega juego de memoria`, `Corrige racha en zona horaria`.

## Reportar errores o proponer ideas

Abre un *issue* explicando qué esperabas, qué pasó y cómo reproducirlo (plataforma: web, Windows, Android…).
