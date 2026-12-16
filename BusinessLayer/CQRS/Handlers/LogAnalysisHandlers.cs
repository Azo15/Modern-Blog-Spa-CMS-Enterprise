using BusinessLayer.Abstract;
using BusinessLayer.CQRS.Commands;
using BusinessLayer.CQRS.Queries;
using BusinessLayer.Dtos;
using MediatR;

namespace BusinessLayer.CQRS.Handlers;

public sealed class GetLogFilesHandler(ILogAnalysisService service) : IRequestHandler<GetLogFilesQuery, IReadOnlyList<LogFileSummaryDto>>
{
    public Task<IReadOnlyList<LogFileSummaryDto>> Handle(GetLogFilesQuery request, CancellationToken cancellationToken)
        => service.ListFilesAsync(request.LogsDirectory, cancellationToken);
}

public sealed class AnalyzeLogFileHandler(ILogAnalysisService service) : IRequestHandler<AnalyzeLogFileCommand, LogAnalysisResultDto>
{
    public Task<LogAnalysisResultDto> Handle(AnalyzeLogFileCommand request, CancellationToken cancellationToken)
        => service.AnalyzeAsync(request.LogsDirectory, new LogAnalysisRequest(request.FileName, request.LevelFilter, request.MaxLines), cancellationToken);
}
