using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services;

/// <summary>
/// Carga expedientes, pagos, cónyuges, documentos y usuarios de demostración
/// para exposiciones y pruebas del sistema (datos ficticios).
/// </summary>
public class DemoDataSeeder
{
    private const string DemoMarker = "[DEMO]";
    private const int TenantId = 1;

    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<DemoDataSeeder> _logger;

    public DemoDataSeeder(
        ApplicationDbContext db,
        IConfiguration config,
        ILogger<DemoDataSeeder> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        if (!_config.GetValue("DemoSeed:Enabled", false))
        {
            return;
        }

        if (!await _db.Database.CanConnectAsync())
        {
            return;
        }

        if (await _db.Expedientes.AnyAsync(e =>
                e.Descripcion != null && e.Descripcion.Contains(DemoMarker)))
        {
            _logger.LogDebug("Datos de demostración ya presentes; se omite la semilla.");
            return;
        }

        try
        {
            var catalogos = await CargarCatalogosAsync();
            if (catalogos is null)
            {
                _logger.LogWarning("No se pudieron cargar catálogos para la semilla demo.");
                return;
            }

            var adminId = await _db.Usuarios
                .Where(u => u.Activo && u.IdRolNavigation.NombreRol == RoleNames.Administrador)
                .Select(u => u.IdUsuario)
                .FirstOrDefaultAsync();

            if (adminId == 0)
            {
                _logger.LogWarning("No hay administrador activo; se omite la semilla demo.");
                return;
            }

            var password = _config["DemoSeed:Password"] ?? "Demo#2026";
            var hasher = new PasswordHasher<Usuario>();

            var asistente = await CrearUsuarioSiFaltaAsync(
                hasher, password, catalogos.RolAsistente,
                "Lucía Mendoza", "asistente@demo.local");

            var clienteMaria = await CrearUsuarioSiFaltaAsync(
                hasher, password, catalogos.RolCliente,
                "María García Pérez", "maria.garcia@demo.local");

            var clienteCarlos = await CrearUsuarioSiFaltaAsync(
                hasher, password, catalogos.RolCliente,
                "Carlos López Ruiz", "carlos.lopez@demo.local");

            var clienteAna = await CrearUsuarioSiFaltaAsync(
                hasher, password, catalogos.RolCliente,
                "Ana Torres Vidal", "ana.torres@demo.local");

            var hoy = DateTime.Now;
            var expedientes = new List<(Expediente Exp, Conyuge[] Conyuges, PagoDef[] Pagos, DocDef[] Docs, int? ClienteId)>
            {
                (
                    CrearExpediente("EXP-2026-101", catalogos, adminId,
                        "Divorcio rápido por mutuo acuerdo — pareja sin hijos menores. " + DemoMarker,
                        catalogos.TipoDivorcioRapido, catalogos.EstadoActivo,
                        hoy.AddMonths(-2), hoy.AddDays(8), null, null,
                        new DateOnly(2015, 6, 12), clienteMaria.IdUsuario),
                    [
                        Conyuge("María García Pérez", "71234501", new DateOnly(1988, 3, 15), "Av. Larco 450, Miraflores", "maria.garcia@demo.local"),
                        Conyuge("Carlos López Ruiz", "72345601", new DateOnly(1986, 11, 22), "Av. Larco 450, Miraflores", "carlos.lopez@demo.local"),
                    ],
                    [
                        Pago("Tasa judicial", 85.00m, "VCH-2026-00101", hoy.AddMonths(-2)),
                        Pago("Honorarios profesionales", 1200.00m, "VCH-2026-00102", hoy.AddMonths(-1)),
                    ],
                    [
                        Doc("Solicitud de divorcio.pdf", "Solicitud"),
                        Doc("Acta matrimonio_Garcia-Lopez.pdf", "Acta de matrimonio"),
                        Doc("DNI_conyuges.pdf", "DNI de cónyuges"),
                    ],
                    clienteMaria.IdUsuario
                ),
                (
                    CrearExpediente("EXP-2026-102", catalogos, asistente.IdUsuario,
                        "Divorcio notarial en trámite — documentación completa. " + DemoMarker,
                        catalogos.TipoDivorcioNotarial, catalogos.EstadoEnProceso,
                        hoy.AddMonths(-4), hoy.AddDays(21), hoy.AddMonths(-1), null,
                        new DateOnly(2010, 9, 5), clienteAna.IdUsuario),
                    [
                        Conyuge("Ana Torres Vidal", "73456701", new DateOnly(1990, 7, 8), "Calle Los Pinos 128, San Isidro", "ana.torres@demo.local"),
                        Conyuge("Luis Ramírez Soto", "74567801", new DateOnly(1989, 1, 30), "Calle Los Pinos 128, San Isidro", "luis.ramirez@demo.local"),
                    ],
                    [
                        Pago("Tasa judicial", 85.00m, "VCH-2026-00201", hoy.AddMonths(-4)),
                        Pago("Honorarios profesionales", 1500.00m, "VCH-2026-00202", hoy.AddMonths(-3)),
                        Pago("Arancel notarial", 320.00m, "VCH-2026-00203", hoy.AddMonths(-2)),
                        Pago("Gastos procesales / copias", 45.50m, "VCH-2026-00204", hoy.AddMonths(-2)),
                    ],
                    [
                        Doc("Solicitud_Torres-Ramirez.pdf", "Solicitud"),
                        Doc("Acta_matrimonio.pdf", "Acta de matrimonio"),
                        Doc("Declaracion_jurada.pdf", "Declaración jurada"),
                        Doc("Comprobante_tasa.pdf", "Comprobante de pago"),
                    ],
                    clienteAna.IdUsuario
                ),
                (
                    CrearExpediente("EXP-2026-103", catalogos, adminId,
                        "Separación convencional — pendiente de pago inicial. " + DemoMarker,
                        catalogos.TipoSeparacion, catalogos.EstadoActivo,
                        hoy.AddDays(-15), null, null, null,
                        new DateOnly(2018, 4, 20), null),
                    [
                        Conyuge("Patricia Quispe Flores", "75678901", new DateOnly(1992, 12, 3), "Jr. Huancavelica 890, Lima", "pquispe@demo.local"),
                        Conyuge("Jorge Mendoza Castro", "76789001", new DateOnly(1991, 5, 17), "Jr. Huancavelica 890, Lima", "jmendoza@demo.local"),
                    ],
                    Array.Empty<PagoDef>(),
                    [
                        Doc("Solicitud_separacion.pdf", "Solicitud"),
                    ],
                    null
                ),
                (
                    CrearExpediente("EXP-2026-104", catalogos, asistente.IdUsuario,
                        "Tenencia y alimentos — menor de 8 años. " + DemoMarker,
                        catalogos.TipoTenencia, catalogos.EstadoEnProceso,
                        hoy.AddMonths(-3), hoy.AddDays(14), null, null,
                        null, clienteCarlos.IdUsuario),
                    [
                        Conyuge("Carlos López Ruiz", "72345602", new DateOnly(1986, 11, 22), "Av. Brasil 2200, Magdalena", "carlos.lopez@demo.local"),
                        Conyuge("Rosa Delgado Vega", "77890101", new DateOnly(1987, 8, 9), "Av. Brasil 2200, Magdalena", "rdelgado@demo.local"),
                    ],
                    [
                        Pago("Tasa judicial", 85.00m, "VCH-2026-00401", hoy.AddMonths(-3)),
                        Pago("Honorarios profesionales", 800.00m, "VCH-2026-00402", hoy.AddMonths(-2)),
                    ],
                    [
                        Doc("Demanda_tenencia.pdf", "Demanda de divorcio"),
                        Doc("Partida_nacimiento_menor.pdf", "Partida de nacimiento"),
                        Doc("Convenio_alimentos_borrador.pdf", "Convenio de alimentos"),
                    ],
                    clienteCarlos.IdUsuario
                ),
                (
                    CrearExpediente("EXP-2026-105", catalogos, adminId,
                        "Divorcio judicial concluido — sentencia firme. " + DemoMarker,
                        catalogos.TipoDivorcioJudicial, catalogos.EstadoCerrado,
                        hoy.AddMonths(-8), hoy.AddMonths(-5), hoy.AddMonths(-4), hoy.AddMonths(-3),
                        new DateOnly(2008, 2, 14), null),
                    [
                        Conyuge("Elena Vargas Ortiz", "78901201", new DateOnly(1983, 6, 25), "Calle Las Begonias 340, Surco", "evargas@demo.local"),
                        Conyuge("Miguel Herrera Paz", "79012301", new DateOnly(1981, 10, 11), "Calle Las Begonias 340, Surco", "mherrera@demo.local"),
                    ],
                    [
                        Pago("Tasa judicial", 85.00m, "VCH-2026-00501", hoy.AddMonths(-8)),
                        Pago("Honorarios profesionales", 2200.00m, "VCH-2026-00502", hoy.AddMonths(-7)),
                        Pago("Gastos procesales / copias", 120.00m, "VCH-2026-00503", hoy.AddMonths(-6)),
                    ],
                    [
                        Doc("Resolucion_judicial_firme.pdf", "Resolución judicial"),
                        Doc("Acta_matrimonio_Vargas-Herrera.pdf", "Acta de matrimonio"),
                    ],
                    null
                ),
                (
                    CrearExpediente("EXP-2026-106", catalogos, asistente.IdUsuario,
                        "Liquidación de bienes — expediente archivado. " + DemoMarker,
                        catalogos.TipoLiquidacion, catalogos.EstadoArchivado,
                        hoy.AddMonths(-14), null, hoy.AddMonths(-12), hoy.AddMonths(-10),
                        new DateOnly(2005, 11, 30), null),
                    [
                        Conyuge("Silvia Rojas Campos", "70123401", new DateOnly(1979, 4, 2), "Av. Javier Prado 1800, La Molina", "srojas@demo.local"),
                        Conyuge("Fernando Castillo Núñez", "70234501", new DateOnly(1977, 9, 18), "Av. Javier Prado 1800, La Molina", "fcastillo@demo.local"),
                    ],
                    [
                        Pago("Honorarios profesionales", 3500.00m, "VCH-2026-00601", hoy.AddMonths(-13)),
                        Pago("Otros", 250.00m, "VCH-2026-00602", hoy.AddMonths(-12)),
                    ],
                    [
                        Doc("Inventario_bienes.pdf", "Otros"),
                    ],
                    null
                ),
                (
                    CrearExpediente("EXP-2026-107", catalogos, adminId,
                        "Régimen de visitas — audiencia programada mañana. " + DemoMarker,
                        catalogos.TipoVisitas, catalogos.EstadoActivo,
                        hoy.AddMonths(-1), hoy.AddDays(1), null, null,
                        null, clienteMaria.IdUsuario),
                    [
                        Conyuge("María García Pérez", "71234502", new DateOnly(1988, 3, 15), "Av. Arequipa 520, Lima", "maria.garcia@demo.local"),
                        Conyuge("Pedro Salinas Mejía", "71345601", new DateOnly(1985, 12, 1), "Av. Arequipa 520, Lima", "psalinas@demo.local"),
                    ],
                    [
                        Pago("Tasa judicial", 85.00m, "VCH-2026-00701", hoy.AddDays(-20)),
                    ],
                    [
                        Doc("Convenio_visitas.pdf", "Convenio de tenencia"),
                    ],
                    clienteMaria.IdUsuario
                ),
            };

            foreach (var item in expedientes)
            {
                _db.Expedientes.Add(item.Exp);
                await _db.SaveChangesAsync();

                foreach (var c in item.Conyuges)
                {
                    c.IdExpediente = item.Exp.IdExpediente;
                    _db.Conyuges.Add(c);
                }

                foreach (var p in item.Pagos)
                {
                    if (!catalogos.TiposPago.TryGetValue(p.TipoNombre, out var idTipo))
                    {
                        continue;
                    }

                    _db.Pagos.Add(new Pago
                    {
                        IdExpediente = item.Exp.IdExpediente,
                        IdTipoPago = idTipo,
                        Monto = p.Monto,
                        CodigoVoucher = p.Voucher,
                        FechaPago = p.Fecha,
                        Activo = true,
                    });
                }

                foreach (var d in item.Docs)
                {
                    if (!catalogos.TiposDocumento.TryGetValue(d.TipoNombre, out var idTipo))
                    {
                        continue;
                    }

                    _db.Documentos.Add(new Documento
                    {
                        IdExpediente = item.Exp.IdExpediente,
                        IdTipoDocumento = idTipo,
                        NombreArchivo = d.Nombre,
                        RutaArchivo = $"demo/expedientes/{item.Exp.CodigoExpediente}/{d.Nombre}",
                        FechaCarga = item.Exp.FechaRegistro.AddDays(2),
                        Activo = true,
                    });
                }

                _db.Historiales.Add(new Historiale
                {
                    IdExpediente = item.Exp.IdExpediente,
                    IdUsuario = item.Exp.IdUsuarioCreador,
                    Accion = "Expediente de demostración creado",
                    Fecha = item.Exp.FechaRegistro,
                });

                if (item.Exp.FechaAudiencia.HasValue)
                {
                    _db.Historiales.Add(new Historiale
                    {
                        IdExpediente = item.Exp.IdExpediente,
                        IdUsuario = adminId,
                        Accion = $"Audiencia programada para {item.Exp.FechaAudiencia:dd/MM/yyyy HH:mm}",
                        Fecha = item.Exp.FechaRegistro.AddDays(5),
                    });
                }

                _db.AuditoriaGlobal.Add(new AuditoriaGlobal
                {
                    IdUsuario = item.Exp.IdUsuarioCreador,
                    IdExpediente = item.Exp.IdExpediente,
                    Modulo = "Expedientes",
                    Accion = $"Alta de expediente demo {item.Exp.CodigoExpediente}",
                    Detalle = "Registro generado automáticamente para demostración del sistema.",
                    Fecha = item.Exp.FechaRegistro,
                });

                await _db.SaveChangesAsync();
            }

            var exp101 = expedientes[0].Exp;
            var exp102 = expedientes[1].Exp;

            _db.DocumentosPendientesAprobacion.AddRange(
                new DocumentoPendienteAprobacion
                {
                    IdExpediente = exp101.IdExpediente,
                    IdTipoExpediente = exp101.IdTipoExpediente,
                    IdTipoDocumento = catalogos.TiposDocumento["Declaración jurada"],
                    NumeroExpediente = exp101.CodigoExpediente,
                    NombreArchivo = "Declaracion_jurada_firmada.pdf",
                    RutaArchivo = $"demo/pendientes/{exp101.CodigoExpediente}/declaracion.pdf",
                    UrlArchivo = "/Documentos/Descargar/0",
                    ObservacionesUsuario = "Adjunto declaración jurada firmada ante notario.",
                    Estado = "Pendiente",
                    FechaSubida = hoy.AddDays(-3),
                    IdUsuarioEnvia = clienteMaria.IdUsuario,
                },
                new DocumentoPendienteAprobacion
                {
                    IdExpediente = exp102.IdExpediente,
                    IdTipoExpediente = exp102.IdTipoExpediente,
                    IdTipoDocumento = catalogos.TiposDocumento["Poder notarial"],
                    NumeroExpediente = exp102.CodigoExpediente,
                    NombreArchivo = "Poder_notarial.pdf",
                    RutaArchivo = $"demo/pendientes/{exp102.CodigoExpediente}/poder.pdf",
                    UrlArchivo = "/Documentos/Descargar/0",
                    ObservacionesUsuario = "Poder para representación en sede notarial.",
                    Estado = "En revisión",
                    FechaSubida = hoy.AddDays(-7),
                    IdUsuarioEnvia = clienteAna.IdUsuario,
                },
                new DocumentoPendienteAprobacion
                {
                    IdExpediente = exp101.IdExpediente,
                    IdTipoExpediente = exp101.IdTipoExpediente,
                    IdTipoDocumento = catalogos.TiposDocumento["Comprobante de pago"],
                    NumeroExpediente = exp101.CodigoExpediente,
                    NombreArchivo = "Voucher_tasa_extra.pdf",
                    RutaArchivo = $"demo/pendientes/{exp101.CodigoExpediente}/voucher.pdf",
                    UrlArchivo = "/Documentos/Descargar/0",
                    ObservacionesInternas = "Voucher verificado manualmente.",
                    Estado = "Aprobado",
                    FechaSubida = hoy.AddDays(-10),
                    IdUsuarioEnvia = clienteMaria.IdUsuario,
                });

            _db.EventosCalendario.AddRange(
                new EventoCalendario
                {
                    IdUsuario = adminId,
                    IdExpediente = exp101.IdExpediente,
                    Titulo = "Audiencia divorcio García-López",
                    Descripcion = "Sala 3 — Juzgado de Familia",
                    FechaInicio = exp101.FechaAudiencia!.Value,
                    FechaFin = exp101.FechaAudiencia.Value.AddHours(1),
                    Tipo = "Audiencia",
                    Color = "#dc2626",
                    Activo = true,
                },
                new EventoCalendario
                {
                    IdUsuario = asistente.IdUsuario,
                    IdExpediente = expedientes[3].Exp.IdExpediente,
                    Titulo = "Revisión convenio alimentos",
                    Descripcion = "Reunión con cliente Carlos López",
                    FechaInicio = hoy.AddDays(3).Date.AddHours(10),
                    FechaFin = hoy.AddDays(3).Date.AddHours(11),
                    Tipo = "Reunion",
                    Color = "#2563eb",
                    Activo = true,
                },
                new EventoCalendario
                {
                    IdUsuario = adminId,
                    Titulo = "Plazo presentación memorial",
                    Descripcion = "Expediente EXP-2026-103",
                    FechaInicio = hoy.AddDays(5).Date.AddHours(17),
                    Tipo = "Plazo",
                    Color = "#d97706",
                    Activo = true,
                });

            _db.Notificaciones.AddRange(
                new Notificacion
                {
                    IdUsuario = adminId,
                    Titulo = "Documento pendiente de aprobación",
                    Mensaje = "María García envió una declaración jurada en EXP-2026-101.",
                    Enlace = "/Admin/DocumentosPendientes",
                    Tipo = "DocumentoPendiente",
                    Leida = false,
                    FechaCreacion = hoy.AddDays(-3),
                },
                new Notificacion
                {
                    IdUsuario = adminId,
                    Titulo = "Audiencia próxima",
                    Mensaje = "El expediente EXP-2026-107 tiene audiencia mañana.",
                    Enlace = $"/Expedientes/Details/{expedientes[6].Exp.IdExpediente}",
                    Tipo = "AudienciaProxima",
                    Leida = false,
                    FechaCreacion = hoy.AddDays(-1),
                },
                new Notificacion
                {
                    IdUsuario = clienteMaria.IdUsuario,
                    Titulo = "Documento aprobado",
                    Mensaje = "Su comprobante de pago en EXP-2026-101 fue aprobado.",
                    Tipo = "DocumentoAprobado",
                    Leida = true,
                    FechaCreacion = hoy.AddDays(-9),
                });

            await _db.SaveChangesAsync();

            _logger.LogInformation(
                "Datos de demostración cargados: {Expedientes} expedientes, usuarios demo (@demo.local / {Password}).",
                expedientes.Count,
                password);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudieron cargar los datos de demostración.");
        }
    }

