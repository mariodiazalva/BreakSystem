using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BreakSystem.Web.Tests.Integration;

public sealed class BreakSystemWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Testing");
        builder.UseSetting("Jwt:Enabled", "true");
        builder.UseSetting("Jwt:Issuer", "BreakSystem.Test");
        builder.UseSetting("Jwt:Audience", "BreakSystem.Test.Api");
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-32chars");
        builder.UseSetting("Email:Mode", "Log");

        builder.ConfigureServices(services =>
        {
            // Evita arrancar el servicio de recordatorios en pruebas de integración.
            var reminderDescriptors = services
                .Where(d => d.ServiceType == typeof(IHostedService)
                    && d.ImplementationType?.Name == "ReminderBackgroundService")
                .ToList();
            foreach (var descriptor in reminderDescriptors)
            {
                services.Remove(descriptor);
            }
        });
    }
}
