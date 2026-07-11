# Plan de Pruebas Unitarias

**Proyecto:** BreakSystem.Web — Sistema de Gestión de Expedientes Legales de Divorcio
**Versión:** 1.0
**Fecha:** 23/05/2026
**Stack:** ASP.NET Core 8 MVC · Entity Framework Core · SQL Server · SignalR · Bootstrap

---

## 1. Resumen de Casos de Prueba

| Número del Caso de Prueba | Componente | Descripción de lo que se Probará | Prerrequisitos |
|---|---|---|---|
| **CA01** | AccountController (Autenticación) | Inicio de sesión con credenciales, captcha matemático y bloqueo por intentos fallidos. | BD inicializada con usuario administrador sembrado (`admin@breaksystem.local`). |
| **CA02** | AccountController (Recuperación) | Flujo de "Olvidé mi contraseña" con captcha. | Usuario activo en la BD. |
| **CA03** | UsuariosController | Alta, edición, deshabilitación y eliminación de usuarios. | Sesión iniciada como Administrador. |
| **CA04** | UsuariosController (Password) | Cambio de contraseña por parte del Administrador. | Usuario destino existente y activo. |
| **CA05** | ExpedientesController | Creación, edición, listado y eliminación de expedientes legales. | Sesión iniciada · Tipos y estados sembrados. |
| **CA06** | ExpedientesController (Cónyuges/Pagos) | Registro de cónyuges (DNI único) y pagos por tipo. | Expediente existente del usuario o admin. |
| **CA07** | DocumentosController | Envío y descarga de documentos asociados a expediente. | Expediente activo y archivo PDF/JPG/PNG ≤ 10 MB. |
| **CA08** | AdminController | Aprobación, rechazo y eliminación de documentos pendientes. | Sesión como Administrador · Documentos en estado "Pendiente". |
| **CA09** | FileValidationService | Validación de extensión, MIME y magic numbers de archivos subidos. | N/A (servicio puro). |
| **CA10** | CalendarioController + NotificacionesHub | Creación de eventos y entrega de notificaciones en tiempo real. | Sesión activa · Hub SignalR conectado. |

---

## CA01 — Autenticación de Usuario (`AccountController.Login`)

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | Login exitoso con credenciales válidas y captcha correcto. | `POST /Account/Login` | Correo: `admin@breaksystem.local` · Password: `Admin123!` · Captcha: suma correcta. | Redirección 302 a `/Home/Index` y cookie `.BreakSystem.Auth` emitida. |   |   |
| 2 | Contraseña incorrecta. | `POST /Account/Login` | Correo válido · Password: `incorrecta` · Captcha correcto. | ModelState con error "Las credenciales no son válidas…" y vista Login con HTTP 200. |   |   |
| 3 | Usuario inexistente. | `POST /Account/Login` | Correo: `noexiste@test.com` · Password: cualquiera. | Mismo mensaje genérico (no revela si el correo existe). |   |   |
| 4 | Usuario deshabilitado (`Activo = false`). | `POST /Account/Login` | Credenciales válidas de cuenta inactiva. | Login rechazado con mensaje genérico. |   |   |
| 5 | Captcha incorrecto. | `POST /Account/Login` | Credenciales correctas · Respuesta captcha errónea. | Error en `CaptchaRespuesta`: "El resultado no coincide…". |   |   |
| 6 | Bloqueo tras 5 intentos fallidos (LoginAttemptTracker). | `POST /Account/Login` x6 | Mismo correo+IP, password errónea 5 veces, luego intento válido. | A partir del 6º intento: mensaje "Demasiados intentos fallidos. Intente nuevamente en 10 minutos." |   |   |

---

## CA02 — Recuperación de Contraseña (`AccountController.ForgotPassword`)

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | Render del formulario de recuperación. | `GET /Account/ForgotPassword` | (sin parámetros) | HTTP 200 con captcha generado (ViewData `ForgotCaptchaA` y `ForgotCaptchaB`). |   |   |
| 2 | Envío con correo válido y captcha correcto. | `POST /Account/ForgotPassword` | Correo: `usuario@test.com` · Captcha correcto. | Redirección 302 a `ForgotPasswordConfirmation`. |   |   |
| 3 | Captcha incorrecto. | `POST /Account/ForgotPassword` | Correo válido · Captcha errado. | ModelState con error en `CaptchaRespuesta` y vista re-renderizada. |   |   |
| 4 | Correo con formato inválido. | `POST /Account/ForgotPassword` | Correo: `no-es-correo` | ModelState inválido (DataAnnotations `[EmailAddress]`). |   |   |
| 5 | Campo correo vacío. | `POST /Account/ForgotPassword` | Correo: `""` | ModelState con error "requerido". |   |   |
| 6 | Antiforgery token ausente. | `POST /Account/ForgotPassword` sin token | Cualquier dato. | HTTP 400 (filtro `AutoValidateAntiforgeryToken`). |   |   |

