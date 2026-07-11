using System.Text.RegularExpressions;

namespace BreakSystem.Web.Services.Ai;

internal static class DocumentTextNormalizer
{
    private static readonly string[] SectionHeaders =
    [
        "Indicadores operativos",
        "Expedientes por estado",
        "Altas mensuales",
        "Generado:",
        "BreakSystem",
    ];

    public static string Normalize(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return texto;
        }

        var t = texto.Replace('\r', '\n');

        t = Regex.Replace(t, @"(?<=[a-záéíóúñ])(?=[A-ZÁÉÍÓÚÑ])", " ");
        t = Regex.Replace(t, @"(?<=[A-Za-záéíóúñÁÉÍÓÚÑ])(?=\d)", " ");
        t = Regex.Replace(t, @"(?<=\d)(?=[A-Za-záéíóúñÁÉÍÓÚÑ])", " ");
        t = Regex.Replace(t, @"(?<=[.:;])(?=[A-Za-záéíóúñÁÉÍÓÚÑ])", " ");

        foreach (var header in SectionHeaders)
        {
            t = Regex.Replace(t, header, "\n" + header, RegexOptions.IgnoreCase);
        }

        t = Regex.Replace(t, @"[ \t]+", " ");
        t = Regex.Replace(t, @"\n[ \t]+", "\n");
        t = Regex.Replace(t, @"\n{3,}", "\n\n");

        return t.Trim();
    }
}
