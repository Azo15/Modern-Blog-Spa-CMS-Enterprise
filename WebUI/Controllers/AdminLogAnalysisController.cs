using BusinessLayer.CQRS.Commands;
using BusinessLayer.CQRS.Queries;
using BusinessLayer.Dtos;
using BusinessLayer.Security;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace WebUI.Controllers;

[Authorize(Policy = AccessPolicies.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminLogAnalysisController(
    ISender sender,
    IWebHostEnvironment environment,
    IConfiguration configuration) : Controller
{
    private string LogsDirectory => Path.Combine(environment.ContentRootPath, "logs");

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var files = await sender.Send(new GetLogFilesQuery(LogsDirectory), cancellationToken);
        ViewBag.AiConfigured = !string.IsNullOrWhiteSpace(configuration["Ai:ApiKey"]) &&
                               !string.IsNullOrWhiteSpace(configuration["Ai:Model"]);
        ViewBag.AiModel = configuration["Ai:Model"] ?? "Tanımlı değil";
        return View(files);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("ai-generation")]
    public async Task<IActionResult> Analyze(
        [FromForm] string fileName,
        [FromForm] string levelFilter = "ErrorsAndWarnings",
        [FromForm] int maxLines = 150,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await sender.Send(
                new AnalyzeLogFileCommand(LogsDirectory, fileName, levelFilter, maxLines),
                cancellationToken);
            return Json(new { success = true, data = result });
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { success = false, message = ex.Errors.FirstOrDefault()?.ErrorMessage ?? "Geçersiz analiz parametreleri." });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
        catch (LogAnalysisUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = ex.Message });
        }
    }
}