---

## CA03 — Gestión de Usuarios (`UsuariosController`)

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | Crear usuario nuevo con rol válido. | `POST /Usuarios/Create` | Nombre: `Juan Pérez` · Correo: `juan@test.com` · Password: `Juan2026!` · IdRol: 2 (Asistente) · Activo: true. | Redirección 302 a `Index` y registro insertado en `Usuarios` con `PasswordHash` (no en texto plano). |   |   |
| 2 | Crear usuario con correo duplicado. | `POST /Usuarios/Create` | Correo ya registrado. | ModelState con error: "Este correo ya está registrado." |   |   |
| 3 | Editar nombre y rol de un usuario existente. | `POST /Usuarios/Edit/3` | IdUsuario: 3 · Nombre: `Juan P. Actualizado` · IdRol: 1. | Cambios persistidos · TempData `UsuarioMsg = "Usuario «…» actualizado."` |   |   |
| 4 | Deshabilitar (toggle) cuenta de otro usuario. | `POST /Usuarios/ToggleActivo/4` | id = 4 (≠ usuario actual). | `Activo` invertido · presencia marcada offline si quedó inactivo. |   |   |
| 5 | Intentar deshabilitar la propia cuenta. | `POST /Usuarios/ToggleActivo/{idActor}` | id = sesión actual. | TempData con: "No puedes deshabilitar tu propia cuenta." (sin cambios en BD). |   |   |
| 6 | Eliminar usuario reasignando historial y expedientes al actor. | `POST /Usuarios/Delete/5` | id = 5. | Transacción exitosa · documentos pendientes borrados · `Historiales` y `Expedientes` reapuntados al admin actor. |   |   |
| 7 | Acceso de usuario no-admin a `/Usuarios`. | `GET /Usuarios` | Sesión rol Asistente. | HTTP 403 (política `SoloAdmin`). |   |   |

---

## CA04 — Cambio de Contraseña por Administrador (`UsuariosController.CambiarPassword`)

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | Renderizar formulario con datos del usuario. | `GET /Usuarios/CambiarPassword/3` | id = 3. | HTTP 200, vista con `NombreUsuario` y `Correo` precargados. |   |   |
| 2 | Cambio exitoso con contraseña válida. | `POST /Usuarios/CambiarPassword` | IdUsuario: 3 · NuevaPassword: `NuevaClave2026!` · Confirmacion: igual. | `PasswordHash` actualizado con hasher PBKDF2, bloqueos reseteados, redirección a `Index`. |   |   |
| 3 | Confirmación no coincide. | `POST /Usuarios/CambiarPassword` | NuevaPassword ≠ Confirmacion. | ModelState con error en `Confirmacion` (atributo `[Compare]`). |   |   |
| 4 | Contraseña con menos de 8 caracteres. | `POST /Usuarios/CambiarPassword` | NuevaPassword: `abc123`. | ModelState inválido por `[StringLength(MinimumLength = 8)]`. |   |   |
| 5 | Usuario destino inexistente. | `POST /Usuarios/CambiarPassword` | IdUsuario: 99999. | HTTP 404 `NotFound`. |   |   |
| 6 | Login posterior con la nueva contraseña. | `POST /Account/Login` | Correo del usuario · NuevaPassword. | Login exitoso (verifica integridad del hash). |   |   |

---

## CA05 — Gestión de Expedientes (`ExpedientesController`)

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | Crear expediente nuevo con tipo y estado válidos. | `POST /Expedientes/Create` | IdTipoExpediente: 1 · IdEstado: 1 (Activo) · Descripción: `Divorcio mutuo acuerdo`. | Código generado con patrón `EXP-2026-001` · `Activo = true` · redirige a `EnviarDocumento`. |   |   |
| 2 | Generación correlativa numérica (no lexicográfica). | `POST /Expedientes/Create` x10 | 10 creaciones consecutivas. | Últimos códigos `EXP-2026-009` y `EXP-2026-010` (no `EXP-2026-10` antes que `EXP-2026-9`). |   |   |
| 3 | Listado con filtro por estado y búsqueda. | `GET /Expedientes?q=EXP-2026&estadoId=1` | Query y filtro. | Solo expedientes que cumplan ambos criterios, ordenados por `FechaRegistro DESC`. |   |   |
| 4 | Asistente solo ve sus expedientes. | `GET /Expedientes` | Sesión rol Asistente. | Únicamente expedientes con `IdUsuarioCreador == userId`. |   |   |
| 5 | Editar descripción y estado de expediente propio. | `POST /Expedientes/Edit` | IdExpediente válido + nuevos valores. | Cambios persistidos · `AuditService.LogAsync` ejecutado · redirige a `Index`. |   |   |
| 6 | Editar expediente ajeno como Asistente. | `POST /Expedientes/Edit` | Expediente cuyo creador ≠ actor. | HTTP 403 `Forbid`. |   |   |
| 7 | Eliminar expediente (admin) con dependencias. | `POST /Expedientes/Delete/5` | Expediente con cónyuges, pagos, documentos. | Transacción borra archivos físicos + filas dependientes · TempData "Expediente «…» eliminado permanentemente." |   |   |

