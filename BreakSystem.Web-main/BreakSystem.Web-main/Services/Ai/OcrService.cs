using BreakSystem.Web.Services.Ai.Dtos;
using Tesseract;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace BreakSystem.Web.Services.Ai;

public sealed class OcrService : IOcrService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<OcrService> _logger;

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png"
    };

    public OcrService(IWebHostEnvironment env, ILogger<OcrService> logger)
    {
        _env = env;
        _logger = logger;
    }

    public async Task<OcrExtractResultDto> ExtractDataAsync(
        Stream fileStream,
        string fileName,
        string? tipoDocumentoHint = null,
        CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(ext))
        {
            return Fail("No se pudo determinar el tipo de archivo.");
        }

        try
        {
            await using var mem = new MemoryStream();
            await fileStream.CopyToAsync(mem, ct);
            mem.Position = 0;

            string texto;
            if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                texto = ExtraerTextoPdf(mem);

                // PDFs escaneados (fotos de DNI, etc.) no tienen capa de texto:
                // se aplica OCR sobre las imágenes embebidas en cada página.
                if (string.IsNullOrWhiteSpace(texto))
                {
                    mem.Position = 0;
                    texto = ExtraerTextoPdfEscaneado(mem);
                }
            }
            else
            {
                texto = ImageExtensions.Contains(ext)
                    ? ExtraerTextoImagen(mem)
                    : string.Empty;
            }

            if (string.IsNullOrWhiteSpace(texto))
            {
                return Fail("No se extrajo texto del documento. Verifique que sea legible o digital.");
            }

            var datos = DocumentFieldParser.Parse(texto, tipoDocumentoHint);
            datos.TextoCrudo = DocumentTextNormalizer.Normalize(datos.TextoCrudo);
            return new OcrExtractResultDto { Exito = true, Datos = datos };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error en OCR para {Archivo}", fileName);
            return Fail("No se pudo procesar el documento.");
        }
    }

    private static string ExtraerTextoPdf(Stream stream)
    {
        using var doc = PdfDocument.Open(stream);
        var partes = new List<string>();

        foreach (var page in doc.GetPages())
        {
            var palabras = page.GetWords()
                .OrderByDescending(w => w.BoundingBox.Bottom)
                .ThenBy(w => w.BoundingBox.Left)
                .ToList();

            if (palabras.Count == 0)
            {
                var fallback = page.Text;
                if (!string.IsNullOrWhiteSpace(fallback))
                {
                    partes.Add(fallback);
                }

                continue;
            }

            var lineas = new List<string>();
            var lineaActual = new List<string>();
            double? yActual = null;

            foreach (var palabra in palabras)
            {
                var y = palabra.BoundingBox.Bottom;
                if (yActual is null || Math.Abs(y - yActual.Value) < 4)
                {
                    lineaActual.Add(palabra.Text);
                    yActual ??= y;
                }
                else
                {
                    if (lineaActual.Count > 0)
                    {
                        lineas.Add(string.Join(" ", lineaActual));
                    }

                    lineaActual = [palabra.Text];
                    yActual = y;
                }
            }

            if (lineaActual.Count > 0)
            {
                lineas.Add(string.Join(" ", lineaActual));
            }

            partes.Add(string.Join("\n", lineas));
        }

        return DocumentTextNormalizer.Normalize(string.Join("\n\n", partes));
    }

    private string ExtraerTextoImagen(Stream stream)
    {
        using var engine = CrearEngine();
        if (engine is null)
        {
            return string.Empty;
        }

        using var img = Pix.LoadFromMemory(ReadAllBytes(stream));
        using var page = engine.Process(img);
        return page.GetText();
    }

    private string ExtraerTextoPdfEscaneado(Stream stream)
    {
        using var engine = CrearEngine();
        if (engine is null)
        {
            return string.Empty;
        }

        using var doc = PdfDocument.Open(stream);
        var partes = new List<string>();

        foreach (var pagina in doc.GetPages())
        {
            foreach (var imagen in pagina.GetImages())
            {
                // Descarta íconos o logos; un escaneo de documento siempre es grande.
                if (imagen.WidthInSamples < 200 || imagen.HeightInSamples < 200)
                {
                    continue;
                }

                var bytes = imagen.TryGetPng(out var png) ? png : imagen.RawBytes.ToArray();

                try
                {
                    using var pix = Pix.LoadFromMemory(bytes);
                    using var procesada = engine.Process(pix);
                    var texto = procesada.GetText();
                    if (!string.IsNullOrWhiteSpace(texto))
                    {
                        partes.Add(texto);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "No se pudo aplicar OCR a una imagen embebida del PDF.");
                }
            }
        }

        return string.Join("\n", partes);
    }

    private TesseractEngine? CrearEngine()
    {
        var tessData = ResolverTessDataPath();
        if (tessData is null)
        {
            _logger.LogWarning("Carpeta tessdata no encontrada.");
            return null;
        }

        var idioma = File.Exists(Path.Combine(tessData, "spa.traineddata")) ? "spa" : "eng";
        return new TesseractEngine(tessData, idioma, EngineMode.Default);
    }

    private static byte[] ReadAllBytes(Stream stream)
    {
        if (stream is MemoryStream ms && ms.TryGetBuffer(out var segment))
        {
            return segment.Array!.AsSpan(segment.Offset, segment.Count).ToArray();
        }

        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private string? ResolverTessDataPath()
    {
        var candidatos = new[]
        {
            Path.Combine(_env.ContentRootPath, "tessdata"),
            Path.Combine(AppContext.BaseDirectory, "tessdata"),
        };

        return candidatos.FirstOrDefault(Directory.Exists);
    }

    private static OcrExtractResultDto Fail(string error) =>
        new() { Exito = false, Error = error };
}
