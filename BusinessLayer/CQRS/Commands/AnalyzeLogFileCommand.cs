using BusinessLayer.Dtos;
using MediatR;

namespace BusinessLayer.CQRS.Commands;

public sealed record AnalyzeLogFileCommand(
    string LogsDirectory,
    string FileName,
    string LevelFilter = "ErrorsAndWarnings",
    int MaxLines = 150) : IRequest<LogAnalysisResultDto>;
