# UNLaM Study - Backend

API REST para la plataforma de estudio de **Ingeniería en Informática (UNLaM)**.
Construida con **.NET 10**, **PostgreSQL + EF Core**, arquitectura por capas y **TDD**.

La autenticación usa un **código OTP de 6 dígitos enviado al correo institucional**. Se pide al registrarse y, después, solo cuando pasó la ventana de confianza configurada (30 días por defecto) desde la última verificación.
La sesión se transporta en una cookie `HttpOnly` (`unlam_session`), no en `localStorage`, y las
peticiones mutables requieren el header `X-CSRF-Token`.

## Arquitectura

```
UnlamStudy.Domain          -> Entidades, enums y reglas de negocio (sin dependencias)
UnlamStudy.Application     -> DTOs, abstracciones, casos de uso y settings
UnlamStudy.Infrastructure  -> EF Core + PostgreSQL, repositorios, BCrypt, JWT, OTP y email
UnlamStudy.Api             -> Controladores REST, Swagger, middlewares y cookie de sesión
*.Tests                    -> xUnit + FluentAssertions + Moq
```

Dependencias: `Api -> Application + Infrastructure`, `Infrastructure -> Application -> Domain`.

## Requisitos

- .NET SDK 10
- PostgreSQL 15+
- (Opcional) una base de datos `unlamstudy`

## Configuración

`appsettings.json` **no contiene secretos**: en producción la API falla al arrancar si faltan las
variables obligatorias. `appsettings.Development.json` solo trae valores no sensibles; los
secretos locales (JWT y OTP) se guardan con **Secret Manager de .NET** (`dotnet user-secrets`),
fuera del repositorio.

Variables principales (en Render se cargan como *Environment Variables*):

| Variable | Obligatoria | Descripción |
| --- | --- | --- |
| `ConnectionStrings__DefaultConnection` | Sí | Cadena de PostgreSQL. En Render usá la **Internal Database URL**. |
| `Jwt__Key` | Sí | Clave de firma del JWT, mínimo 32 caracteres. |
| `Jwt__Issuer` / `Jwt__Audience` | Sí | `UnlamStudy.Api` / `UnlamStudy.Client`. |
| `Jwt__ExpiryMinutes` | No | Duración de la sesión. Por defecto `60`. |
| `Otp__HmacKey` | Sí | Clave HMAC para hashear los códigos, mínimo 32 caracteres. Distinta de `Jwt__Key`. |
| `Otp__CodeLifetimeMinutes` | No | Vigencia del código. Por defecto `10`. |
| `Otp__MaxAttempts` | No | Intentos por código. Por defecto `5`. |
| `Otp__ResendCooldownSeconds` | No | Espera para reenviar. Por defecto `60`. |
| `Otp__LoginVerificationIntervalDays` | No | Días que se recuerda la última verificación por correo antes de volver a pedir un código. Por defecto `30`; `0` pide siempre. |
| `Email__Provider` | Sí | `Smtp` en producción; `Logging` solo en Development. |
| `Email__FromAddress` | Sí (SMTP) | Remitente verificado en Brevo. |
| `Email__FromName` | No | Nombre visible. Por defecto `UNLaM Study`. |
| `Email__Smtp__Host` | Sí (SMTP) | `smtp-relay.brevo.com` para Brevo. |
| `Email__Smtp__Port` | No | `587`. |
| `Email__Smtp__UserName` / `Email__Smtp__Password` | Sí (SMTP) | Credenciales SMTP de Brevo (la clave SMTP, no la contraseña de la cuenta). |
| `Email__Smtp__EnableSsl` | No | `true`. |
| `Auth__Cookie__Secure` | Sí en prod | `true` en producción. |
| `Auth__Cookie__SameSite` | Sí en prod | `None` cuando frontend y API están en dominios distintos. |
| `Cors__AllowedOrigins__0` | Sí en prod | URL exacta del frontend, por ejemplo `https://unlam-study.vercel.app`. |
| `Database__MigrateOnStartup` | No | `true` para aplicar migraciones al arrancar en Render. |
| `Seed__Moderator__Email` / `Seed__Moderator__Password` | No | Crea una cuenta moderadora inicial. **No promueve cuentas existentes.** |
| `Seed__DemoContent` | No | Carga el contenido de demostración. Por defecto `true` en Development y `false` en Production. |
| `ForwardedHeaders__KnownProxies` | Recomendada en prod | IPs de proxies confiables separadas por `,` o `;` (o índices `ForwardedHeaders__KnownProxies__0`, `__1`, ...). Reemplaza los proxies por defecto de ASP.NET Core. |
| `ForwardedHeaders__KnownIPNetworks` | Recomendada en prod | Rangos CIDR confiables separados por `,` o `;` (o índices). No se admite prefijo `/0`. Reemplaza las redes por defecto. |
| `Limits__MaxRequestBodyBytes` | No | Límite global de body; mínimo 64 KiB, por defecto 4 MiB. |

