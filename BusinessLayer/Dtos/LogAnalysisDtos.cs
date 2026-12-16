namespace BusinessLayer.Dtos;

public sealed record LogFileSummaryDto(
    string FileName,
    long SizeBytes,
    DateTime LastModifiedUtc,
    int TotalLines,
    int ErrorCount,
    int WarningCount);

public sealed record LogAnalysisRequest(
    string FileName,
    string LevelFilter = "ErrorsAndWarnings",
    int MaxLines = 150);

public sealed record LogErrorPatternDto(
    string Pattern,
    string Severity,
    int Occurrences,
    string SuggestedFix);

public sealed record LogAnalysisResultDto(
    string FileName,
    string HealthStatus,
    string Summary,
    int AnalyzedLines,
    int ErrorCount,
    int WarningCount,
    IReadOnlyList<LogErrorPatternDto> Patterns,
    IReadOnlyList<string> Recommendations,
    DateTime AnalyzedAtUtc);

public sealed class LogAnalysisUnavailableException(string message) : Exception(message);
