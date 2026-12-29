using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Notifications;
using CleverSys.Application.Common;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Customers;
using CleverSys.Application.Features.SupplierPayments;
using CleverSys.Application.Features.Suppliers;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// نقاط السندات: سند قبض (تحصيل من عميل) وسند صرف (دفع لمورد).
/// المنطق المحاسبي كله من أوامر البرنامج نفسها — مفيش أي حساب أو ترحيل جديد هنا.
/// كل النقاط لصاحب المحل والمدير بس (RequireAdminOrManagerFilter)، وفوقها صلاحية
/// السند نفسها زي البرنامج (RequirePermissionFilter).
/// </summary>
public static class VoucherEndpoints
{
    private const string IdempotencyHeader = "Idempotency-Key";
    private const string DeviceHeader = "X-Client-Device";

    public static IEndpointRouteBuilder MapVoucherEndpoints(this IEndpointRouteBuilder app)
    {
        // قوائم الاختيار في شاشات السندات
        var pickers = app.MapGroup("/api")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter<RequireAdminOrManagerFilter>();

        pickers.MapGet("/customers", async (string? search, int? limit, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListCustomersQuery(search, 1, ClampLimit(limit)), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(result.Value.Items
                .Select(c => new PartyPickerItem(c.Id, c.Code, c.Name, c.CompanyName, c.Mobile, c.Balance))
                .ToList());
        }).AddEndpointFilter(new RequirePermissionFilter(SystemPermission.CustomerPayments));

        pickers.MapGet("/suppliers", async (string? search, int? limit, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListSuppliersQuery(search, 1, ClampLimit(limit)), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(result.Value.Items
                .Select(s => new PartyPickerItem(s.Id, s.Code, s.Name, s.CompanyName, s.Mobile, s.Balance))
                .ToList());
        }).AddEndpointFilter(new RequirePermissionFilter(SystemPermission.SupplierPayments));

        // السندات
        var vouchers = app.MapGroup("/api/vouchers")
            .AddEndpointFilter<ApiAuthFilter>()
            .AddEndpointFilter<RequireAdminOrManagerFilter>();

        // سند قبض — تحصيل من عميل
        vouchers.MapPost("/receipt", async (
            ReceiptVoucherRequest body,
            HttpContext http,
            IMediator mediator,
            IdempotencyStore idempotency,
            ICurrentUser user,
            CancellationToken ct) =>
        {
            var key = ResolveKey(http, body.ClientRequestId);
            if (key is null)
            {
                return ApiResponses.Failure("مفتاح منع التكرار مطلوب (Idempotency-Key) عشان إعادة المحاولة ميعملش سند تاني.");
            }

            if (idempotency.TryGet($"receipt:{key}", out var existing))
            {
                return Results.Ok(ToResponse(existing, "receipt", alreadyProcessed: true));
            }

            if (body.CustomerId == Guid.Empty)
            {
                return ApiResponses.Failure("العميل مطلوب.");
            }

            if (body.Amount <= 0m)
            {
                return ApiResponses.Failure("المبلغ لازم يكون أكبر من صفر.");
            }

            var method = ParseMethod(body.PaymentMethod, out var methodError);
            if (method is null)
            {
                return ApiResponses.Failure(methodError);
            }

            var device = BuildDeviceLabel(ReadDevice(http), body.DeviceModel, body.OsVersion);
            var notes = VoucherSource.BuildNotes(body.Notes, device);

            // مسار الخلفية: تحصيل على الخزينة من غير وردية (مسار الكاشير على الجهاز متغيّرش).
            var result = await mediator.Send(
                new CreateCustomerPaymentCommand(
                    body.CustomerId,
                    DateTime.Today,
                    decimal.Round(body.Amount, 2),
                    method.Value,
                    CustomerPaymentAllocationMode.OnAccount,
                    null,
                    notes,
                    null,
                    AllowWithoutShift: true),
                ct);

            if (!result.IsSuccess || result.Value is null)
            {
                return MapFailure(result.Error);
            }

            var dto = result.Value;
            var record = new IdempotencyRecord("receipt", dto.Id, dto.Number, dto.Amount, DateTime.UtcNow, user.Username, device);
            idempotency.Save($"receipt:{key}", record);

            // الحدود المرجعية: مفيش منع للسند — بس لو تعدّى حد مرجعي بيوصل تنبيه للمالك والمدير.
            await NotifyReferenceLimitsAsync(mediator, body.Amount, "receipt", dto.Number, body.CustomerId, ct);

            return Results.Ok(ToResponse(record, "receipt", alreadyProcessed: false));
        }).AddEndpointFilter(new RequirePermissionFilter(SystemPermission.CustomerPayments));

        // سند صرف — دفع لمورد
        vouchers.MapPost("/payment", async (
            PaymentVoucherRequest body,
            HttpContext http,
            IMediator mediator,
            IdempotencyStore idempotency,
            ICurrentUser user,
            CancellationToken ct) =>
        {
            var key = ResolveKey(http, body.ClientRequestId);
            if (key is null)
            {
                return ApiResponses.Failure("مفتاح منع التكرار مطلوب (Idempotency-Key) عشان إعادة المحاولة ميعملش سند تاني.");
            }

            if (idempotency.TryGet($"payment:{key}", out var existing))
            {
                return Results.Ok(ToResponse(existing, "payment", alreadyProcessed: true));
            }

            if (body.SupplierId == Guid.Empty)
            {
                return ApiResponses.Failure("المورد مطلوب.");
            }

            if (body.Amount <= 0m)
            {
                return ApiResponses.Failure("المبلغ لازم يكون أكبر من صفر.");
            }

            var method = ParseMethod(body.PaymentMethod, out var methodError);
            if (method is null)
            {
                return ApiResponses.Failure(methodError);
            }

            var device = BuildDeviceLabel(ReadDevice(http), body.DeviceModel, body.OsVersion);
            var notes = VoucherSource.BuildNotes(body.Notes, device);

            var result = await mediator.Send(
                new CreateSupplierPaymentCommand(
                    body.SupplierId,
                    DateTime.Today,
                    decimal.Round(body.Amount, 2),
                    method.Value,
                    SupplierPaymentAllocationMode.OnAccount,
                    notes,
                    null),
                ct);

            if (!result.IsSuccess || result.Value is null)
            {
                return MapFailure(result.Error);
            }

            var dto = result.Value;
            var record = new IdempotencyRecord("payment", dto.Id, dto.Number, dto.Amount, DateTime.UtcNow, user.Username, device);
            idempotency.Save($"payment:{key}", record);

            // الحدود المرجعية: نفس القاعدة — تنبيه بس، مفيش رفض.
            await NotifyReferenceLimitsAsync(mediator, body.Amount, "payment", record.Number, null, ct);

            return Results.Ok(ToResponse(record, "payment", alreadyProcessed: false));
        }).AddEndpointFilter(new RequirePermissionFilter(SystemPermission.SupplierPayments));

        // الحدود المرجعية للسندات — قراءة وتعديل. مش حدود منع: تعدّيها بيبعت تنبيه بس.
        vouchers.MapGet("/reference-limits", async (IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetVoucherReferenceLimitsQuery(), ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        vouchers.MapPut("/reference-limits", async (
            VoucherReferenceLimitsRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new UpdateVoucherReferenceLimitsCommand(
                    body.AlertEnabled, body.PerVoucher, body.PerEmployeeDaily, body.PerBranchDaily),
                ct);

            return result.IsSuccess && result.Value is not null
                ? Results.Ok(result.Value)
                : ApiResponses.Failure(result.Error);
        });

        return app;
    }

    /// <summary>
    /// تنبيه الحدود المرجعية — أي فشل هنا ميعطّلش السند: السند نفسه اترحّل خلاص،
    /// والتنبيه مجرد إشارة للمالك والمدير.
    /// </summary>
    private static async Task NotifyReferenceLimitsAsync(
        IMediator mediator,
        decimal amount,
        string kind,
        string? voucherNumber,
        Guid? customerId,
        CancellationToken ct)
    {
        try
        {
            await mediator.Send(
                new CheckVoucherReferenceLimitsCommand(
                    decimal.Round(amount, 2), kind, voucherNumber ?? string.Empty, customerId),
                ct);
        }
        catch
        {
            // مفيش تعطيل للسند لو التنبيه فشل.
        }
    }

    private static int ClampLimit(int? limit) => limit is null or <= 0 ? 50 : Math.Min(limit.Value, 200);

    private static string? ResolveKey(HttpContext http, string? bodyKey)
    {
        var header = http.Request.Headers[IdempotencyHeader].ToString();
        var key = !string.IsNullOrWhiteSpace(header) ? header : bodyKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        key = key.Trim();
        return key.Length > 100 ? key[..100] : key;
    }

    private static string? ReadDevice(HttpContext http)
    {
        var raw = http.Request.Headers[DeviceHeader].ToString();
        return string.IsNullOrWhiteSpace(raw) ? null : Sanitize(raw, 60);
    }

    /// <summary>وصف الجهاز اللي بيظهر على السند: «Android 10 · Xiaomi Redmi 9A».</summary>
    private static string? BuildDeviceLabel(string? shortTag, string? deviceModel, string? osVersion)
    {
        var model = Sanitize(deviceModel, 60);
        var os = Sanitize(osVersion, 40);

        if (model is null && os is null)
        {
            return shortTag;
        }

        if (model is null)
        {
            return os;
        }

        return os is null ? model : $"{os} · {model}";
    }

    private static string? Sanitize(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var clean = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return clean.Length > maxLength ? clean[..maxLength] : clean;
    }

    private static PaymentMethod? ParseMethod(string? value, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return PaymentMethod.Cash;
        }

        if (Enum.TryParse<PaymentMethod>(value.Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        error = "طريقة الدفع غير معروفة. المسموح: Cash أو Card أو BankTransfer أو Cheque.";
        return null;
    }

    private static IResult MapFailure(string? error)
    {
        var message = string.IsNullOrWhiteSpace(error) ? "تعذر إنشاء السند." : error;

        if (message.Contains("وردية", StringComparison.Ordinal))
        {
            return Results.Json(new ApiError(message, "shift_required"), statusCode: StatusCodes.Status409Conflict);
        }

        return ApiResponses.Failure(message);
    }

    private static VoucherResponse ToResponse(IdempotencyRecord record, string kind, bool alreadyProcessed) =>
        new(record.VoucherId, record.Number, record.Amount, kind, alreadyProcessed, record.CreatedAtUtc)
        {
            CreatedBy = record.CreatedBy,
            Device = record.Device,
        };
}
