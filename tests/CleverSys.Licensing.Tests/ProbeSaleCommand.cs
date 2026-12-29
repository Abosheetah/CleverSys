using CleverSys.Shared;
using MediatR;

namespace CleverSys.Application.Features.Sales;

/// <summary>أمر اختباري في مساحة اسم المبيعات — يمثل أي عملية كتابة عادية (بيع/إضافة/تعديل).</summary>
public sealed record ProbeSaleCommand(string Note) : IRequest<Result>;
