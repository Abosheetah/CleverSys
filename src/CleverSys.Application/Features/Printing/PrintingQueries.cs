using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Printing;

public sealed record GetPendingPrintJobsQuery : IRequest<Result<PendingPrintJobsDto>>;

public sealed record GetRecentPrintedJobsQuery(int Take) : IRequest<Result<IReadOnlyList<PrintJobDto>>>;

public sealed record GetDocumentPrintJobsQuery(
    ReceiptDocumentType DocumentType,
    Guid DocumentId)
    : IRequest<Result<IReadOnlyList<PrintJobDto>>>;

public sealed class GetPendingPrintJobsQueryHandler(IRepository<PrintJob> jobs)
    : IRequestHandler<GetPendingPrintJobsQuery, Result<PendingPrintJobsDto>>
{
    public async Task<Result<PendingPrintJobsDto>> Handle(GetPendingPrintJobsQuery request, CancellationToken ct)
    {
        var active = await jobs.Query()
            .AsNoTracking()
            .Where(j => !j.IsDeleted && (j.Status == PrintJobStatus.Queued || j.Status == PrintJobStatus.Processing))
            .OrderBy(j => j.CreatedAt)
            .ToListAsync(ct);

        var failed = await jobs.Query()
            .AsNoTracking()
            .Where(j => !j.IsDeleted && j.Status == PrintJobStatus.Failed && j.Attempts < PrintJob.MaxAttempts)
            .OrderByDescending(j => j.CreatedAt)
            .ToListAsync(ct);

        return Result<PendingPrintJobsDto>.Success(new PendingPrintJobsDto(
            active.Select(PrintJobMapper.ToDto).ToList(),
            failed.Select(PrintJobMapper.ToDto).ToList()));
    }
}

public sealed class GetRecentPrintedJobsQueryHandler(IRepository<PrintJob> jobs)
    : IRequestHandler<GetRecentPrintedJobsQuery, Result<IReadOnlyList<PrintJobDto>>>
{
    public async Task<Result<IReadOnlyList<PrintJobDto>>> Handle(GetRecentPrintedJobsQuery request, CancellationToken ct)
    {
        var take = Math.Clamp(request.Take, 1, 50);
        var items = await jobs.Query()
            .AsNoTracking()
            .Where(j => !j.IsDeleted && j.Status == PrintJobStatus.Printed)
            .OrderByDescending(j => j.PrintedAt)
            .Take(take)
            .ToListAsync(ct);

        return Result<IReadOnlyList<PrintJobDto>>.Success(items.Select(PrintJobMapper.ToDto).ToList());
    }
}

public sealed class GetDocumentPrintJobsQueryHandler(IRepository<PrintJob> jobs)
    : IRequestHandler<GetDocumentPrintJobsQuery, Result<IReadOnlyList<PrintJobDto>>>
{
    public async Task<Result<IReadOnlyList<PrintJobDto>>> Handle(GetDocumentPrintJobsQuery request, CancellationToken ct)
    {
        var items = await jobs.Query()
            .AsNoTracking()
            .Where(j => !j.IsDeleted
                && j.DocumentType == request.DocumentType
                && j.DocumentId == request.DocumentId)
            .OrderByDescending(j => j.CreatedAt)
            .ToListAsync(ct);

        return Result<IReadOnlyList<PrintJobDto>>.Success(items.Select(PrintJobMapper.ToDto).ToList());
    }
}