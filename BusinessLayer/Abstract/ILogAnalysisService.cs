using BusinessLayer.Dtos;

namespace BusinessLayer.Abstract;

public interface ILogAnalysisService
{
    Task<IReadOnlyList<LogFileSummaryDto>> ListFilesAsync(string logsDirectory, CancellationToken cancellationToken = default);
    Task<LogAnalysisResultDto> AnalyzeAsync(string logsDirectory, LogAnalysisRequest request, CancellationToken cancellationToken = default);
}
