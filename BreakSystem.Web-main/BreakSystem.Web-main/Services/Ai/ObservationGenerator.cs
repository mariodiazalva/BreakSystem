using System.Text;

namespace BreakSystem.Web.Services.Ai;

public sealed class ObservationGenerator : IObservationGenerator
{
    public string GenerateObservation(ObservationContext context)
    {
        var partes = new List<string>();

        if (!string.IsNullOrWhiteSpace(context.DocumentoFaltante))
        {
            partes.Add(
                $"Se observa que el expediente presentado no contiene {FormatearDocumento(context.DocumentoFaltante)} " +
                "conforme a los requisitos establecidos por la entidad.");
        }

        if (!string.IsNullOrWhiteSpace(context.DocumentoVencido))
        {
            partes.Add(
                $"Se advierte que {FormatearDocumento(context.DocumentoVencido)} se encuentra vencido o no actualizado, " +
                "por lo que deberá ser renovado para continuar con el trámite.");
        }

        if (context.PagoNoRegistrado)
        {
            partes.Add(
                "No se ha registrado el comprobante de pago correspondiente en el sistema, " +
                "requisito indispensable para la admisión del expediente.");
        }

        if (context.DatosInconsistentes is { Count: > 0 })
        {
            var detalle = string.Join("; ", context.DatosInconsistentes);
            partes.Add(
                $"Se detectan inconsistencias en los datos declarados ({detalle}), " +
                "las cuales deberán ser subsanadas mediante documentación sustentatoria.");
        }

        if (partes.Count == 0)
        {
            return "El expediente cumple con los requisitos formales revisados. Sin observaciones adicionales.";
        }

        var sb = new StringBuilder();
        for (var i = 0; i < partes.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(' ');
            }

            sb.Append(partes[i]);
        }

        return sb.ToString();
    }

    private static string FormatearDocumento(string nombre)
    {
        var limpio = nombre.Trim().ToLowerInvariant();
        return limpio switch
        {
            "dni" or "dni de cónyuges" => "el documento nacional de identidad de los cónyuges",
            "acta de matrimonio" => "el acta de matrimonio actualizada",
            "declaración jurada" => "la declaración jurada",
            "solicitud" => "la solicitud de trámite",
            "comprobante de pago" => "el comprobante de pago",
            _ => $"el documento «{nombre.Trim()}»",
        };
    }
}
