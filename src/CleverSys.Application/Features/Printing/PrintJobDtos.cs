using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Printing;

public sealed record PrintJobDto(
    Guid Id,
    ReceiptDocumentType DocumentType,
    Guid DocumentId,
    string DocumentNumber,
    Guid TemplateId,
    int TemplateVersion,
    Guid? ProfileId,
    int ProfileLayoutVersion,
    Guid? BranchId,
    int BranchLayoutVersion,
    int Copies,
    string? PrinterName,
    bool IsReprint,
    Guid? ReprintOfJobId,
    PrintJobStatus Status,
    int Attempts,
    string? LastError,
    DateTime? PrintedAt,
    DateTime CreatedAt,
    PrintJobType PrintJobType = PrintJobType.Receipt,
    string? BarcodeValue = null,
    Guid? LabelTemplateId = null,
    Guid? PrinterConfigurationId = null,
    string? PreferredLotNumber = null);

public sealed record PendingPrintJobsDto(
    IReadOnlyList<PrintJobDto> QueuedOrProcessing,
    IReadOnlyList<PrintJobDto> Failed);

internal static class PrintJobMapper
{
    public static PrintJobDto ToDto(Domain.Entities.PrintJob job) => new(
        job.Id,
        job.DocumentType,
        job.DocumentId,
        job.DocumentNumber,
        job.TemplateId,
        job.TemplateVersion,
        job.ProfileId,
        job.ProfileLayoutVersion,
        job.BranchId,
        job.BranchLayoutVersion,
        job.Copies,
        job.PrinterName,
        job.IsReprint,
        job.ReprintOfJobId,
        job.Status,
        job.Attempts,
        job.LastError,
        job.PrintedAt,
        job.CreatedAt,
        job.PrintJobType,
        job.BarcodeValue,
        job.LabelTemplateId,
        job.PrinterConfigurationId,
        job.PreferredLotNumber);
}
