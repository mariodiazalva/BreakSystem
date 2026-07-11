# BreakSystem — Gestión de expedientes de divorcio

Sistema web ASP.NET Core 8 para gestión de expedientes, documentos, pagos, calendario y panel administrativo.

## Requisitos

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server (LocalDB, Express o contenedor Docker)
- (Opcional) Redis para sesión/SignalR multi-instancia
- (Opcional) SMTP o API OpenAI para correo e IA

## Configuración local

1. Clonar el repositorio y abrir la carpeta `BreakSystem.Web-main`.

2. Configurar la cadena de conexión en **User Secrets** (recomendado):

```bash
cd BreakSystem.Web-main
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=DBBREAKSYSTEM;Trusted_Connection=True;TrustServerCertificate=True;"
```

O editar `appsettings.Development.json`.

3. Aplicar migraciones (se ejecutan también al arrancar la app):

```bash
dotnet ef database update --project BreakSystem.Web-main
```

4. Ejecutar:

```bash
dotnet run --project BreakSystem.Web-main
```

La app escucha en `http://0.0.0.0:5233` en desarrollo.

**Usuario inicial:** se crea automáticamente según `AdminSeed:Email` (por defecto `admin@local`). Revise los logs del primer arranque para la contraseña temporal.

## Correo (SMTP)

En `appsettings.json` o user-secrets:

```json
"Email": {
  "Mode": "Smtp",
  "FromAddress": "noreply@tudominio.com",
  "FromName": "BreakSystem",
  "SmtpHost": "smtp.gmail.com",
  "SmtpPort": 587,
  "UseSsl": true,
  "Username": "tu@correo.com",
  "Password": "app-password"
}
```

Con `"Mode": "Log"` los correos solo se registran en Serilog (desarrollo).

## Inteligencia artificial (OpenAI)

```json
"Ai": {
  "Enabled": true,
  "Provider": "OpenAI",
  "ApiKey": "sk-...",
  "Model": "gpt-4o-mini"
}
```

Habilita resumen y clasificación de documentos en el panel de IA.

## Docker

```bash
docker compose up --build
```

Servicios: web (`5233`), SQL Server (`1433`), Redis (`6379`). Configure variables en `docker-compose.yml`.

Para habilitar Redis en local sin Docker:

```json
"ConnectionStrings": {
  "Redis": "localhost:6379"
}
```

## Tests

```bash
dotnet test BreakSystem.Web.sln
```

## Módulos principales

| Módulo | Descripción |
|--------|-------------|
| Expedientes | CRUD, cónyuges, pagos, historial, export CSV/PDF |
| Documentos | Carga, aprobación, versiones, OCR |
| Pagos | Registro transversal, insights, export |
| Calendario | Eventos personales + fechas de expediente |
| Admin | Dashboard, estadísticas, catálogos, auditoría |
| Portal Cliente | Consulta de expedientes asignados y envío de documentos |
| Cuenta | 2FA, sesiones, perfil, cambio de contraseña |
| Jarvis | Asistente contextual integrado |

## Rol Cliente

1. Crear usuario con rol **Cliente** en Usuarios.
2. En **Editar expediente** (admin), asignar «Cliente asignado (portal)».
3. El cliente inicia sesión y accede a **Mi portal**, sus expedientes y envío de documentos.

## API REST (JSON — cookie de sesión o JWT Bearer)

| Método | Ruta | Descripción |
|--------|------|-------------|
| POST | `/api/auth/login` | Obtiene token JWT (requiere `Jwt:Enabled`) |
| GET | `/api/auth/me` | Perfil del usuario autenticado |
| GET | `/api/expedientes` | Lista expedientes visibles para el usuario |
| GET | `/api/expedientes/{id}` | Detalle de un expediente |
| GET | `/api/notificaciones` | Resumen de notificaciones |
| POST | `/api/notificaciones/{id}/leida` | Marcar notificación como leída |

### Autenticación JWT (apps móviles / Postman)

```json
"Jwt": {
  "Enabled": true,
  "Issuer": "BreakSystem",
  "Audience": "BreakSystem.Api",
  "SigningKey": "cambie-esta-clave-por-una-de-al-menos-32-caracteres",
  "ExpiryMinutes": 480
}
```

```bash
curl -X POST http://localhost:5233/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@local","password":"..."}'
```

Use el token: `Authorization: Bearer <accessToken>`

## Notificaciones por correo

- `NotificationEmail:Enabled` — envía correo al aprobar/rechazar documentos.
- `ReminderBackgroundService` — recordatorios automáticos de audiencias y eventos (día anterior).
- Requiere `Email:Mode` = `Smtp` para envío real.

## Almacenamiento de archivos

| Modo | Config | Uso |
|------|--------|-----|
| `Local` | `Storage:LocalRoot` = `App_Data` | Desarrollo / servidor único |
| `Blob` | `Storage:BlobConnectionString` + `ContainerName` | Azure Blob Storage |

## Multi-tenant (varios despachos)

Por defecto desactivado (`Tenancy:Enabled` = `false`). Al activarlo:

- Cada usuario y expediente pertenece a un **Tenant** (tabla `Tenants`).
- El claim `tenant_id` en sesión/JWT filtra consultas automáticamente.
- Cabecera opcional `X-Tenant-Id` para integraciones.

```json
"Tenancy": {
  "Enabled": true,
  "DefaultTenantId": 1,
  "HeaderName": "X-Tenant-Id"
}
```

## Admin: despachos y respaldo

| Ruta | Descripción |
|------|-------------|
| `/Tenants` | CRUD de despachos (multi-tenant) |
| `/Backups` | Exportación ZIP con JSON de datos (sin contraseñas) |

Al crear usuarios, asigne **Despacho** cuando `Tenancy:Enabled` o haya más de un tenant.

## Seguridad (CSP)

- Cabeceras en `SecurityHeadersMiddleware` con nonce por request (`ICspNonceService`).
- Script inline del layout usa `nonce`; el resto mantiene `unsafe-inline` hasta migración completa.

## Health checks

- `GET /healthz` — readiness (incluye BD)
- `GET /healthz/live` — liveness
