using System.Net;
using System.Reflection;
using System.Text.Json;
using BusinessLayer.Concrete;
using BusinessLayer.CQRS.Commands;
using BusinessLayer.Dtos;
using BusinessLayer.Security;
using BusinessLayer.ValidationRules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;

namespace BusinessLayer.Tests;

public sealed class LogAnalysisServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "xspa-log-tests-" + Guid.NewGuid().ToString("N"));

    public LogAnalysisServiceTests() => Directory.CreateDirectory(_tempDir);

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private sealed class MockTransport(string body, HttpStatusCode status = HttpStatusCode.OK, string expectedUrl = "https://integrate.api.nvidia.com/v1/chat/completions") : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string? Payload { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal(expectedUrl, request.RequestUri!.ToString());
            Payload = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    private static IConfiguration Config(bool enabled = true) =>
        new ConfigurationBuilder().AddInMemoryCollection(enabled
            ? new Dictionary<string, string?>
            {
                ["Ai:ApiKey"] = "test-nvapi-key",
                ["Ai:Model"] = "meta/llama-3.3-70b-instruct",
                ["Ai:Endpoint"] = "https://integrate.api.nvidia.com/v1/chat/completions"
            }
            : []).Build();

    [Fact]
    public async Task ListFilesAsyncCountsErrorsAndWarningsCorrectly()
    {
        await File.WriteAllLinesAsync(Path.Combine(_tempDir, "log-20261216.txt"),
        [
            "2026-12-16 10:00:00 [INF] Application started",
            "2026-12-16 10:01:00 [WRN] Redis cache timeout fallback",
            "2026-12-16 10:02:00 [ERR] Smtp connection failed",
            "2026-12-16 10:03:00 [FTL] Unhandled exception"
        ]);

        using var client = new HttpClient(new MockTransport("{}"));
        var service = new LogAnalysisService(client, Config());
        var files = await service.ListFilesAsync(_tempDir);

        var file = Assert.Single(files);
        Assert.Equal("log-20261216.txt", file.FileName);
        Assert.Equal(4, file.TotalLines);
        Assert.Equal(2, file.ErrorCount);
        Assert.Equal(1, file.WarningCount);
    }

    [Theory]
    [InlineData("../appsettings.json")]
    [InlineData("..\\secret.txt")]
    [InlineData("sub/log.txt")]
    public async Task AnalyzeAsyncRejectsPathTraversal(string maliciousName)
    {
        using var client = new HttpClient(new MockTransport("{}"));
        var service = new LogAnalysisService(client, Config());
        await Assert.ThrowsAsync<ArgumentException>(() => service.AnalyzeAsync(_tempDir, new LogAnalysisRequest(maliciousName)));
    }

    [Fact]
    public async Task MissingConfigurationNeverMakesNetworkRequest()
    {
        var logFile = Path.Combine(_tempDir, "log-20261216.txt");
        await File.WriteAllTextAsync(logFile, "[ERR] Test error\n");

        var transport = new MockTransport("{}");
        using var client = new HttpClient(transport);
        var service = new LogAnalysisService(client, Config(false));

        await Assert.ThrowsAsync<LogAnalysisUnavailableException>(() => service.AnalyzeAsync(_tempDir, new LogAnalysisRequest("log-20261216.txt")));
        Assert.Equal(0, transport.Calls);
    }

    [Fact]
    public async Task AnalyzeAsyncRedactsSecretsAndParsesNvidiaResponse()
    {
        var logFile = Path.Combine(_tempDir, "log-20261216.txt");
        await File.WriteAllLinesAsync(logFile,
        [
            "2026-12-16 10:01:00 [WRN] Auth header Bearer super-secret-jwt-token-123 failed",
            "2026-12-16 10:02:00 [ERR] SQL Password=MySecretPass123! connection failed"
        ]);

        var aiJson = new
        {
            healthStatus = "Critical",
            summary = "Veritabanı bağlantısı ve kimlik doğrulama hataları tespit edildi.",
            patterns = new[]
            {
                new { pattern = "SQL bağlantı hatası", severity = "Critical", occurrences = 1, suggestedFix = "Connection string ve SQL servisini kontrol edin." }
            },
            recommendations = new[] { "SQL Server erişimini doğrulayın." }
        };
        var wrapped = "```json\n" + JsonSerializer.Serialize(aiJson) + "\n```";
        var responseBody = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = wrapped } } } });

        var transport = new MockTransport(responseBody);
        using var client = new HttpClient(transport);
        var service = new LogAnalysisService(client, Config());

        var result = await service.AnalyzeAsync(_tempDir, new LogAnalysisRequest("log-20261216.txt"));

        Assert.Equal("Critical", result.HealthStatus);
        Assert.Equal(1, result.ErrorCount);
        Assert.Equal(1, result.WarningCount);
        Assert.Single(result.Patterns);
        Assert.Single(result.Recommendations);
        Assert.DoesNotContain("super-secret-jwt-token-123", transport.Payload!);
        Assert.DoesNotContain("MySecretPass123!", transport.Payload!);
        Assert.Contains("[REDACTED]", transport.Payload!);
    }

    [Fact]
    public async Task ProviderFailureDoesNotExposeRawSecrets()
    {
        await File.WriteAllTextAsync(Path.Combine(_tempDir, "log-20261216.txt"), "[ERR] Sample\n");
        var transport = new MockTransport("raw-internal-provider-secret", HttpStatusCode.BadGateway);
        using var client = new HttpClient(transport);
        var service = new LogAnalysisService(client, Config());

        var ex = await Assert.ThrowsAsync<LogAnalysisUnavailableException>(() => service.AnalyzeAsync(_tempDir, new LogAnalysisRequest("log-20261216.txt")));
        Assert.DoesNotContain("raw-internal-provider-secret", ex.Message);
    }

    [Fact]
    public void ValidatorRejectsInvalidFileNameAndOutOfRangeMaxLines()
    {
        var validator = new AnalyzeLogFileValidator();
        var invalid = validator.Validate(new AnalyzeLogFileCommand(_tempDir, "../evil.txt", "InvalidFilter", 999));
        Assert.False(invalid.IsValid);

        var valid = validator.Validate(new AnalyzeLogFileCommand(_tempDir, "log-20261216.txt", "ErrorsAndWarnings", 150));
        Assert.True(valid.IsValid);
    }

    [Fact]
    public void AdminLogAnalysisControllerRequiresSystemAdminPolicy()
    {
        var controllerType = typeof(WebUI.Controllers.AdminLogAnalysisController);
        var auth = controllerType.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(auth);
        Assert.Equal(AccessPolicies.Admin, auth!.Policy);
    }
}
