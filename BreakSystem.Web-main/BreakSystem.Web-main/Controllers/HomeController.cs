using System.Diagnostics;
using BreakSystem.Web.Models;
using BreakSystem.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace BreakSystem.Web.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly IEmailSender _emailSender;
        private readonly IConfiguration _config;

        public HomeController(ILogger<HomeController> logger, IEmailSender emailSender, IConfiguration config)
        {
            _logger = logger;
            _emailSender = emailSender;
            _config = config;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public IActionResult Contactanos()
        {
            return View(new ContactViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Contactanos(ContactViewModel model, CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var destino = _config["Contact:NotifyEmail"] ?? _config["AdminSeed:Email"] ?? "admin@local";
            var html =
                $"<p><strong>{model.Nombre}</strong> ({model.Correo}) envió un mensaje desde BreakSystem:</p>" +
                $"<p>{System.Net.WebUtility.HtmlEncode(model.Mensaje).Replace("\n", "<br/>")}</p>";

            try
            {
                await _emailSender.SendAsync(destino, $"Contacto BreakSystem · {model.Nombre}", html, ct);
                TempData["ContactOk"] = "Gracias. Hemos recibido su mensaje y le responderemos pronto.";
                return RedirectToAction(nameof(Contactanos));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando formulario de contacto.");
                ModelState.AddModelError(string.Empty, "No se pudo enviar el mensaje. Intente más tarde.");
                return View(model);
            }
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
