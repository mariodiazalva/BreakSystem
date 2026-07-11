using System.Text.RegularExpressions;
using BreakSystem.Web.Services.Ai.Dtos;

namespace BreakSystem.Web.Services.Ai;

internal static class DocumentFieldParser
{
    private static readonly Regex DniRegex = new(@"\b(\d{8})\b", RegexOptions.Compiled);
    private static readonly Regex FechaRegex = new(
        @"(\d{1,2})[/.-](\d{1,2})[/.-](\d{2,4})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // El DNI peruano imprime las fechas separadas por espacios: "13 08 1990".
    private static readonly Regex FechaEspaciosRegex = new(
        @"\b(\d{1,2})\s+(\d{1,2})\s+(\d{4})\b",
        RegexOptions.Compiled);

    public static OcrExtractedDataDto Parse(string texto, string? tipoDocumentoHint = null)
    {
        var normalizado = Normalize(texto);
        var mrz = ParseMrz(texto);

        var dto = new OcrExtractedDataDto
        {
            TextoCrudo = texto.Length > 4000 ? texto[..4000] : texto,
            TipoDocumentoDetectado = mrz is not null && string.IsNullOrWhiteSpace(tipoDocumentoHint)
                ? "DNI de cónyuges"
                : DetectarTipo(normalizado, tipoDocumentoHint),
            Dni = mrz?.Dni ?? ExtraerDni(normalizado),
            NombresCompletos = mrz?.Nombres ?? ExtraerNombres(normalizado),
            Direccion = ExtraerDireccion(normalizado),
            FechaNacimiento = mrz?.Nacimiento ?? ExtraerFechaPorEtiqueta(normalizado, "nacimiento", "nac."),
            FechaMatrimonio = ExtraerFechaPorEtiqueta(normalizado, "matrimonio", "celebracion", "celebración"),
        };

        dto.Confianza = CalcularConfianza(dto);
        return dto;
    }

    private sealed record MrzData(string? Dni, string? Nombres, DateOnly? Nacimiento);

    /// <summary>
    /// Lee la zona de lectura mecánica (MRZ) impresa al reverso del DNI electrónico,
    /// que el OCR captura de forma mucho más fiable que el anverso de la tarjeta.
    /// </summary>
    private static MrzData? ParseMrz(string texto)
    {
        var lineas = texto
            .Split('\n')
            .Select(l => Regex.Replace(l.ToUpperInvariant(), @"[^A-Z0-9<]", ""))
            .Where(l => l.Length >= 18 && l.Count(c => c == '<') >= 4)
            .ToList();

        if (lineas.Count == 0)
        {
            return null;
        }

        string? dni = null;
        string? nombres = null;
        DateOnly? nacimiento = null;

        foreach (var linea in lineas)
        {
            // Línea 1 (TD1): I<PER + número de documento (8 dígitos en Perú).
            if (dni is null)
            {
                var m = Regex.Match(linea, @"PER([A-Z0-9]{8})");
                if (m.Success)
                {
                    var valor = CorregirDigitos(m.Groups[1].Value);
                    if (Regex.IsMatch(valor, @"^\d{8}$"))
                    {
                        dni = valor;
                    }
                }
            }

            // Línea 2 (TD1): fecha de nacimiento YYMMDD + dígito verificador + sexo.
            if (nacimiento is null)
            {
                var m = Regex.Match(linea, @"([0-9OIL]{6})[0-9OIL]?[MF]");
                if (m.Success)
                {
                    nacimiento = ParseFechaMrz(CorregirDigitos(m.Groups[1].Value));
                }
            }

            // Línea 3 (TD1): APELLIDOS<<NOMBRES (solo letras y '<').
            if (nombres is null && linea.Contains("<<") && Regex.IsMatch(linea, @"^[A-Z<]+$"))
            {
                var partes = linea.Split("<<", StringSplitOptions.RemoveEmptyEntries);
                if (partes.Length >= 2)
                {
                    var apellidos = partes[0].Replace('<', ' ').Trim();
                    var prenombres = partes[1].Replace('<', ' ').Trim();
                    if (apellidos.Length >= 2 && prenombres.Length >= 2)
                    {
                        nombres = $"{prenombres} {apellidos}";
                    }
                }
            }
        }

        return dni is null && nombres is null && nacimiento is null
            ? null
            : new MrzData(dni, nombres, nacimiento);
    }

    /// <summary>Corrige confusiones típicas del OCR entre letras y dígitos (O→0, I→1, etc.).</summary>
    private static string CorregirDigitos(string valor) =>
        valor.Replace('O', '0').Replace('Q', '0').Replace('I', '1')
             .Replace('L', '1').Replace('Z', '2').Replace('S', '5').Replace('B', '8');

    private static DateOnly? ParseFechaMrz(string yymmdd)
    {
        if (yymmdd.Length != 6
            || !int.TryParse(yymmdd[..2], out var y)
            || !int.TryParse(yymmdd[2..4], out var m)
            || !int.TryParse(yymmdd[4..6], out var d))
        {
            return null;
        }

        y += y >= 50 ? 1900 : 2000;

        try
        {
            return new DateOnly(y, m, d);
        }
        catch
        {
            return null;
        }
    }

    private static string Normalize(string texto) =>
        Regex.Replace(texto.ToUpperInvariant(), @"\s+", " ").Trim();

    private static string? DetectarTipo(string texto, string? hint)
    {
        if (!string.IsNullOrWhiteSpace(hint))
        {
            return hint.Trim();
        }

        if (texto.Contains("INFORME EJECUTIVO") || texto.Contains("BREAKSYSTEM"))
        {
            return "Informe ejecutivo";
        }

        if (texto.Contains("DECLARACION JURADA") || texto.Contains("JURAMENTO"))
        {
            return "Declaración jurada";
        }

        if (texto.Contains("ACTA DE MATRIMONIO") || texto.Contains("MATRIMONIO CIVIL")
            || (texto.Contains("MATRIMONIO") && texto.Contains("REGISTRO CIVIL")))
        {
            return "Acta de matrimonio";
        }

        if (texto.Contains("CONVENIO DE ALIMENTOS") || texto.Contains("CONVENIO PROCESAL DE ALIMENTOS"))
        {
            return "Convenio de alimentos";
        }

        if (texto.Contains("ALIMENTOS") && (texto.Contains("PENSION") || texto.Contains("PENSIÓN")))
        {
            return "Convenio de alimentos";
        }

        if (texto.Contains("SOLICITUD") || texto.Contains("PEDIDO"))
        {
            return "Solicitud";
        }

        if (texto.Contains("RENIEC") || texto.Contains("DOCUMENTO NACIONAL DE IDENTIDAD")
            || texto.Contains("DNI") || texto.Contains("IDENTIDAD"))
        {
            return "DNI de cónyuges";
        }

        return null;
    }

    private static string? ExtraerDni(string texto)
    {
        foreach (Match match in DniRegex.Matches(texto))
        {
            var valor = match.Groups[1].Value;
            if (valor != "00000000" && valor != "12345678")
            {
                return valor;
            }
        }

        return null;
    }

    private static string? ExtraerNombres(string texto)
    {
        var patrones = new[]
        {
            @"(?:NOMBRES?\s*(?:Y\s*APELLIDOS?)?|APELLIDOS?\s*Y\s*NOMBRES?)\s*[:\-]?\s*([A-ZÁÉÍÓÚÑ\s]{5,80})",
            @"(?:NOMBRE\s*COMPLETO)\s*[:\-]?\s*([A-ZÁÉÍÓÚÑ\s]{5,80})",
        };

        foreach (var patron in patrones)
        {
            var match = Regex.Match(texto, patron, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return LimpiarValor(match.Groups[1].Value);
            }
        }

        return null;
    }

    private static string? ExtraerDireccion(string texto)
    {
        var patrones = new[]
        {
            @"(?:DOMICILIO|DIRECCION|DIRECCIÓN|RESIDENCIA|DOM\.)\s*[:\-]?\s*([A-Z0-9ÁÉÍÓÚÑ\s.,#\-]{8,120})",
        };

        foreach (var patron in patrones)
        {
            var match = Regex.Match(texto, patron, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return LimpiarValor(match.Groups[1].Value);
            }
        }

        return null;
    }

    private static DateOnly? ExtraerFechaPorEtiqueta(string texto, params string[] etiquetas)
    {
        foreach (var etiqueta in etiquetas)
        {
            var idx = texto.IndexOf(etiqueta, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                continue;
            }

            var ventana = texto.Substring(idx, Math.Min(80, texto.Length - idx));
            var match = FechaRegex.Match(ventana);
            if (match.Success && TryParseFecha(match, out var fecha))
            {
                return fecha;
            }

            var matchEspacios = FechaEspaciosRegex.Match(ventana);
            if (matchEspacios.Success && TryParseFecha(matchEspacios, out var fechaEspacios))
            {
                return fechaEspacios;
            }
        }

        return null;
    }

    private static bool TryParseFecha(Match match, out DateOnly fecha)
    {
        fecha = default;
        if (!int.TryParse(match.Groups[1].Value, out var d)
            || !int.TryParse(match.Groups[2].Value, out var m))
        {
            return false;
        }

        var yRaw = match.Groups[3].Value;
        if (!int.TryParse(yRaw, out var y))
        {
            return false;
        }

        if (y < 100)
        {
            y += y >= 50 ? 1900 : 2000;
        }

        try
        {
            fecha = new DateOnly(y, m, d);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string LimpiarValor(string valor)
    {
        var limpio = Regex.Replace(valor.Trim(), @"\s{2,}", " ");
        limpio = Regex.Replace(limpio, @"(FECHA|DNI|DOMICILIO).*$", "", RegexOptions.IgnoreCase).Trim();
        return string.IsNullOrWhiteSpace(limpio) ? valor.Trim() : limpio;
    }

    private static double CalcularConfianza(OcrExtractedDataDto dto)
    {
        var puntos = 0;
        if (!string.IsNullOrWhiteSpace(dto.Dni)) puntos += 25;
        if (!string.IsNullOrWhiteSpace(dto.NombresCompletos)) puntos += 25;
        if (dto.FechaNacimiento.HasValue) puntos += 15;
        if (dto.FechaMatrimonio.HasValue) puntos += 15;
        if (!string.IsNullOrWhiteSpace(dto.Direccion)) puntos += 10;
        if (!string.IsNullOrWhiteSpace(dto.TipoDocumentoDetectado)) puntos += 10;
        return Math.Min(100, puntos);
    }
}
