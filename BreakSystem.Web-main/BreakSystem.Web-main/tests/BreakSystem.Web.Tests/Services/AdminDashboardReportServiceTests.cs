using BreakSystem.Web.Data;
using BreakSystem.Web.Services.Reportes;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class AdminDashboardReportServiceTests
{
    private static AdminDashboardReportService CreateSut() =>
        new(new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"dashreport-{Guid.NewGuid()}")
            .Options));

    [Fact]
    public async Task BuildDashboardCsvAsync_ReturnsUtf8CsvWithHeader()
    {
        var sut = CreateSut();
        var bytes = await sut.BuildDashboardCsvAsync();

        bytes.Should().NotBeEmpty();
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        text.Should().Contain("Sección");
        text.Should().Contain("Documentos pendientes");
    }

    [Fact]
    public async Task BuildDashboardPdfAsync_ReturnsPdfMagicBytes()
    {
        var sut = CreateSut();
        var bytes = await sut.BuildDashboardPdfAsync();

        bytes.Should().NotBeEmpty();
        bytes[0].Should().Be(0x25); // %
        bytes[1].Should().Be(0x50); // P
        bytes[2].Should().Be(0x44); // D
        bytes[3].Should().Be(0x46); // F
    }
}
