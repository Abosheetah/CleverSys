using System.Text;
using CleverSys.Application.Features.Printing;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// ينشئ معاينة إيصال جاهزة للعرض قبل الطباعة — يعيد نص الإيصال الحراري أو PDF
/// بنفس القالب/الشركة/الفرع والبنود التي ستطبعها مهمة الطباعة الفعلية.
/// </summary>
public interface IReceiptPreviewService
{
    Task<Result<ReceiptPreview>> BuildAsync(
        ReceiptDocumentType documentType,
        Guid documentId,
        bool isReprint,
        CancellationToken ct = default);
}

public sealed record ReceiptPreview(
    string DocumentNumber,
    string TemplateName,
    bool IsPdf,
    string? ThermalText,
    string? PdfBase64,
    int Copies,
    bool IsReprint);

public sealed class ReceiptPreviewService : IReceiptPreviewService
{
    private readonly ISender _sender;
    private readonly IReceiptRenderer _renderer;

    public ReceiptPreviewService(ISender sender, IReceiptRenderer renderer)
    {
        _sender = sender;
        _renderer = renderer;
    }

    public async Task<Result<ReceiptPreview>> BuildAsync(
        ReceiptDocumentType documentType,
        Guid documentId,
        bool isReprint,
        CancellationToken ct = default)
    {
        var result = await _sender.Send(new GetReceiptPreviewQuery(documentType, documentId, isReprint), ct);
        if (!result.IsSuccess)
        {
            return Result<ReceiptPreview>.Failure(result.Error ?? "تعذر إنشاء المعاينة.");
        }

        var data = result.Value!;
        var lines = await ReceiptDocumentLines.ResolveAsync(_sender, data.Job, ct);

        if (data.Template.TemplateType is ReceiptTemplateType.A4TaxInvoice or ReceiptTemplateType.A4Simplified)
        {
            var pdf = _renderer.BuildA4Pdf(data.Job, data.Template, data.Profile, data.Branch, lines);
            return Result<ReceiptPreview>.Success(new ReceiptPreview(
                data.Job.DocumentNumber,
                data.Template.Name,
                true,
                null,
                Convert.ToBase64String(pdf),
                data.Job.Copies,
                data.Job.IsReprint));
        }

        var bytes = _renderer.BuildThermalText(data.Job, data.Template, data.Profile, data.Branch, lines);
        return Result<ReceiptPreview>.Success(new ReceiptPreview(
            data.Job.DocumentNumber,
            data.Template.Name,
            false,
            ToPrintableText(bytes),
            null,
            data.Job.Copies,
            data.Job.IsReprint));
    }

    private static string ToPrintableText(byte[] bytes)
    {
        var text = Encoding.UTF8.GetString(bytes);
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (ch is '\r' or '\n' or '\t' || ch >= '\u0020')
            {
                builder.Append(ch);
            }
        }

        return builder.ToString();
    }
}