---

## CA06 — Cónyuges y Pagos del Expediente

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | Agregar cónyuge con DNI no registrado. | `POST /Expedientes/AgregarConyuge` | Nombres: `María López` · DNI: `12345678` · FechaNac: `1992-05-10` · Dirección: válida. | Cónyuge insertado · `Activo = true` · auditoría registrada. |   |   |
| 2 | DNI duplicado (incluso si está inactivo). | `POST /Expedientes/AgregarConyuge` | DNI ya existente. | TempData: "Ese DNI ya figura en el sistema…" (no se inserta). |   |   |
| 3 | Eliminar (desactivar) cónyuge. | `POST /Expedientes/EliminarConyuge` | idConyuge y idExpediente válidos. | `Activo = false` (soft-delete) y mensaje "Registro del cónyuge desactivado." |   |   |
| 4 | Registrar pago con voucher único por tipo. | `POST /Expedientes/RegistrarPago` | IdTipoPago: 2 · Monto: `350.50` · CodigoVoucher: `V-001`. | Pago insertado · monto redondeado a 2 decimales · `Activo = true`. |   |   |
| 5 | Pago duplicado para mismo tipo activo. | `POST /Expedientes/RegistrarPago` | Mismo IdExpediente + IdTipoPago ya activos. | TempData: "Ya existe un pago activo de ese tipo…" (rechazo). |   |   |
| 6 | Tipo de pago inexistente. | `POST /Expedientes/RegistrarPago` | IdTipoPago: 999. | TempData: "El tipo de pago no existe." |   |   |

---

## CA07 — Envío y Descarga de Documentos (`DocumentosController`)

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | Subir PDF válido a expediente propio. | `POST /Documentos/EnviarDocumento` | Archivo `acta.pdf` (2 MB) · IdExpediente válido · IdTipoDocumento válido. | Documento creado en estado `Pendiente` · archivo guardado en `App_Data/private-uploads/divorcio/` con nombre `yyyyMMddHHmmssfff-{guid}.pdf`. |   |   |
| 2 | Archivo > 10 MB. | `POST /Documentos/EnviarDocumento` | PDF de 12 MB. | Error en `Archivo`: "El archivo excede el tamaño máximo permitido (10 MB)." |   |   |
| 3 | Extensión no permitida (.docx). | `POST /Documentos/EnviarDocumento` | `informe.docx` | Error: "Tipo de archivo no permitido. Use PDF, JPG o PNG." |   |   |
| 4 | Envío sin seleccionar expediente. | `POST /Documentos/EnviarDocumento` | IdExpediente = 0. | ModelState con error: "Debe seleccionar un expediente." |   |   |
| 5 | Descargar documento propio. | `GET /Documentos/Descargar/15` | id = 15, dueño del documento. | HTTP 200 stream con `Content-Type` correcto y `fileDownloadName`. |   |   |
| 6 | Descargar documento ajeno como Asistente. | `GET /Documentos/Descargar/15` | id pertenece a otro usuario. | HTTP 403 `Forbid`. |   |   |
| 7 | Listar "Mis Documentos" filtrado por estado. | `GET /Documentos/MisDocumentos?estado=Pendiente` | Sesión activa. | Solo documentos del usuario con estado `Pendiente`, ordenados por `FechaSubida DESC`. |   |   |

---

