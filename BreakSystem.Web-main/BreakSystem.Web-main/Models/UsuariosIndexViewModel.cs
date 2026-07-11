using System;
using System.Collections.Generic;

namespace BreakSystem.Web.Models;

public class UsuariosIndexViewModel
{
    public List<UsuarioRowViewModel> Usuarios { get; set; } = new();

    public int Total { get; set; }
    public int CuentasActivas { get; set; }
    public int CuentasInactivas { get; set; }
    public int EnLineaAhora { get; set; }

    public string? Busqueda { get; set; }
    public string? Rol { get; set; }
    public string? Estado { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 15;
    public int TotalPages { get; set; }

    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
}

public class UsuarioRowViewModel
{
    public required Usuario Usuario { get; set; }
    public bool EstaEnLinea { get; set; }
    public DateTime? UltimaActividadUtc { get; set; }
}