En `Production`, si no se configura `ForwardedHeaders__KnownProxies` ni `ForwardedHeaders__KnownIPNetworks`, la API usa un fallback permisivo (confía en el proxy inmediato y registra un warning al arrancar) para no romper el login ni el rate limiting por IP en Render. Lo recomendable es configurar las IPs o rangos reales del proxy. En todos los casos se mantiene `ForwardLimit = 1` y solo se procesan `X-Forwarded-For` y `X-Forwarded-Proto`.

Para generar secretos:

```bash
openssl rand -base64 48
```

o en PowerShell (compatible con Windows PowerShell 5.1 y PowerShell 7):

```powershell
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$bytes = New-Object byte[] 48
$rng.GetBytes($bytes)
[Convert]::ToBase64String($bytes)
```

En local, guardá las claves con Secret Manager (se almacenan en el perfil del usuario, fuera del
repositorio y nunca se publican). Generá un valor distinto con el comando anterior para cada una:

```powershell
cd backend
dotnet user-secrets set "Jwt:Key" "<valor-aleatorio>" --project UnlamStudy.Api
dotnet user-secrets set "Otp:HmacKey" "<otro-valor-aleatorio>" --project UnlamStudy.Api
```

La cadena de conexión local puede guardarse en `backend/UnlamStudy.Api/appsettings.Local.json`
(ignorado por Git y excluido del publish), o definirse con la variable de entorno
`ConnectionStrings__DefaultConnection`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=unlamstudy;Username=postgres;Password=TU_PASSWORD_LOCAL"
  }
}
```

Las claves deben tener al menos 32 caracteres, ser aleatorias y distintas entre sí. No uses
valores de plantilla en producción ni incluyas secretos en el repositorio o en una exportación
limpia. La fábrica de diseño de EF Core lee la cadena desde `appsettings.Local.json` o desde
`ConnectionStrings__DefaultConnection`, así que `dotnet ef database update` funciona sin
exportarla manualmente.

## Base de datos (migraciones)

La herramienta `dotnet-ef` está declarada como herramienta local (`.config/dotnet-tools.json`).
La migración `AddEmailOtpAuthentication` crea `AuthChallenges`, `OtpRequestLogs` y agrega
`Users.EmailVerifiedAt`.

```bash
# Restaurar la herramienta local
dotnet tool restore

# Aplicar las migraciones
dotnet ef database update --project UnlamStudy.Infrastructure --startup-project UnlamStudy.Infrastructure

# Crear una nueva migración
dotnet ef migrations add <Nombre> --project UnlamStudy.Infrastructure --startup-project UnlamStudy.Infrastructure --output-dir Persistence/Migrations
```

En Render podés activar `Database__MigrateOnStartup=true` para que la API aplique las
migraciones al arrancar. En local se recomienda ejecutar `dotnet ef database update`.

> Al iniciar, la API ejecuta de forma idempotente (por `Code`) la carga del plan completo de
> Ingeniería en Informática (**63 materias de 1.º a 5.º año**, carrera 201 - Plan 2023-1 vigente:
> 14 de 1.º año y 49 de 2.º a 5.º año, incluyendo Inglés II–IV, Computación II, Taller de
> Integración, Práctica Profesional Supervisada, Electivas I–III y Proyecto Final de Carrera).
> Si la base no está disponible, la API igualmente arranca.
>
> Solo las materias de 1.º año incluyen unidades temáticas iniciales y se sincronizan contra la
> base al iniciar (`03624`, `03625`, `03627`, `03632` y `00901` salen del cronograma real de
> cátedra, 2.º cuatrimestre 2026). Las materias de 2.º a 5.º año se cargan sin unidades iniciales
> y **no** se sobreescriben al arrancar, para que la comunidad pueda cargarlas mediante propuestas
> de unidades.
>
> El **usuario moderador** es opcional: se crea solo si configurás
> `Seed__Moderator__Email` y `Seed__Moderator__Password`. No se promueve automáticamente
> una cuenta existente; un cambio de rol debe ser una acción administrativa explícita.
>
> El **contenido de demostración** (examen de Inglés, guías de Introducción a los Proyectos
> y práctica de Álgebra) se carga por defecto en `Development`; en Production está desactivado.
> Para incluirlo en una demo desplegada, configurá `Seed__DemoContent=true` junto con un
> usuario moderador en `Seed__Moderator__Email` / `Seed__Moderator__Password`; sin moderador
> solo se cargan las materias y sus unidades.

## Ejecutar

```bash
dotnet run --project UnlamStudy.Api
```

- API: `http://localhost:5074`
- Swagger UI: `http://localhost:5074/swagger`
- Health checks: `/health` y `/health/live`

