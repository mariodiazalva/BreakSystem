using System.Globalization;
using System.Text;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services.Ai.Dtos;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Ai;

/// <summary>
/// Implementación de Jarvis basada en reglas: detecta la intención de la pregunta
/// (en español, sin distinguir tildes ni mayúsculas) y responde consultando la
/// base de datos del sistema o con guías de uso. No depende de servicios externos.
/// </summary>
public class JarvisService : IJarvisService
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    private readonly ApplicationDbContext _db;

    public JarvisService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<JarvisAskResponse> AskAsync(JarvisContext context, CancellationToken ct = default)
    {
        var texto = Normalize(context.Message);

        if (string.IsNullOrWhiteSpace(texto))
        {
            return Reply("Escríbeme una pregunta y te ayudaré. Por ejemplo: «¿cuántos expedientes tengo?» o «¿cómo subo un documento?».",
                sugerencias: SugerenciasBase(context));
        }

        // ── Intenciones generales (no requieren sesión) ─────────────────────
        if (EsSaludo(texto))
        {
            var nombre = context.IsAuthenticated && !string.IsNullOrWhiteSpace(context.UserName)
                ? $", {PrimerNombre(context.UserName)}"
                : string.Empty;
            return Reply($"¡Hola{nombre}! Soy Jarvis, el asistente de BreakSystem. Puedo responder preguntas sobre tus expedientes, documentos, notificaciones, el calendario y el uso del sistema. ¿En qué te ayudo?",
                sugerencias: SugerenciasBase(context));
        }

        if (Contiene(texto, "quien eres", "que eres", "que puedes", "ayuda", "help", "capacidades", "que haces"))
        {
            return Capacidades(context);
        }

        if (Contiene(texto, "apartado", "seccion", "modulo", "menu", "navegacion", "pantalla",
                "opciones", "a donde puedo", "donde puedo ir", "que rutas", "que modulos"))
        {
            return ListarApartados(context);
        }

        if (Contiene(texto, "donde estoy", "esta pagina", "pagina actual", "que pagina", "en que parte"))
        {
            return DescribirPagina(context.Path);
        }

        if (Contiene(texto, "que hora", "que dia", "que fecha", "fecha de hoy", "hora es"))
        {
            var ahora = DateTime.Now;
            return Reply($"Hoy es {ahora.ToString("dddd d 'de' MMMM 'de' yyyy", Es)} y son las {ahora:HH:mm}.");
        }

        if (Contiene(texto, "quien soy", "mi cuenta", "mi rol", "mi usuario", "mi perfil"))
        {
            return QuienSoy(context);
        }

        // Guías de uso («cómo hago X»). Van antes que las consultas de datos
        // para que «¿cómo creo un expediente?» no se confunda con estadísticas.
        var guia = BuscarGuia(texto, context);
        if (guia is not null)
        {
            return guia;
        }

        // ── Consultas de datos (requieren sesión iniciada) ──────────────────
        var pideDatos = Contiene(texto, "expedient", "document", "notificacion", "audiencia",
            "evento", "calendario", "cita", "pago", "usuario", "busca", "buscar", "pendiente", "archivo");

        if (pideDatos && (!context.IsAuthenticated || context.UserId is null))
        {
            return Reply("Para consultar datos del sistema necesitas iniciar sesión. Mientras tanto puedo ayudarte con preguntas generales sobre cómo funciona BreakSystem.",
                enlaces: new() { new JarvisLink { Texto = "Iniciar sesión", Url = "/Account/Login" } },
                sugerencias: new() { "¿Qué puedes hacer?", "¿Cómo creo un expediente?" });
        }

        if (pideDatos)
        {
            if (Contiene(texto, "notificacion"))
            {
                return await Notificaciones(context, ct);
            }

            if (Contiene(texto, "audiencia", "evento", "calendario", "cita", "recordatorio"))
            {
                return await Agenda(context, ct);
            }

            if (Contiene(texto, "pago", "voucher", "arancel"))
            {
                return await Pagos(context, ct);
            }

            if (Contiene(texto, "usuario") && Contiene(texto, "cuant", "lista", "activos", "registrados", "hay"))
            {
                return await Usuarios(context, ct);
            }

            if (Contiene(texto, "document", "archivo"))
            {
                return await Documentos(context, texto, ct);
            }

            if (Contiene(texto, "busca", "buscar", "encuentra", "codigo")
                || (Contiene(texto, "expedient") && !Contiene(texto, "cuant", "estado", "ultimo", "reciente", "hay", "total", "resumen")))
            {
                var busqueda = await BuscarExpedientes(context, texto, ct);
                if (busqueda is not null)
                {
                    return busqueda;
                }
            }

            if (Contiene(texto, "expedient"))
            {
                return await ResumenExpedientes(context, ct);
            }
        }

        if (Contiene(texto, "organiz", "productiv", "planific", "rutina", "agenda personal", "gestion del tiempo"))
        {
            return Reply(
                "Ideas para organizarte mejor:\n" +
                "• Empieza el día listando 3 tareas prioritarias (no más).\n" +
                "• Bloquea tiempo en el calendario para trabajo profundo y para revisar correos por separado.\n" +
                "• Agrupa tareas parecidas (llamadas, documentos, seguimientos) para no cambiar de contexto todo el tiempo.\n" +
                "• Al final del día, anota qué quedó pendiente para retomarlo mañana sin olvidos.\n" +
                "• En BreakSystem puedes usar el calendario para audiencias y recordatorios de tus expedientes.");
        }

        // ── Sin coincidencia: delegar a OpenAI o mostrar menú útil ───────────
        return RespuestaUtilSinCoincidencia(context);
    }

    internal JarvisAskResponse RespuestaUtilSinCoincidencia(JarvisContext context) =>
        context.IsAuthenticated ? ListarApartados(context) : Capacidades(context);

    /// <summary>Notas factuales para que OpenAI responda con datos reales sin sonar a chatbot.</summary>
    internal async Task<string> BuildFactualNotesAsync(JarvisContext context, CancellationToken ct)
    {
        var sb = new StringBuilder();
        var texto = Normalize(context.Message);
        var ahora = DateTime.Now;

        sb.AppendLine($"- Fecha y hora actual: {ahora:dddd d MMMM yyyy, HH:mm}");

        if (!context.IsAuthenticated || context.UserId is null)
        {
            sb.AppendLine("- El usuario NO ha iniciado sesión. Solo puede ver inicio, contacto y privacidad.");
            sb.AppendLine("- Para ver expedientes o documentos debe ir a /Account/Login");
            return sb.ToString();
        }

        var rol = context.IsAdmin ? "Administrador" : context.IsStaff ? "Asistente" : context.IsCliente ? "Cliente" : "Usuario";
        sb.AppendLine($"- Rol: {rol}");

        if (!string.IsNullOrWhiteSpace(context.Path))
        {
            sb.AppendLine($"- Página actual: {DescribirPaginaTexto(context.Path)}");
        }

        sb.AppendLine("- Apartados del menú para este usuario:");
        foreach (var linea in DescribirApartadosTexto(context).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            sb.AppendLine($"  {linea.Trim()}");
        }

        var porEstado = await ExpedientesVisibles(context)
            .GroupBy(e => e.IdEstadoNavigation.NombreEstado)
            .Select(g => new { Estado = g.Key, Total = g.Count() })
            .OrderByDescending(g => g.Total)
            .ToListAsync(ct);
        var totalExp = porEstado.Sum(g => g.Total);
        sb.AppendLine($"- Expedientes activos: {totalExp}");
        foreach (var g in porEstado)
        {
            sb.AppendLine($"  • {g.Estado}: {g.Total}");
        }

        var recientes = await ExpedientesVisibles(context)
            .OrderByDescending(e => e.FechaRegistro)
            .Take(5)
            .Select(e => new { e.CodigoExpediente, Estado = e.IdEstadoNavigation.NombreEstado })
            .ToListAsync(ct);
        if (recientes.Count > 0)
        {
            sb.AppendLine("- Expedientes recientes:");
            foreach (var e in recientes)
            {
                sb.AppendLine($"  • {e.CodigoExpediente} ({e.Estado})");
            }
        }

        var pendientesQuery = _db.DocumentosPendientesAprobacion.AsNoTracking()
            .Where(d => d.Estado == "Pendiente");
        if (!context.IsAdmin)
        {
            pendientesQuery = pendientesQuery.Where(d => d.IdUsuarioEnvia == context.UserId.Value);
        }
        sb.AppendLine($"- Documentos pendientes de aprobación: {await pendientesQuery.CountAsync(ct)}");

        var notifSinLeer = await _db.Notificaciones.AsNoTracking()
            .CountAsync(n => n.IdUsuario == context.UserId.Value && !n.Leida, ct);
        sb.AppendLine($"- Notificaciones sin leer: {notifSinLeer}");

        var eventos = await _db.EventosCalendario.AsNoTracking()
            .Where(e => e.IdUsuario == context.UserId.Value && e.Activo && e.FechaInicio >= ahora)
            .OrderBy(e => e.FechaInicio)
            .Take(3)
            .Select(e => new { e.Titulo, e.FechaInicio, e.Tipo })
            .ToListAsync(ct);
        if (eventos.Count > 0)
        {
            sb.AppendLine("- Próximos eventos del calendario:");
            foreach (var ev in eventos)
            {
                sb.AppendLine($"  • {ev.Tipo}: {ev.Titulo} — {ev.FechaInicio:dd/MM/yyyy HH:mm}");
            }
        }

        var audiencias = await ExpedientesVisibles(context)
            .Where(e => e.FechaAudiencia != null && e.FechaAudiencia >= ahora)
            .OrderBy(e => e.FechaAudiencia)
            .Take(3)
            .Select(e => new { e.CodigoExpediente, e.FechaAudiencia })
            .ToListAsync(ct);
        if (audiencias.Count > 0)
        {
            sb.AppendLine("- Próximas audiencias de expedientes:");
            foreach (var a in audiencias)
            {
                sb.AppendLine($"  • {a.CodigoExpediente} — {a.FechaAudiencia:dd/MM/yyyy HH:mm}");
            }
        }

        if (context.IsStaff)
        {
            var pagosQuery = _db.Pagos.AsNoTracking().Where(p => p.Activo);
            if (!context.IsAdmin)
            {
                pagosQuery = pagosQuery.Where(p => p.IdExpedienteNavigation.IdUsuarioCreador == context.UserId.Value);
            }
            var totalPagos = await pagosQuery.CountAsync(ct);
            var monto = totalPagos > 0 ? await pagosQuery.SumAsync(p => p.Monto, ct) : 0m;
            sb.AppendLine($"- Pagos registrados: {totalPagos} (total S/ {monto:N2})");
        }

        var termino = ExtraerTerminoBusqueda(texto);
        if (!string.IsNullOrWhiteSpace(termino))
        {
            var resultados = await ExpedientesVisibles(context)
                .Where(e => EF.Functions.Like(e.CodigoExpediente, $"%{termino}%")
                    || (e.Descripcion != null && EF.Functions.Like(e.Descripcion, $"%{termino}%")))
                .OrderByDescending(e => e.FechaRegistro)
                .Take(5)
                .Select(e => new { e.CodigoExpediente, Estado = e.IdEstadoNavigation.NombreEstado })
                .ToListAsync(ct);
            sb.AppendLine($"- Búsqueda «{termino}»: {resultados.Count} resultado(s)");
            foreach (var r in resultados)
            {
                sb.AppendLine($"  • {r.CodigoExpediente} — {r.Estado}");
            }
        }

        return sb.ToString();
    }

    internal async Task<List<JarvisLink>> SuggestLinksAsync(JarvisContext context, CancellationToken ct)
    {
        var texto = Normalize(context.Message);
        var enlaces = new List<JarvisLink>();

        if (!context.IsAuthenticated)
        {
            enlaces.Add(new JarvisLink { Texto = "Iniciar sesión", Url = "/Account/Login" });
            return enlaces;
        }

        if (Contiene(texto, "expedient", "caso", "tramite"))
        {
            enlaces.Add(new JarvisLink { Texto = "Expedientes", Url = "/Expedientes" });
        }
        if (Contiene(texto, "document", "archivo", "subir", "envio"))
        {
            enlaces.Add(new JarvisLink { Texto = "Documentos", Url = "/Documentos/EnviarDocumento" });
        }
        if (Contiene(texto, "calendario", "audiencia", "evento", "cita"))
        {
            enlaces.Add(new JarvisLink { Texto = "Calendario", Url = "/Calendario" });
        }
        if (Contiene(texto, "pago", "arancel", "voucher"))
        {
            enlaces.Add(new JarvisLink { Texto = "Pagos", Url = "/Pagos" });
        }
        if (Contiene(texto, "apartado", "seccion", "modulo", "menu"))
        {
            enlaces.Add(new JarvisLink { Texto = "Panel", Url = "/Home" });
        }
        if (Contiene(texto, "estadist", "informe", "dashboard", "admin"))
        {
            enlaces.Add(new JarvisLink { Texto = "Estadísticas", Url = "/Admin" });
        }

        if (enlaces.Count == 0)
        {
            var termino = ExtraerTerminoBusqueda(texto);
            if (!string.IsNullOrWhiteSpace(termino))
            {
                var primero = await ExpedientesVisibles(context)
                    .Where(e => EF.Functions.Like(e.CodigoExpediente, $"%{termino}%"))
                    .Select(e => new { e.IdExpediente, e.CodigoExpediente })
                    .FirstOrDefaultAsync(ct);
                if (primero is not null)
                {
                    enlaces.Add(new JarvisLink
                    {
                        Texto = primero.CodigoExpediente,
                        Url = $"/Expedientes/Details/{primero.IdExpediente}",
                    });
                }
            }
        }

        return enlaces.Take(4).ToList();
    }

    private static string DescribirPaginaTexto(string? path)
    {
        var p = (path ?? "/").ToLowerInvariant();
        return p switch
        {
            _ when p.StartsWith("/expedientes/create") => "Formulario de creación de expedientes",
            _ when p.StartsWith("/expedientes/details") => "Detalle de un expediente",
            _ when p.StartsWith("/expedientes") => "Listado de expedientes",
            _ when p.StartsWith("/calendario") => "Calendario de audiencias y eventos",
            _ when p.StartsWith("/admin") => "Panel de estadísticas",
            _ when p.StartsWith("/documentos") => "Gestión de documentos",
            _ when p.StartsWith("/pagos") => "Registro de pagos",
            _ when p.StartsWith("/usuarios") => "Gestión de usuarios",
            _ => "Página de inicio o sección general",
        };
    }

    private static string DescribirApartadosTexto(JarvisContext ctx)
    {
        var sb = new StringBuilder();
        sb.AppendLine("• Panel (/Home)");
        if (ctx.IsCliente && !ctx.IsStaff)
        {
            sb.AppendLine("• Mi portal (/Cliente)");
            sb.AppendLine("• Mis expedientes (/Expedientes)");
            sb.AppendLine("• Subir documento (/Documentos/EnviarDocumento)");
            sb.AppendLine("• Mis envíos (/Documentos/MisDocumentos)");
        }
        else if (ctx.IsStaff)
        {
            sb.AppendLine("• Expedientes (/Expedientes)");
            sb.AppendLine("• Documentos (/Documentos/EnviarDocumento)");
            sb.AppendLine("• Calendario (/Calendario)");
            sb.AppendLine("• Pagos (/Pagos)");
            sb.AppendLine("• Estadísticas (/Admin)");
            if (ctx.IsAdmin)
            {
                sb.AppendLine("• Administración: Usuarios, Catálogos, Despachos, Respaldo, Auditoría");
            }
        }
        return sb.ToString();
    }

    // ═════════════════════════ Consultas de datos ═══════════════════════════

    private IQueryable<Expediente> ExpedientesVisibles(JarvisContext ctx)
    {
        var query = _db.Expedientes.AsNoTracking().Where(e => e.Activo);
        if (!ctx.IsAdmin)
        {
            query = query.Where(e => e.IdUsuarioCreador == ctx.UserId!.Value);
        }

        return query;
    }

    private async Task<JarvisAskResponse> ResumenExpedientes(JarvisContext ctx, CancellationToken ct)
    {
        var ambito = ctx.IsAdmin ? "en el sistema" : "tuyos";
        var porEstado = await ExpedientesVisibles(ctx)
            .GroupBy(e => e.IdEstadoNavigation.NombreEstado)
            .Select(g => new { Estado = g.Key, Total = g.Count() })
            .OrderByDescending(g => g.Total)
            .ToListAsync(ct);

        var total = porEstado.Sum(g => g.Total);
        if (total == 0)
        {
            return Reply($"No encontré expedientes activos {ambito}.",
                enlaces: new() { new JarvisLink { Texto = "Crear expediente", Url = "/Expedientes/Create" } });
        }

        var sb = new StringBuilder();
        sb.Append($"Hay {total} expediente{Plural(total)} activo{Plural(total)} {ambito}:");
        foreach (var g in porEstado)
        {
            sb.Append($"\n• {g.Estado}: {g.Total}");
        }

        var recientes = await ExpedientesVisibles(ctx)
            .OrderByDescending(e => e.FechaRegistro)
            .Take(3)
            .Select(e => new { e.IdExpediente, e.CodigoExpediente })
            .ToListAsync(ct);

        var enlaces = recientes
            .Select(e => new JarvisLink { Texto = e.CodigoExpediente, Url = $"/Expedientes/Details/{e.IdExpediente}" })
            .ToList();
        enlaces.Add(new JarvisLink { Texto = "Ver todos", Url = "/Expedientes" });

        return Reply(sb.ToString(), enlaces,
            sugerencias: new() { "Documentos pendientes", "Próximas audiencias" });
    }

    private async Task<JarvisAskResponse?> BuscarExpedientes(JarvisContext ctx, string texto, CancellationToken ct)
    {
        var termino = ExtraerTerminoBusqueda(texto);
        if (string.IsNullOrWhiteSpace(termino))
        {
            return null;
        }

        var resultados = await ExpedientesVisibles(ctx)
            .Where(e => EF.Functions.Like(e.CodigoExpediente, $"%{termino}%")
                || (e.Descripcion != null && EF.Functions.Like(e.Descripcion, $"%{termino}%")))
            .OrderByDescending(e => e.FechaRegistro)
            .Take(5)
            .Select(e => new
            {
                e.IdExpediente,
                e.CodigoExpediente,
                Estado = e.IdEstadoNavigation.NombreEstado,
            })
            .ToListAsync(ct);

        if (resultados.Count == 0)
        {
            return Reply($"No encontré expedientes que coincidan con «{termino}». Puedes intentar con otro código o usar la búsqueda global.",
                enlaces: new() { new JarvisLink { Texto = "Búsqueda global", Url = $"/Search?q={Uri.EscapeDataString(termino)}" } });
        }

        var sb = new StringBuilder($"Encontré {resultados.Count} resultado{Plural(resultados.Count)} para «{termino}»:");
        foreach (var r in resultados)
        {
            sb.Append($"\n• {r.CodigoExpediente} — {r.Estado}");
        }

        var enlaces = resultados
            .Select(r => new JarvisLink { Texto = r.CodigoExpediente, Url = $"/Expedientes/Details/{r.IdExpediente}" })
            .ToList();

        return Reply(sb.ToString(), enlaces);
    }

    private async Task<JarvisAskResponse> Documentos(JarvisContext ctx, string texto, CancellationToken ct)
    {
        // Documentos en cola de aprobación.
        if (Contiene(texto, "pendiente", "aprobar", "revision", "cola"))
        {
            var pendientesQuery = _db.DocumentosPendientesAprobacion.AsNoTracking()
                .Where(d => d.Estado == "Pendiente");
            if (!ctx.IsAdmin)
            {
                pendientesQuery = pendientesQuery.Where(d => d.IdUsuarioEnvia == ctx.UserId!.Value);
            }

            var pendientes = await pendientesQuery.CountAsync(ct);
            var ambito = ctx.IsAdmin ? "en el sistema" : "enviados por ti";

            if (pendientes == 0)
            {
                return Reply($"No hay documentos pendientes de aprobación {ambito}. Todo está al día.");
            }

            var enlaces = new List<JarvisLink>
            {
                ctx.IsStaff
                    ? new JarvisLink { Texto = "Revisar pendientes", Url = "/Admin/DocumentosPendientes" }
                    : new JarvisLink { Texto = "Mis documentos", Url = "/Documentos/MisDocumentos" },
            };

            return Reply($"Hay {pendientes} documento{Plural(pendientes)} pendiente{Plural(pendientes)} de aprobación {ambito}.", enlaces);
        }

        // Conteo general de documentos cargados.
        var docsQuery = _db.Documentos.AsNoTracking().Where(d => d.Activo);
        if (!ctx.IsAdmin)
        {
            docsQuery = docsQuery.Where(d => d.IdExpedienteNavigation.IdUsuarioCreador == ctx.UserId!.Value);
        }

        var total = await docsQuery.CountAsync(ct);
        var ultimo = await docsQuery
            .OrderByDescending(d => d.FechaCarga)
            .Select(d => new { d.NombreArchivo, d.FechaCarga, d.IdExpediente })
            .FirstOrDefaultAsync(ct);

        var ambitoDocs = ctx.IsAdmin ? "en el sistema" : "en tus expedientes";
        if (total == 0 || ultimo is null)
        {
            return Reply($"Aún no hay documentos cargados {ambitoDocs}.");
        }

        return Reply(
            $"Hay {total} documento{Plural(total)} {ambitoDocs}. El más reciente es «{ultimo.NombreArchivo}», cargado el {ultimo.FechaCarga.ToString("d 'de' MMMM yyyy", Es)}.",
            enlaces: new() { new JarvisLink { Texto = "Ver expediente", Url = $"/Expedientes/Details/{ultimo.IdExpediente}" } },
            sugerencias: new() { "Documentos pendientes", "¿Cómo subo un documento?" });
    }

    private async Task<JarvisAskResponse> Notificaciones(JarvisContext ctx, CancellationToken ct)
    {
        var sinLeer = await _db.Notificaciones.AsNoTracking()
            .Where(n => n.IdUsuario == ctx.UserId!.Value && !n.Leida)
            .OrderByDescending(n => n.FechaCreacion)
            .Take(3)
            .Select(n => new { n.Titulo, n.FechaCreacion })
            .ToListAsync(ct);

        var totalSinLeer = await _db.Notificaciones.AsNoTracking()
            .CountAsync(n => n.IdUsuario == ctx.UserId!.Value && !n.Leida, ct);

        if (totalSinLeer == 0)
        {
            return Reply("No tienes notificaciones sin leer. Estás al día.");
        }

        var sb = new StringBuilder($"Tienes {totalSinLeer} notificación{(totalSinLeer == 1 ? string.Empty : "es")} sin leer.");
        if (sinLeer.Count > 0)
        {
            sb.Append(" Las más recientes:");
            foreach (var n in sinLeer)
            {
                sb.Append($"\n• {n.Titulo} ({n.FechaCreacion.ToString("d MMM", Es)})");
            }
        }

        sb.Append("\nPuedes verlas en la campanita de la barra superior.");
        return Reply(sb.ToString());
    }

    private async Task<JarvisAskResponse> Agenda(JarvisContext ctx, CancellationToken ct)
    {
        var ahora = DateTime.Now;

        var eventos = await _db.EventosCalendario.AsNoTracking()
            .Where(e => e.IdUsuario == ctx.UserId!.Value && e.Activo && e.FechaInicio >= ahora)
            .OrderBy(e => e.FechaInicio)
            .Take(3)
            .Select(e => new { e.Titulo, e.FechaInicio, e.Tipo })
            .ToListAsync(ct);

        var audiencias = await ExpedientesVisibles(ctx)
            .Where(e => e.FechaAudiencia != null && e.FechaAudiencia >= ahora)
            .OrderBy(e => e.FechaAudiencia)
            .Take(3)
            .Select(e => new { e.CodigoExpediente, e.FechaAudiencia })
            .ToListAsync(ct);

        if (eventos.Count == 0 && audiencias.Count == 0)
        {
            return Reply("No tienes eventos ni audiencias próximas en el calendario.",
                enlaces: new() { new JarvisLink { Texto = "Abrir calendario", Url = "/Calendario" } });
        }

        var sb = new StringBuilder("Esto es lo próximo en tu agenda:");
        foreach (var a in audiencias)
        {
            sb.Append($"\n• Audiencia del expediente {a.CodigoExpediente}: {a.FechaAudiencia!.Value.ToString("dddd d 'de' MMMM, HH:mm", Es)}");
        }

        foreach (var e in eventos)
        {
            sb.Append($"\n• {e.Tipo}: «{e.Titulo}» el {e.FechaInicio.ToString("dddd d 'de' MMMM, HH:mm", Es)}");
        }

        return Reply(sb.ToString(),
            enlaces: new() { new JarvisLink { Texto = "Abrir calendario", Url = "/Calendario" } });
    }

    private async Task<JarvisAskResponse> Pagos(JarvisContext ctx, CancellationToken ct)
    {
        var pagosQuery = _db.Pagos.AsNoTracking().Where(p => p.Activo);
        if (!ctx.IsAdmin)
        {
            pagosQuery = pagosQuery.Where(p => p.IdExpedienteNavigation.IdUsuarioCreador == ctx.UserId!.Value);
        }

        var total = await pagosQuery.CountAsync(ct);
        if (total == 0)
        {
            return Reply(ctx.IsAdmin
                ? "No hay pagos registrados en el sistema."
                : "No tienes pagos registrados en tus expedientes.");
        }

        var monto = await pagosQuery.SumAsync(p => p.Monto, ct);
        var ambito = ctx.IsAdmin ? "registrados en el sistema" : "en tus expedientes";
        return Reply($"Hay {total} pago{Plural(total)} {ambito}, por un monto total de S/ {monto:N2}.");
    }

    private async Task<JarvisAskResponse> Usuarios(JarvisContext ctx, CancellationToken ct)
    {
        if (!ctx.IsAdmin)
        {
            return Reply("La información de usuarios solo está disponible para administradores.");
        }

        var porRol = await _db.Usuarios.AsNoTracking()
            .Where(u => u.Activo)
            .GroupBy(u => u.IdRolNavigation.NombreRol)
            .Select(g => new { Rol = g.Key, Total = g.Count() })
            .ToListAsync(ct);

        var total = porRol.Sum(g => g.Total);
        var sb = new StringBuilder($"Hay {total} usuario{Plural(total)} activo{Plural(total)}:");
        foreach (var g in porRol.OrderByDescending(g => g.Total))
        {
            sb.Append($"\n• {g.Rol}: {g.Total}");
        }

        return Reply(sb.ToString(),
            enlaces: new() { new JarvisLink { Texto = "Gestionar usuarios", Url = "/Usuarios" } });
    }

    // ═════════════════════════ Guías y páginas ══════════════════════════════

    private JarvisAskResponse? BuscarGuia(string texto, JarvisContext ctx)
    {
        var esComo = Contiene(texto, "como ", "de que forma", "donde puedo", "donde se");

        if (esComo && Contiene(texto, "crear", "creo", "registrar", "nuevo") && Contiene(texto, "expedient"))
        {
            return Reply("Para crear un expediente:\n1. Ve a «Expedientes» y pulsa «Nuevo expediente».\n2. Completa el código, tipo, descripción y los datos de los cónyuges.\n3. Guarda y luego podrás adjuntar los documentos requeridos.",
                enlaces: new() { new JarvisLink { Texto = "Crear expediente", Url = "/Expedientes/Create" } });
        }

        if (esComo && Contiene(texto, "subir", "subo", "cargar", "adjuntar", "enviar") && Contiene(texto, "document", "archivo"))
        {
            return Reply("Para subir un documento:\n1. Ve a «Enviar documento» (o ábrelo desde el expediente).\n2. Elige el expediente, el tipo de documento y selecciona el archivo (PDF o imagen).\n3. El documento queda pendiente hasta que un administrador lo apruebe; recibirás una notificación con el resultado.",
                enlaces: new()
                {
                    new JarvisLink { Texto = "Enviar documento", Url = "/Documentos/EnviarDocumento" },
                    new JarvisLink { Texto = "Mis documentos", Url = "/Documentos/MisDocumentos" },
                });
        }

        if (esComo && Contiene(texto, "contrasena", "password", "clave"))
        {
            return Reply("Para cambiar tu contraseña ve a «Seguridad» en la barra superior. Si la olvidaste, usa «¿Olvidaste tu contraseña?» en la pantalla de inicio de sesión para recibir un enlace de recuperación.",
                enlaces: new() { new JarvisLink { Texto = "Seguridad de la cuenta", Url = "/Account/TwoFactor" } });
        }

        if (Contiene(texto, "dos pasos", "2fa", "dos factores", "autenticacion", "totp", "verificacion"))
        {
            return Reply("La verificación en dos pasos (2FA) añade un código temporal al inicio de sesión. Actívala en «Seguridad»: escanea el código QR con una app como Google Authenticator y confirma con el código de 6 dígitos.",
                enlaces: new() { new JarvisLink { Texto = "Configurar 2FA", Url = "/Account/TwoFactor" } });
        }

        if (Contiene(texto, "tema oscuro", "modo oscuro", "tema claro", "modo claro", "cambiar tema", "dark mode"))
        {
            return Reply("Puedes alternar entre modo claro y oscuro con el botón de luna/sol en la barra superior. Tu preferencia se guarda en este navegador.");
        }

        if (esComo && Contiene(texto, "calendario", "evento", "recordatorio", "audiencia"))
        {
            return Reply("En el «Calendario» puedes ver tus audiencias y crear recordatorios, reuniones o plazos. Haz clic en un día para agregar un evento y asígnale un expediente si corresponde.",
                enlaces: new() { new JarvisLink { Texto = "Abrir calendario", Url = "/Calendario" } });
        }

        if (Contiene(texto, "que es breaksystem", "para que sirve el sistema", "de que trata", "sobre el sistema"))
        {
            return Reply("BreakSystem es un sistema de gestión de expedientes de divorcio: registra expedientes con sus cónyuges, documentos, pagos e historial; gestiona la aprobación de documentos; programa audiencias en el calendario y envía notificaciones en tiempo real.",
                sugerencias: SugerenciasBase(ctx));
        }

        return null;
    }

    private static JarvisAskResponse DescribirPagina(string? path)
    {
        var p = (path ?? "/").ToLowerInvariant();

        string descripcion = p switch
        {
            _ when p.StartsWith("/expedientes/create") => "Estás en el formulario de creación de expedientes: aquí registras un nuevo expediente con su código, tipo y cónyuges.",
            _ when p.StartsWith("/expedientes/details") => "Estás viendo el detalle de un expediente: datos generales, cónyuges, documentos, pagos e historial de cambios.",
            _ when p.StartsWith("/expedientes") => "Estás en el listado de expedientes. Puedes filtrar, buscar y abrir cada expediente para ver su detalle.",
            _ when p.StartsWith("/calendario") => "Estás en el calendario: aquí se muestran audiencias y eventos. Haz clic en un día para crear un recordatorio.",
            _ when p.StartsWith("/admin") => "Estás en el panel de administración, con métricas y accesos a la gestión del sistema.",
            _ when p.StartsWith("/usuarios") => "Estás en la gestión de usuarios: crear, editar y activar/desactivar cuentas del sistema.",
            _ when p.StartsWith("/documentos") => "Estás en la sección de documentos, donde se revisan y aprueban los archivos enviados.",
            _ when p.StartsWith("/notificaciones") => "Estás en tus notificaciones del sistema.",
            _ when p.StartsWith("/account") => "Estás en la configuración de tu cuenta (inicio de sesión, seguridad o recuperación de contraseña).",
            _ when p.StartsWith("/search") => "Estás en la búsqueda global de expedientes.",
            _ when p.StartsWith("/home/contactanos") => "Estás en la página de contacto de BreakSystem.",
            _ => "Estás en la página de inicio de BreakSystem.",
        };

        return new JarvisAskResponse { Respuesta = descripcion };
    }

    private static JarvisAskResponse QuienSoy(JarvisContext ctx)
    {
        if (!ctx.IsAuthenticated)
        {
            return Reply("Aún no has iniciado sesión, así que no sé quién eres. Inicia sesión y podré decirte tu rol y tus datos.",
                enlaces: new() { new JarvisLink { Texto = "Iniciar sesión", Url = "/Account/Login" } });
        }

        var rol = ctx.IsAdmin ? "Administrador" : ctx.IsStaff ? "Asistente" : "Usuario";
        return Reply($"Has iniciado sesión como {ctx.UserName} con rol de {rol}.",
            enlaces: new() { new JarvisLink { Texto = "Seguridad de la cuenta", Url = "/Account/TwoFactor" } });
    }

    private static JarvisAskResponse Capacidades(JarvisContext ctx)
    {
        var sb = new StringBuilder("Soy Jarvis, el asistente de BreakSystem. Puedo ayudarte con:");
        sb.Append("\n• Expedientes: cuántos hay, su estado y búsqueda por código.");
        sb.Append("\n• Documentos: cargados y pendientes de aprobación.");
        sb.Append("\n• Agenda: próximas audiencias y eventos del calendario.");
        sb.Append("\n• Notificaciones sin leer y pagos registrados.");
        sb.Append("\n• Guías: cómo crear expedientes, subir documentos, activar 2FA y más.");

        return new JarvisAskResponse
        {
            Respuesta = sb.ToString(),
            Sugerencias = SugerenciasBase(ctx),
        };
    }

    private static JarvisAskResponse ListarApartados(JarvisContext ctx)
    {
        if (!ctx.IsAuthenticated)
        {
            return Reply(
                "Sin iniciar sesión solo puedes ver el inicio y contacto. Tras entrar tendrás acceso a tu panel y expedientes.",
                enlaces: new()
                {
                    new JarvisLink { Texto = "Iniciar sesión", Url = "/Account/Login" },
                    new JarvisLink { Texto = "Contacto", Url = "/Home/Contactanos" },
                },
                sugerencias: new() { "¿Qué es BreakSystem?", "¿Cómo creo un expediente?" });
        }

        var sb = new StringBuilder("Estos son los apartados disponibles para ti en el menú:");
        var enlaces = new List<JarvisLink>
        {
            new() { Texto = "Panel", Url = "/Home" },
        };

        if (ctx.IsCliente && !ctx.IsStaff)
        {
            sb.Append("\n• Mi portal — resumen de tu actividad");
            sb.Append("\n• Mis expedientes — trámites asignados");
            sb.Append("\n• Subir documento — enviar archivos");
            sb.Append("\n• Mis envíos — estado de tus documentos");
            enlaces.AddRange(new[]
            {
                new JarvisLink { Texto = "Mi portal", Url = "/Cliente" },
                new JarvisLink { Texto = "Mis expedientes", Url = "/Expedientes" },
                new JarvisLink { Texto = "Subir documento", Url = "/Documentos/EnviarDocumento" },
                new JarvisLink { Texto = "Mis envíos", Url = "/Documentos/MisDocumentos" },
            });
        }
        else if (ctx.IsStaff)
        {
            sb.Append("\n• Expedientes — gestión de casos");
            sb.Append("\n• Documentos — envío y revisión");
            sb.Append("\n• Calendario — audiencias y recordatorios");
            sb.Append("\n• Pagos — registro de aranceles");
            sb.Append("\n• Estadísticas — indicadores del sistema");
            sb.Append("\n• Búsqueda global — localizar expedientes");
            enlaces.AddRange(new[]
            {
                new JarvisLink { Texto = "Expedientes", Url = "/Expedientes" },
                new JarvisLink { Texto = "Documentos", Url = "/Documentos/EnviarDocumento" },
                new JarvisLink { Texto = "Calendario", Url = "/Calendario" },
                new JarvisLink { Texto = "Pagos", Url = "/Pagos" },
                new JarvisLink { Texto = "Estadísticas", Url = "/Admin" },
            });

            if (ctx.IsAdmin)
            {
                sb.Append("\n• Administración — usuarios, catálogos, respaldos y auditoría");
                enlaces.AddRange(new[]
                {
                    new JarvisLink { Texto = "Usuarios", Url = "/Usuarios" },
                    new JarvisLink { Texto = "Catálogos", Url = "/Catalogos" },
                    new JarvisLink { Texto = "Auditoría", Url = "/Auditoria" },
                });
            }
        }

        sb.Append("\n• Mi perfil y seguridad — menú de tu usuario (arriba a la derecha)");
        sb.Append("\n• Notificaciones — campana en la barra superior");

        return Reply(sb.ToString(), enlaces,
            sugerencias: new() { "¿Cuántos expedientes hay?", "Documentos pendientes", "¿Dónde estoy?" });
    }

    // ═════════════════════════ Utilidades ═══════════════════════════════════

    private static List<string> SugerenciasBase(JarvisContext ctx) => ctx.IsAuthenticated
        ? new List<string> { "¿Qué apartados tengo?", "¿Cuántos expedientes hay?", "Documentos pendientes", "Próximas audiencias" }
        : new List<string> { "¿Qué es BreakSystem?", "¿Qué puedes hacer?", "¿Cómo creo un expediente?" };

    private static JarvisAskResponse Reply(string respuesta, List<JarvisLink>? enlaces = null, List<string>? sugerencias = null) => new()
    {
        Respuesta = respuesta,
        Enlaces = enlaces ?? new(),
        Sugerencias = sugerencias ?? new(),
    };

    private static bool EsSaludo(string texto) =>
        texto is "hola" or "buenas" or "hey" or "hi" or "hello" or "jarvis"
        || texto.StartsWith("hola ") || texto.StartsWith("buenos dias") || texto.StartsWith("buenas tardes")
        || texto.StartsWith("buenas noches") || texto.StartsWith("hey ") || texto.StartsWith("saludos");

    private static bool Contiene(string texto, params string[] terminos) =>
        terminos.Any(t => texto.Contains(t, StringComparison.Ordinal));

    private static string Plural(int n) => n == 1 ? string.Empty : "s";

    private static string PrimerNombre(string nombre)
    {
        var idx = nombre.IndexOf(' ');
        return idx > 0 ? nombre[..idx] : nombre;
    }

    /// <summary>Extrae el término de búsqueda quitando palabras de relleno comunes.</summary>
    private static string? ExtraerTerminoBusqueda(string texto)
    {
        var relleno = new HashSet<string>
        {
            "busca", "buscar", "buscame", "encuentra", "encuentrame", "el", "la", "los", "las",
            "un", "una", "de", "del", "con", "codigo", "numero", "expediente", "expedientes",
            "quiero", "ver", "muestrame", "muestra", "dame", "informacion", "sobre", "por", "favor",
            "que", "cual", "es", "estado", "mi", "mis",
        };

        var palabras = texto
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.Length > 1 && !relleno.Contains(p))
            .ToList();

        return palabras.Count == 0 ? null : string.Join(' ', palabras);
    }

    /// <summary>Minúsculas y sin tildes para comparar de forma robusta.</summary>
    private static string Normalize(string input)
    {
        var formD = (input ?? string.Empty).Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
