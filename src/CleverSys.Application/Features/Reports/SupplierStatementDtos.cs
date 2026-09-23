using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Reports;

public record SupplierStatementRequest(
    Guid SupplierId,
    DateTime? FromDate = null,
    DateTime? ToDate = null);

public record SupplierStatementResponse(
    Guid SupplierId,
    string SupplierName,
    decimal OpeningBalance,
    List<StatementLine> Lines,
    decimal ClosingBalance);

// ملاحظة: StatementLine معرفة مسبقاً في CustomerStatementDtos.cs 
// ولكن لضمان الاستقلالية سنستخدم السجل المشترك أو نعيد تعريفه إذا لزم الأمر.