Por defecto, en desarrollo el proveedor de correo es `Logging`: el código OTP se imprime en la
consola de la API con nivel `Warning`, sin enviar correos reales. Para envío real en local,
configurá `appsettings.Local.json` con `Email:Provider=Smtp` y las credenciales de Brevo; ese
archivo se carga después de `appsettings.Development.json` y está ignorado por Git. Para probar
el flujo completo:

1. `POST /api/auth/register` con un email `@alumno.unlam.edu.ar`.
2. Copiar el `challengeId` y el código que llega por mail (o el que aparece en el log si usás `Logging`).
3. `POST /api/auth/register/verify` con `{ "challengeId": "...", "code": "123456" }`.
4. La API responde con `{ user, csrfToken }` y setea la cookie `unlam_session`.

Para Swagger podés copiar el valor de la cookie `unlam_session` y usarlo como
`Bearer <valor>` en **Authorize**. El flujo normal del frontend usa la cookie. En peticiones
protegidas por cookie, los métodos `POST`, `PUT`, `PATCH` y `DELETE` requieren `X-CSRF-Token`.

## Tests

```bash
dotnet test
```

Estado actual: **566 tests** (Domain 257 · Application 196 · Api 113), todos pasando.

## Autenticación

| Método | Ruta | Auth | Descripción |
| --- | --- | --- | --- |
| POST | `/api/auth/register` | Anónimo | Valida datos y envía un código de registro (202) |
| POST | `/api/auth/register/verify` | Anónimo | Verifica el código, crea la cuenta y setea la cookie |
| POST | `/api/auth/login` | Anónimo | Valida email/contraseña. Abre sesión (200) si la última verificación es reciente; si no, envía un código (202) |
| POST | `/api/auth/login/verify` | Anónimo | Verifica el código y setea la cookie |
| POST | `/api/auth/otp/resend` | Anónimo | Reenvía el código de un desafío vigente (cooldown 60 s) |
| GET | `/api/auth/session` | Cookie | Devuelve `{ user, csrfToken }` |
| POST | `/api/auth/logout` | Cookie + CSRF | Elimina la cookie de sesión |

Reglas:

- Solo se aceptan emails `@alumno.unlam.edu.ar` (no `@unlam.edu.ar`).
- Código de 6 dígitos, vigencia 10 minutos, máximo 5 intentos y reenvío cada 60 segundos.
- Se pide un nuevo código cuando pasó `Otp:LoginVerificationIntervalDays` desde la última verificación (30 días por defecto).
- Límites adicionales por email e IP para evitar abuso del envío de correos.
- El código se guarda hasheado con HMAC-SHA256; nunca se persiste en claro.
- Contraseñas: mínimo 10 caracteres y máximo 72 bytes (límite de BCrypt).
- La sesión es una cookie `HttpOnly`; el JWT nunca se devuelve en el cuerpo.
- El claim `csrf` viaja dentro del JWT y el frontend lo envía como `X-CSRF-Token`.

## Endpoints