## CA08 — Aprobación de Documentos (`AdminController`)

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | Aprobar documento pendiente. | `POST /Admin/Aprobar/22` | id = 22 (estado Pendiente). | `Estado = "Aprobado"` · auditoría · notificación SignalR enviada al dueño y alerta a admins actualizada. |   |   |
| 2 | Rechazar con observación interna. | `POST /Admin/Rechazar` | id: 22 · observacionInterna: `Falta firma del cónyuge.` | `Estado = "Rechazado"` y `ObservacionesInternas` guardadas. |   |   |
| 3 | Aprobación masiva (bulk). | `POST /Admin/AprobarBulk` | ids: `[10, 11, 12]`. | Solo los que estaban `Pendiente` pasan a `Aprobado` · TempData "3 documento(s) aprobados." |   |   |
| 4 | Bulk sin selección. | `POST /Admin/AprobarBulk` | ids: `[]`. | TempData: "No se seleccionaron documentos." |   |   |
| 5 | Eliminar documento físico y registro. | `POST /Admin/EliminarDocumento/22` | id válido. | Archivo borrado del disco y fila eliminada de BD. |   |   |
| 6 | Dashboard agrega métricas correctas. | `GET /Admin/Index` | (sin parámetros). | ViewModel con `Pendientes`, `AprobadosHoy`, `RechazadosSemana` consistentes con la BD. |   |   |
| 7 | Asistente intenta aprobar. | `POST /Admin/Aprobar/22` | Sesión rol Asistente. | HTTP 403 (política `SoloAdmin`). |   |   |

---

## CA09 — Validación de Archivos (`FileValidationService`)

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | PDF auténtico (firma `%PDF`). | `Validate(IFormFile)` | Archivo con extensión `.pdf` y bytes `25 50 44 46`. | `ValidationResult.Ok()` (`IsValid = true`). |   |   |
| 2 | PNG auténtico (firma `89 50 4E 47`). | `Validate(IFormFile)` | `imagen.png` válido. | `IsValid = true`. |   |   |
| 3 | JPG auténtico (firma `FF D8 FF`). | `Validate(IFormFile)` | `foto.jpg` válido. | `IsValid = true`. |   |   |
| 4 | Archivo `.txt` renombrado a `.pdf`. | `Validate(IFormFile)` | Bytes iniciales: `48 65 6C 6C 6F` (Hello). | `IsValid = false`, error "El contenido del archivo no coincide con la extensión declarada." |   |   |
| 5 | ContentType incoherente (`text/plain` con ext `.pdf`). | `Validate(IFormFile)` | Ext `.pdf`, ContentType `text/plain`. | `IsValid = false`, error "Tipo de contenido no permitido." |   |   |
| 6 | Archivo vacío. | `Validate(IFormFile)` | `file.Length = 0`. | `IsValid = false`, error "El archivo está vacío." |   |   |
| 7 | Archivo de 10 MB + 1 byte. | `Validate(IFormFile)` | `file.Length = 10485761`. | `IsValid = false`, error "…tamaño máximo permitido (10 MB)." |   |   |

---

## CA10 — Calendario y Notificaciones en Tiempo Real

| Nº | Descripción | Método | Datos Entrada | Salida Esperada | ¿OK? | Observaciones |
|---|---|---|---|---|---|---|
| 1 | Listar eventos del mes vigente. | `GET /Calendario` | (sin parámetros). | Vista con eventos del mes actual provenientes de `CalendarService`. |   |   |
| 2 | Crear evento con fecha futura. | `POST /Calendario/Crear` | Titulo: `Audiencia` · Fecha: `2026-06-15 10:00` · Descripción opcional. | Evento insertado · `EventoCalendario.Activo = true`. |   |   |
| 3 | Crear evento con fecha en el pasado. | `POST /Calendario/Crear` | Fecha: `2024-01-01`. | ModelState inválido (validador de fecha futura). |   |   |
| 4 | Conexión al hub de notificaciones. | `WS /hubs/notifications` | JWT/cookie válida. | Cliente conectado · `OnConnectedAsync` ejecutado. |   |   |
| 5 | Notificación al subir documento. | `INotificationService.NotificarDocumentoSubidoAsync` | userId del que sube. | Todos los Administradores conectados reciben evento `documentoSubido`. |   |   |
| 6 | Notificación al aprobar/rechazar. | `INotificationService.NotificarDocumentoEstadoAsync` | Usuario destino + estado. | Cliente dueño recibe push con nombre del archivo y estado nuevo. |   |   |
| 7 | Hub rechaza no autenticados. | `WS /hubs/notifications` | Sin cookie. | HTTP 401 (sin redirect al login). |   |   |

---

## 2. Convenciones

- **Framework de prueba sugerido:** xUnit + Moq + Microsoft.EntityFrameworkCore.InMemory (para `ApplicationDbContext`).
- **Ámbito:** Cada caso aísla el componente y mockea servicios externos (`IAuditService`, `INotificationService`, `UserPresenceService`).
- **Datos de entrada:** Se usan los seeds creados por `DatabaseInitializer` (roles, estados, tipos de expediente y tipos de pago).
- **Salida Esperada:** Incluye tanto el resultado HTTP/MVC (View, Redirect, Forbid, NotFound) como el estado persistido en la BD.
- **Las columnas "¿OK?" y "Observaciones":** Se completarán al ejecutar el plan, generando así el Informe de Resultado de Pruebas Unitarias.
