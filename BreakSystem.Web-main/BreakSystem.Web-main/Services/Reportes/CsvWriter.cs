using System.Text;

namespace BreakSystem.Web.Services.Reportes;

/// <summary>
/// Generador de CSV conforme a RFC 4180: separador coma, fin de línea CRLF y entrecomillado
/// de campos que contienen comas, comillas o saltos de línea (las comillas internas se duplican).
/// Base reutilizable para las exportaciones de la Fase 7 (analítica y reportes).
/// </summary>
public static class CsvWriter
{
    public static string ToCsv(IEnumerable<IReadOnlyList<string?>> rows)
    {
        var sb = new StringBuilder();
        foreach (var row in rows)
        {
            for (var i = 0; i < row.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Escape(row[i]));
            }
            sb.Append("\r\n");
        }
        return sb.ToString();
    }

    /// <summary>Bytes UTF-8 con BOM para que Excel reconozca acentos correctamente.</summary>
    public static byte[] ToCsvBytes(IEnumerable<IReadOnlyList<string?>> rows)
    {
        var content = ToCsv(rows);
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(content);
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }

    private static string Escape(string? field)
    {
        field ??= string.Empty;
        var needsQuoting = field.Contains('"') || field.Contains(',')
            || field.Contains('\n') || field.Contains('\r');

        return needsQuoting
            ? "\"" + field.Replace("\"", "\"\"") + "\""
            : field;
    }
}
