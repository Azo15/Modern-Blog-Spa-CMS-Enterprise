using BusinessLayer.Dtos;
using MediatR;

namespace BusinessLayer.CQRS.Queries;

public sealed record GetLogFilesQuery(string LogsDirectory) : IRequest<IReadOnlyList<LogFileSummaryDto>>;