    private async Task<Usuario> CrearUsuarioSiFaltaAsync(
        PasswordHasher<Usuario> hasher,
        string password,
        int idRol,
        string nombre,
        string correo)
    {
        var existente = await _db.Usuarios.FirstOrDefaultAsync(u => u.Correo == correo);
        if (existente is not null)
        {
            return existente;
        }

        var usuario = new Usuario
        {
            Nombre = nombre,
            Correo = correo,
            IdRol = idRol,
            IdTenant = TenantId,
            Activo = true,
            FechaCreacion = DateTime.Now,
            PasswordHash = string.Empty,
        };
        usuario.PasswordHash = hasher.HashPassword(usuario, password);
        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();
        return usuario;
    }

    private static Expediente CrearExpediente(
        string codigo,
        CatalogosDemo catalogos,
        int idCreador,
        string descripcion,
        int idTipo,
        int idEstado,
        DateTime fechaRegistro,
        DateTime? fechaAudiencia,
        DateTime? fechaFundado,
        DateTime? fechaDisolucion,
        DateOnly? fechaMatrimonio,
        int? idCliente)
    {
        return new Expediente
        {
            CodigoExpediente = codigo,
            Descripcion = descripcion,
            FechaRegistro = fechaRegistro,
            IdEstado = idEstado,
            IdTipoExpediente = idTipo,
            IdUsuarioCreador = idCreador,
            IdUsuarioCliente = idCliente,
            IdTenant = TenantId,
            FechaAudiencia = fechaAudiencia,
            FechaFundado = fechaFundado,
            FechaDisolucion = fechaDisolucion,
            FechaMatrimonio = fechaMatrimonio,
            Activo = true,
        };
    }