| Método | Ruta | Auth | Descripción |
| --- | --- | --- | --- |
| GET | `/api/subjects/all` | Anónimo | Todas las materias del plan; con sesión agrega `isMine`, `isApproved` y `grade` |
| GET | `/api/subjects?year=1` | Anónimo | Materias del año indicado; con sesión agrega `isMine`, `isApproved` y `grade` |
| GET | `/api/subjects/{id}/units` | Anónimo | Unidades de una materia |
| POST | `/api/subjects/{id}/mine` | Cookie + CSRF | Agrega la materia a "Mis materias" (idempotente; falla si ya está aprobada) |
| DELETE | `/api/subjects/{id}/mine` | Cookie + CSRF | Quita la materia de "Mis materias" (falla si está aprobada) |
| PUT | `/api/subjects/{id}/approval` | Cookie + CSRF | Marca la materia como aprobada o edita su nota entera opcional (4–10); `grade: null` deja la materia sin nota |
| DELETE | `/api/subjects/{id}/approval` | Cookie + CSRF | Quita la aprobación; la materia queda libre y no pasa a "Mis materias" |
| POST | `/api/resources` | Cookie + CSRF | Crea un recurso (link) en estado `Pending` |
| POST | `/api/resources/notes` | Cookie + CSRF | Crea un apunte Markdown en estado `Pending` |
| GET | `/api/resources/unit/{unitId}` | Anónimo | Recursos y apuntes `Approved` de una unidad |
| GET | `/api/resources/{id}` | Anónimo | Apunte aprobado con su contenido Markdown |
| POST | `/api/resources/{id}/proposals` | Cookie + CSRF | Propone una edición sobre un apunte aprobado |
| GET | `/api/moderation/pending-resources` | Moderator/Admin | Recursos pendientes |
| PATCH | `/api/moderation/resources/{id}/approve` | Moderator/Admin | Aprueba y otorga +10 de reputación |
| PATCH | `/api/moderation/resources/{id}/reject` | Moderator/Admin | Rechaza un recurso |
| GET | `/api/moderation/pending-note-proposals` | Moderator/Admin | Propuestas de edición pendientes |
| PATCH | `/api/moderation/note-proposals/{id}/approve` | Moderator/Admin | Aplica la propuesta y otorga +5 de reputación |
| PATCH | `/api/moderation/note-proposals/{id}/reject` | Moderator/Admin | Rechaza la propuesta con un motivo opcional |
| POST | `/api/exams` | Cookie + CSRF | Importa un examen desde JSON en estado `Pending` |
| GET | `/api/exams/subject/{subjectId}` | Anónimo | Exámenes `Approved` de una materia |
| GET | `/api/exams/{id}` | Anónimo | Detalle de un examen aprobado (para rendirlo) |
| POST | `/api/exams/grade` | Anónimo | Corrige respuestas y devuelve la nota |
| GET | `/api/moderation/pending-exams` | Moderator/Admin | Exámenes pendientes |
| PATCH | `/api/moderation/exams/{id}/approve` | Moderator/Admin | Aprueba y otorga +10 de reputación |
| PATCH | `/api/moderation/exams/{id}/reject` | Moderator/Admin | Rechaza un examen |
| POST | `/api/guides` | Cookie + CSRF | Importa una guía desde JSON; queda `Pending` para revisión |
| PUT | `/api/guides/{id}` | Moderator/Admin | Reemplaza el contenido de una guía |
| GET | `/api/guides/subject/{subjectId}` | Anónimo | Guías `Approved` de una materia |
| GET | `/api/guides/{id}` | Anónimo | Detalle de una guía (las no aprobadas solo Moderator/Admin) |
| GET | `/api/guides/{id}/source` | Moderator/Admin | JSON canónico de la guía para editar |
| POST | `/api/guides/{id}/check` | Anónimo | Corrige una respuesta y devuelve la correcta + explicación |
| GET | `/api/moderation/pending-guides` | Moderator/Admin | Guías pendientes |
| PATCH | `/api/moderation/guides/{id}/approve` | Moderator/Admin | Aprueba y otorga +10 de reputación |
| PATCH | `/api/moderation/guides/{id}/reject` | Moderator/Admin | Rechaza una guía |

## Reglas de negocio implementadas

- El **email debe pertenecer a `@alumno.unlam.edu.ar`**; caso contrario se lanza `DomainException`.
- Las contraseñas se hashean con **BCrypt.Net-Next**.
- Los recursos y apuntes se crean en estado `Pending`.
- Al **aprobar** un recurso o apunte, su autor recibe **+10 puntos de reputación** (una sola vez).
- El JWT incluye los claims `UserId`, `Email`, `Role` y `csrf`.

### Apuntes colaborativos (Markdown)

- El apunte se guarda como **Markdown crudo** (`Content`) con `Version`, `UpdatedAt` y
  `LastEditorId`; el tipo `ResourceType.Note` lo distingue de los links heredados.
