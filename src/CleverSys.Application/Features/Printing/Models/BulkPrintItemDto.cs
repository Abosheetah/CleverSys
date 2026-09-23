using MediatR;
using CleverSys.Domain.Enums;
using CleverSys.Shared;

namespace CleverSys.Application.Features.Printing.Models;

/// <summary>عنصر طباعة ملصق داخل أمر الطباعة الجماعي.</summary>
public sealed record BulkPrintItemDto(Guid EntityId, string EntityType, string BarcodeValue = "");