    private static Conyuge Conyuge(
        string nombres,
        string dni,
        DateOnly nacimiento,
        string direccion,
        string? correo)
    {
        return new Conyuge
        {
            Nombres = nombres,
            Dni = dni,
            FechaNacimiento = nacimiento,
            Direccion = direccion,
            Correo = correo,
            Activo = true,
        };
    }

    private static PagoDef Pago(string tipo, decimal monto, string voucher, DateTime fecha) =>
        new(tipo, monto, voucher, fecha);

    private static DocDef Doc(string nombre, string tipo) => new(nombre, tipo);

    private async Task<CatalogosDemo?> CargarCatalogosAsync()
    {
        var roles = await _db.Roles
            .Where(r => r.Activo)
            .ToDictionaryAsync(r => r.NombreRol, r => r.IdRol);

        if (!roles.ContainsKey(RoleNames.Administrador) ||
            !roles.ContainsKey(RoleNames.Asistente) ||
            !roles.ContainsKey(RoleNames.Cliente))
        {
            return null;
        }

        var estados = await _db.EstadosExpedientes
            .Where(e => e.Activo)
            .ToDictionaryAsync(e => e.NombreEstado, e => e.IdEstado);

        var tiposExp = await _db.TiposExpediente
            .Where(t => t.Activo)
            .ToDictionaryAsync(t => t.Nombre, t => t.IdTipoExpediente);

        var tiposDoc = await _db.TiposDocumentos
            .Where(t => t.Activo)
            .ToDictionaryAsync(t => t.Nombre, t => t.IdTipoDocumento);

        var tiposPago = await _db.TiposPagos
            .ToDictionaryAsync(t => t.Nombre, t => t.IdTipoPago);

        if (!estados.ContainsKey("Activo") ||
            !estados.ContainsKey("En proceso") ||
            !estados.ContainsKey("Cerrado") ||
            !estados.ContainsKey("Archivado"))
        {
            return null;
        }

        return new CatalogosDemo(
            roles[RoleNames.Asistente],
            roles[RoleNames.Cliente],
            estados["Activo"],
            estados["En proceso"],
            estados["Cerrado"],
            estados["Archivado"],
            tiposExp.GetValueOrDefault("Divorcio rápido", tiposExp.Values.First()),
            tiposExp.GetValueOrDefault("Divorcio notarial", tiposExp.Values.First()),
            tiposExp.GetValueOrDefault("Divorcio judicial", tiposExp.Values.First()),
            tiposExp.GetValueOrDefault("Separación convencional", tiposExp.Values.First()),
            tiposExp.GetValueOrDefault("Tenencia y alimentos", tiposExp.Values.First()),
            tiposExp.GetValueOrDefault("Liquidación de bienes", tiposExp.Values.First()),
            tiposExp.GetValueOrDefault("Régimen de visitas", tiposExp.Values.First()),
            tiposDoc,
            tiposPago);
    }

    private sealed record CatalogosDemo(
        int RolAsistente,
        int RolCliente,
        int EstadoActivo,
        int EstadoEnProceso,
        int EstadoCerrado,
        int EstadoArchivado,
        int TipoDivorcioRapido,
        int TipoDivorcioNotarial,
        int TipoDivorcioJudicial,
        int TipoSeparacion,
        int TipoTenencia,
        int TipoLiquidacion,
        int TipoVisitas,
        Dictionary<string, int> TiposDocumento,
        Dictionary<string, int> TiposPago);

    private sealed record PagoDef(string TipoNombre, decimal Monto, string Voucher, DateTime Fecha);

    private sealed record DocDef(string Nombre, string TipoNombre);
}