- Validación de contenido: título 5–150 caracteres, contenido 50–30.000, resumen de cambio 300 y
  motivo de rechazo 500. Se rechazan etiquetas HTML peligrosas, manejadores `on*`, `javascript:`,
  `vbscript:` y `data:` ejecutables, además de caracteres de control.
- El frontend renderiza con `react-markdown` + `remark-gfm` + `remark-math` + `rehype-katex`,
  **sin HTML crudo** (`skipHtml`) y solo permite enlaces `http/https`; las imágenes no se muestran.
- Una **edición** se propone sobre un apunte aprobado y queda `Pending`; el apunte publicado no
  cambia hasta que un moderador la aprueba (+5 de reputación al editor).
- Cada usuario puede tener **una sola propuesta pendiente por apunte**. Las propuestas sin cambios
  reales se rechazan y un moderador **no puede aprobar su propia propuesta**.
- La propuesta guarda la `BaseVersion` del apunte. Si el apunte cambió antes de aprobarla, la API
  responde **409 Conflict** para evitar pisar ediciones; `Version` es un token de concurrencia.
- Los límites de abuso se detallan en [Límites de abuso y tamaño de entrada](#límites-de-abuso-y-tamaño-de-entrada).
- `GET /api/resources/{id}` solo devuelve apuntes aprobados; las propuestas y los apuntes
  pendientes quedan reservados a la moderación. Migración: `AddCollaborativeNotes`.

### Exámenes (parciales)

- El contenido del examen viaja como **JSON**; el importador es **tolerante** (acepta alias y
  variantes de formato) y devuelve un mensaje de error claro si no puede interpretarlo.
- Se guarda el **JSON canónico** del examen en una columna `jsonb`.
- Tipos de sección: `MultipleChoice`, `ClozeChoice`, `Cloze`, `Matching`, `Unscramble`, `Dialogue`, `Open`.
- La **sección abierta se autoevalúa**: el alumno marca `correct` / `partial` / `incorrect`
  (puntaje completo / mitad / 0).
- Los ítems de autoevaluación exponen su **resolución modelo** (`model` en el detalle); el
  reproductor permite verla con "Ver resolución" **antes** de marcar, para comparar primero.
- Formato **"de desarrollo"** para materias con ejercicios abiertos (matemática, física, etc.):
  un arreglo `ejercicios` con `enunciado` e `incisos` (`inciso`, `descripcion` y `solucion`
  opcional; `puntos` por ejercicio o inciso). Cada ejercicio se convierte en una sección abierta.
- Los textos admiten **LaTeX en línea** (`$...$` o `\(...\)`): el frontend lo renderiza con
  **KaTeX** (matrices, vectores, fracciones) en enunciados, opciones y resoluciones.
- Las demás respuestas se comparan **ignorando mayúsculas, tildes y puntuación**; los ítems sin
  responder no suman puntos.
- Escalas de nota:
  - `porcentaje` (por defecto): `1-100` → `1-10` de forma lineal.
  - `unlam_ingles`: bandas `96-100→10 · 86-95→9 · 76-85→8 · 70-75→7 · 66-69→6 · 56-65→5 · 50-55→4 · 0-49→2`.
  - Cualquier otra escala con bandas personalizadas.
- El endpoint de corrección acepta respuestas de **varios exámenes a la vez** (habilita la
  práctica mixta). Solo corrige exámenes aprobados y acepta hasta 200 respuestas por solicitud.
- Los topes del JSON de examen (secciones, ítems, textos, opciones, pasos y escala) están
  detallados en [Límites de abuso y tamaño de entrada](#límites-de-abuso-y-tamaño-de-entrada).

### Guías de estudio

- Una guía es un **resumen de la materia dividido en temas**; cada tema tiene bloques de lectura
  (`subtitulo`, `parrafo`, `lista`), una ronda de Verdadero/Falso y una de Multiple Choice.
- Cada pregunta incluye su **explicación**, que se muestra al estudiante cuando responde mal.
- El JSON canónico usa las claves `titulo`, `descripcion` y `temas` (`numero`, `titulo`,
  `contenido`, `verdadero_falso`, `multiple_choice`); el importador acepta alias habituales.
- La corrección es **server-side y por pregunta**: el detalle público nunca expone las respuestas
  correctas ni las explicaciones.
- **Todas las guías** quedan `Pending`, incluso las de un moderador o admin, hasta que otro
  moderador o admin las apruebe (+10 de reputación al autor). Nadie puede aprobar su propia guía.
  El seed de demostración usa un helper interno para publicar las guías de ejemplo ya aprobadas.
- `PUT /api/guides/{id}` permite **editar** una guía (por ejemplo, ajustar el resumen) usando el
  JSON canónico que devuelve `GET /api/guides/{id}/source`.

### Mis materias y materias aprobadas

- Cada fila de `UserSubjects` representa **un único estado** por par usuario-materia: en curso
  (`ApprovedAt == null`) o aprobada (`ApprovedAt != null`). Los estados son excluyentes y una
  materia aprobada nunca se muestra dentro de "Mis materias".
- Cualquier materia del plan puede aprobarse **sin haberla agregado antes a "Mis materias"**, por
  ejemplo materias de años anteriores. `PUT /api/subjects/{id}/approval` acepta `grade: null` o una
  nota entera de 4 a 10; si la materia ya estaba aprobada, actualiza la nota sin cambiar la fecha de
  aprobación.
- Las notas son la nota final de acta de la cursada, independientes de los exámenes y prácticas de
  la plataforma. El promedio del perfil ignora las materias aprobadas sin nota.
- `DELETE /api/subjects/{id}/approval` elimina la fila para que la materia quede **libre**: no vuelve
  automáticamente a "Mis materias".
- `GET /api/subjects/all` devuelve todo el plan y permite separar "Mis materias", "Materias
  aprobadas" y el catálogo libre en el dashboard.
- El perfil incluye `approvedSubjectCount`, `averageSubjectGrade` y `approvedSubjects` (nombre,
  código, año, nota opcional y fecha de aprobación) para listar y editar notas sin desaprobar.

## Límites de abuso y tamaño de entrada

- **Autenticación (`auth`)**: 20 solicitudes por minuto por IP en los endpoints de auth. Los
  envíos OTP tienen además cuota por email/IP (3 envíos cada 15 minutos, 10 por día y 10 por
  minuto por IP, con cooldown de 60 segundos). El chequeo y registro del envío son atómicos en
  PostgreSQL y los intentos/consumo de `AuthChallenge` usan `RowVersion` para evitar carreras.
- **Aportes (`contributions`)**: 5 solicitudes cada 15 minutos por usuario (o IP como respaldo)
  en `POST /api/resources`, `POST /api/resources/notes`, `POST /api/resources/{id}/proposals`,
  `POST /api/exams`, `POST /api/guides` y `POST /api/subjects/{subjectId}/unit-proposals`.
- **Corrección anónima (`exam-grade`)**: `POST /api/exams/grade` permite 30 solicitudes por
  minuto por IP y como máximo 2 solicitudes concurrentes por IP, sin cola.
- **Cuota diaria compartida**: 20 aportes cada 24 horas por usuario entre recursos, apuntes,
  propuestas de edición, exámenes, guías y propuestas de unidades, validada contra la base de
  datos (`ContributionQuotaService`). Todas las respuestas `429` incluyen `Retry-After`, que CORS
  expone al frontend.
- **Tamaño de body por endpoint**: recurso 64 KiB; apunte o propuesta de edición 256 KiB;
  importación/edición de examen o guía 2 MiB; corrección o intento de examen 512 KiB; propuesta
  de unidades 128 KiB. El límite global es `Limits__MaxRequestBodyBytes` (4 MiB por defecto).
- **Topes de dominio de `ExamJson`**: 1.000.000 caracteres de JSON, título 200, descripción
  1000, 50 secciones, 200 ítems por sección y 500 en total, 100 pasos por resolución, 200 turnos
  de diálogo, 50 bandas de escala, 20 opciones, textos de 20.000 y pasajes de 50.000 caracteres.
- **Topes de dominio de `GuideJson`**: 1.000.000 caracteres de JSON, título 200, descripción
  1000, 50 temas, 200 bloques por tema, 100 elementos por lista, 100 preguntas Verdadero/Falso
  y 100 Multiple Choice por tema, 20 opciones de hasta 1000 caracteres y textos de 20.000.

## Despliegue en Render

La API incluye un `Dockerfile` en `backend/` y escucha en el puerto que Render inyecta
(`PORT`) o en `8080` dentro del contenedor. Las imágenes de `mcr.microsoft.com/dotnet` están
fijadas a un tag de parche y su digest: al actualizar .NET hay que cambiar ambos.

1. Crear un **Web Service** en Render con:
   - Root Directory: `backend`
   - Runtime: `Docker`
   - Dockerfile Path: `Dockerfile`
   - Health Check Path: `/health/live`
2. Crear una base **PostgreSQL** en Render y copiar la **Internal Database URL**. Si Render la
   entrega como `postgres://usuario:clave@host/base`, convertila al formato de Npgsql:
   `Host=host;Port=5432;Database=base;Username=TU_USUARIO;Password=TU_PASSWORD;SSL Mode=Require`.
3. Configurar las variables de la tabla de configuración. Como mínimo:
   `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Otp__HmacKey`,
   `Email__Provider=Smtp`, `Email__FromAddress`, `Email__FromName`, `Email__Smtp__Host`,
   `Email__Smtp__Port=2525`, `Email__Smtp__UserName`, `Email__Smtp__Password`,
   `Email__Smtp__EnableSsl=true`, `Cors__AllowedOrigins=https://<tu-proyecto>.vercel.app`,
   `Auth__Cookie__Secure=true` y `Auth__Cookie__SameSite=None`.
   `Cors__AllowedOrigins` también acepta varias URLs separadas por coma o los índices
   `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, etc. Configurá además
   `ForwardedHeaders__KnownProxies` o `ForwardedHeaders__KnownIPNetworks` con las IPs/CIDR de los
   proxies confiables (por ejemplo, los de Render o un proxy propio), separados por coma/`;` o
   indexados (`ForwardedHeaders__KnownProxies__0`, `__1`, ...).
4. Para aplicar la migración en el primer deploy, agregar `Database__MigrateOnStartup=true`.
   Luego se puede dejar en `false`.
5. Para crear el primer moderador se pueden usar `Seed__Moderator__Email`,
   `Seed__Moderator__Password` y `Seed__Moderator__FullName` en el primer arranque; después,
   quitar la contraseña del panel de Render.
6. Verificar `/health` y `/health/live`. El límite global de body es 4 MiB y se puede ajustar con
   `Limits__MaxRequestBodyBytes`.

### Correo con Brevo (plan gratuito)

1. Crear una cuenta en Brevo y verificar el remitente (`Email__FromAddress`).
2. Crear una clave SMTP y usarla en `Email__Smtp__UserName` / `Email__Smtp__Password`.
3. Host `smtp-relay.brevo.com`, puerto `2525`, SSL habilitado.
4. En Render free los puertos SMTP `25`, `465` y `587` están bloqueados; usá
   `Email__Smtp__Port=2525` (Brevo lo soporta) o la API HTTP de Brevo.
5. Sin un remitente verificado la API no puede enviar códigos reales y responde `503`.

> El plan gratuito de Brevo tiene un límite diario de envíos. Para una demo alcanza, pero
> conviene no usar direcciones institucionales reales de terceros sin autorización.

## Seguridad antes de una demo pública

- Rotar `Jwt__Key`, `Otp__HmacKey` y las credenciales SMTP; no reutilizar las de desarrollo.
- Para el repositorio nuevo, no importes la carpeta `.git` anterior: exportá solo el árbol de trabajo.
- No commitear `appsettings.Local.json`, `.env` ni claves SMTP.
- Usar HTTPS en frontend y API. La cookie de producción debe ser `Secure=true` y
  `SameSite=None` si los dominios son distintos. La API rechaza `Email:Provider=Logging`,
  `Auth:Cookie:Secure=false`, CORS vacío, con comodines o sin HTTPS en `Production`.
- El límite global de body (`Limits__MaxRequestBodyBytes`), los límites por endpoint, las
  políticas de rate limiting y la cuota diaria de aportes están activos también en producción.
- Configurá `ForwardedHeaders__KnownProxies` o `ForwardedHeaders__KnownIPNetworks` con los proxies
  reales de Render para no depender del fallback permisivo; verificá también que los topes de
  dominio de exámenes y guías sigan siendo compatibles con el contenido publicado.
- Si el navegador bloquea cookies de terceros (Safari/iOS), publicar el frontend con un
  rewrite de Vercel hacia Render para que la API quede bajo el mismo origen.

## Flujo TDD

Cada capa se desarrolló en ciclos **Red → Green → Refactor**:

```bash
dotnet test UnlamStudy.Domain.Tests        # 257 tests
dotnet test UnlamStudy.Application.Tests   # 196 tests
dotnet test UnlamStudy.Api.Tests           # 113 tests
```
