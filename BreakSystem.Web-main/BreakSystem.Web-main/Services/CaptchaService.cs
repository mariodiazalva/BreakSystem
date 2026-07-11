using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace BreakSystem.Web.Services;

/// <summary>
/// Genera CAPTCHA de texto distorsionado renderizado como SVG (sin dependencias externas).
/// El código se devuelve aparte para almacenarlo en sesión y validarlo del lado servidor.
/// </summary>
public class CaptchaService
{
    // Charset sin caracteres ambiguos (sin I, O, 0, 1, l) para mejorar la legibilidad humana.
    private const string Charset = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 5;
    private const int Width = 230;
    private const int Height = 74;

    public CaptchaResult Generate()
    {
        var code = GenerateCode();
        var svg = BuildSvg(code);
        return new CaptchaResult(code, svg);
    }

    private static string GenerateCode()
    {
        var sb = new StringBuilder(CodeLength);
        for (var i = 0; i < CodeLength; i++)
        {
            sb.Append(Charset[RandomNumberGenerator.GetInt32(Charset.Length)]);
        }

        return sb.ToString();
    }

    private static string BuildSvg(string code)
    {
        var rng = new Random(RandomNumberGenerator.GetInt32(int.MaxValue));
        var palette = new[] { "#1d4ed8", "#0f766e", "#7c3aed", "#be123c", "#b45309", "#0e7490" };

        var sb = new StringBuilder();
        sb.Append(string.Create(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Width}\" height=\"{Height}\" viewBox=\"0 0 {Width} {Height}\" role=\"img\" aria-label=\"Código de verificación\">"));

        // Fondo con degradado suave.
        sb.Append("<defs><linearGradient id=\"bg\" x1=\"0\" y1=\"0\" x2=\"1\" y2=\"1\">")
          .Append("<stop offset=\"0\" stop-color=\"#f8fafc\"/><stop offset=\"1\" stop-color=\"#e8eef6\"/>")
          .Append("</linearGradient></defs>");
        sb.Append(string.Create(CultureInfo.InvariantCulture,
            $"<rect width=\"{Width}\" height=\"{Height}\" rx=\"10\" fill=\"url(#bg)\"/>"));

        // Líneas de ruido onduladas.
        for (var i = 0; i < 5; i++)
        {
            var color = palette[rng.Next(palette.Length)];
            var y1 = rng.Next(Height);
            var y2 = rng.Next(Height);
            var cy1 = rng.Next(Height);
            var cy2 = rng.Next(Height);
            sb.Append(string.Create(CultureInfo.InvariantCulture,
                $"<path d=\"M0 {y1} C {Width / 3} {cy1}, {2 * Width / 3} {cy2}, {Width} {y2}\" stroke=\"{color}\" stroke-width=\"{rng.Next(1, 3)}\" fill=\"none\" opacity=\"0.35\"/>"));
        }

        // Puntos de ruido.
        for (var i = 0; i < 60; i++)
        {
            var color = palette[rng.Next(palette.Length)];
            sb.Append(string.Create(CultureInfo.InvariantCulture,
                $"<circle cx=\"{rng.Next(Width)}\" cy=\"{rng.Next(Height)}\" r=\"{rng.Next(1, 3)}\" fill=\"{color}\" opacity=\"0.25\"/>"));
        }

        // Caracteres distorsionados.
        var slot = (double)(Width - 30) / code.Length;
        for (var i = 0; i < code.Length; i++)
        {
            var ch = code[i];
            var x = 22 + (i * slot) + rng.Next(-3, 4);
            var y = (Height / 2) + rng.Next(8, 16);
            var rotation = rng.Next(-28, 29);
            var fontSize = rng.Next(34, 44);
            var color = palette[rng.Next(palette.Length)];
            var skew = rng.Next(-12, 13);

            sb.Append(string.Create(CultureInfo.InvariantCulture,
                $"<text x=\"{x.ToString("0.##", CultureInfo.InvariantCulture)}\" y=\"{y}\" font-family=\"'Segoe UI', Verdana, sans-serif\" font-size=\"{fontSize}\" font-weight=\"700\" fill=\"{color}\" transform=\"rotate({rotation} {x.ToString("0.##", CultureInfo.InvariantCulture)} {y}) skewX({skew})\">{ch}</text>"));
        }

        sb.Append("</svg>");
        return sb.ToString();
    }
}

public readonly record struct CaptchaResult(string Code, string Svg);
