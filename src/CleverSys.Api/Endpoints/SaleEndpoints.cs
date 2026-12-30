using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Customers;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Lookups;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// شاشة البيع من الموبايل (نقطة البيع): بحث وباركود وقراءة أصناف وعملاء،
/// وإصدار الفاتورة اللي بيمر على <see cref="CreateSalesInvoiceCommand"/> نفسه —
/// نفس الوردية ونفس المخزون ونفس طبقات التكلفة والترحيل المحاسبي اللي في البرنامج.
/// مفيش منطق بيع جديد هنا: النقطة بتحوّل طلب الموبايل لأمر البرنامج وترجّع الإيصال.
/// </summary>
public static class SaleEndpoints
{
    /// <summary>أقصى خصم (نزل السعر) مسموح للكاشير من إجمالي التذكرة — أعلى من كده محتاج مدير.</summary>
    private const decimal CashierDiscountPercent = SaleDiscountPolicy.CashierDiscountPercent;

    public static IEndpointRouteBuilder MapSaleEndpoints(this IEndpointRouteBuilder app)
    {
        var sale = app.MapGroup("/api/sale")
            .AddEndpointFilter<ApiAuthFilter>()
            // البيع محتاج صلاحية نقطة البيع أو المبيعات — زي ما البرنامج بيسمح للكاشير بالاتنين.
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.QuickSale, SystemPermission.Sales));

        // ١) سياق الشاشة: المخازن ونسبة الخصم المسموحة
        sale.MapGet("/context", async (IMediator mediator, ICurrentUser user, CancellationToken ct) =>
        {
            var lookups = await mediator.Send(new GetLookupsQuery(), ct);
            if (!lookups.IsSuccess || lookups.Value is null)
            {
                return ApiResponses.Failure(lookups.Error);
            }

            var warehouses = lookups.Value.Warehouses
                .Select(w => new ApiSaleWarehouseDto(w.Id, w.Name ?? string.Empty))
                .ToList();

            return Results.Ok(new ApiSaleContextDto(
                warehouses,
                // لو فيه مخزن واحد بس نعتبره الافتراضي، وأكتر من واحد يختار الكاشير.
                warehouses.Count == 1 ? warehouses[0].Id : null,
                CashierDiscountPercent,
                CanApproveDiscount(user.Role),
                user.Username ?? string.Empty,
                user.Role?.ToString() ?? string.Empty));
        });

        // ٢) بحث في الأصناف بالاسم أو الكود أو الباركود
        sale.MapGet("/items", async (string? q, int? limit, IMediator mediator, CancellationToken ct) =>
        {
            var pageSize = limit is > 0 and <= 100 ? limit.Value : 30;
            var result = await mediator.Send(new ListItemsQuery(q, PageSize: pageSize), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(result.Value.Items
                .Select(i => new ApiSaleItemHitDto(
                    i.Id,
                    i.Code,
                    i.Name,
                    i.FinalSellingPrice ?? i.DefaultSellingPrice,
                    i.TotalAvailable,
                    i.IsWeighed))
                .ToList());
        });

        // ٣) صنف واحد بتفاصيل وحداته — بيتنادى لما الكاشير يضيف صنف للسلة
        sale.MapGet("/items/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetItemQuery(id), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.NotFound(result.Error ?? "الصنف غير موجود.");
            }

            return Results.Ok(MapItem(result.Value));
        });

        // ٤) باركود: نفس أمر البرنامج بالحرف — بيرفض الصنف الموقوف برسالة واضحة
        sale.MapGet("/items/by-barcode", async (string? code, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new FindItemByBarcodeQuery(code ?? string.Empty), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.NotFound(result.Error ?? "لا يوجد صنف بالباركود ده.");
            }

            var hit = result.Value;
            return Results.Ok(new ApiSaleBarcodeDto(
                MapItem(hit.Item),
                hit.ItemUnitId,
                hit.VariantDescription,
                hit.UnitPriceOverride,
                hit.QuantityOverride));
        });

        // ٥) عملاء البيع الآجل بالرصيد وحد الائتمان
        sale.MapGet("/customers", async (string? q, int? limit, IMediator mediator, CancellationToken ct) =>
        {
            var pageSize = limit is > 0 and <= 100 ? limit.Value : 30;
            var result = await mediator.Send(new ListCustomersQuery(q, PageSize: pageSize), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(result.Value.Items
                .Where(c => c.IsActive)
                .Select(c => new ApiSaleCustomerDto(
                    c.Id,
                    c.Code,
                    c.Name,
                    c.CompanyName,
                    c.Mobile,
                    c.Balance,
                    c.CreditLimit,
                    c.IsActive,
                    c.CustomerTypeName))
                .ToList());
        });

        // ٥-ب) فتح ملف عميل آجل من الموبايل — العميل الجديد بيتسجل وهو واقف على الكاشير.
        // الكود بيتولّد من سلسلة العملاء في البرنامج، والرصيد الافتتاحي صفر،
        // ولو الموبايل متسجل قبل كده بيرجّع الملف الموجود (Existing = true) بدل ملف مكرر.
        sale.MapPost("/customers", async (
            ApiSaleCustomerCreateRequest body,
            IMediator mediator,
            INumberGenerator numbers,
            CancellationToken ct) =>
        {
            var name = body.Name?.Trim() ?? string.Empty;
            if (name.Length < SaleCustomerIntake.MinimumNameLength)
            {
                return ApiResponses.Failure("اسم العميل مطلوب (حرفين على الأقل).");
            }

            if (body.CreditLimit < 0m)
            {
                return ApiResponses.Failure("حد الائتمان لا يمكن يكون بالسالب.");
            }

            var mobile = SaleCustomerIntake.NormalizeMobile(body.Mobile);

            if (mobile is not null)
            {
                var existing = await mediator.Send(new FindCustomerByMobileQuery(mobile), ct);
                if (!existing.IsSuccess)
                {
                    return ApiResponses.Failure(existing.Error);
                }

                if (existing.Value is { } found)
                {
                    return Results.Ok(new ApiSaleCustomerCreatedDto(
                        new ApiSaleCustomerDto(
                            found.Id,
                            found.Code,
                            found.Name,
                            found.CompanyName,
                            found.Contact.Mobile,
                            found.OpeningBalance,
                            found.CreditLimit,
                            found.IsActive,
                            found.CustomerType.ToString()),
                        Existing: true));
                }
            }

            var code = await numbers.NextAsync(NumberSeries.Customer, ct);
            var created = await mediator.Send(new CreateCustomerCommand(
                SaleCustomerIntake.ParseType(body.CustomerType),
                code,
                string.IsNullOrWhiteSpace(body.CompanyName) ? name : body.CompanyName.Trim(),
                name,
                CardNumber: null,
                new ContactDto(
                    string.IsNullOrWhiteSpace(body.Address) ? null : body.Address.Trim(),
                    string.IsNullOrWhiteSpace(body.City) ? null : body.City.Trim(),
                    string.IsNullOrWhiteSpace(body.Phone) ? null : body.Phone.Trim(),
                    mobile),
                OpeningBalance: 0m,
                CreditLimit: body.CreditLimit,
                CurrencyId: null,
                AreaId: null), ct);

            if (!created.IsSuccess || created.Value is null)
            {
                return ApiResponses.Failure(created.Error);
            }

            var customer = created.Value;
            return Results.Ok(new ApiSaleCustomerCreatedDto(
                new ApiSaleCustomerDto(
                    customer.Id,
                    customer.Code,
                    customer.Name,
                    customer.CompanyName,
                    customer.Contact.Mobile,
                    customer.OpeningBalance,
                    customer.CreditLimit,
                    customer.IsActive,
                    customer.CustomerType.ToString()),
                Existing: false));
        });

        // ٦) إصدار فاتورة البيع
        sale.MapPost("/invoices", async (
            ApiSaleInvoiceRequest body,
            IMediator mediator,
            ICurrentUser user,
            IRepository<SalesInvoice> invoices,
            IRepository<User> users,
            IRepository<CashierShift> shifts,
            IPasswordHasher passwordHasher,
            CancellationToken ct) =>
        {
            if (user.UserId is not { } userId)
            {
                return ApiResponses.Unauthorized("سجّل الدخول من جديد.");
            }

            if (body.Lines is null || body.Lines.Count == 0)
            {
                return ApiResponses.Failure("التذكرة فاضية — ضيف صنف واحد على الأقل.");
            }

            if (body.WarehouseId == Guid.Empty)
            {
                return ApiResponses.Failure("اختر المخزن أولاً.");
            }

            var paymentType = ParsePaymentType(body.PaymentType);
            if (paymentType is null)
            {
                return ApiResponses.Failure("نوع الدفع غير معروف — كاش أو آجل.");
            }

            if (paymentType == PaymentType.Credit && body.CustomerId is null)
            {
                return ApiResponses.Failure("البيع الآجل يتطلب اختيار عميل.");
            }

            // الوردية: صاحب المحل والمدير يقدروا يبيعوا على أي وردية مفتوحة.
            // أي حد تاني أي shiftId جاي منه بيتجاهل — الأمر بيحدد ورديته هو بنفسه
            // ويرفض لو مفيش وردية مفتوحة باسمه.
            Guid? cashierShiftId = null;

            if (body.ShiftId is { } requestedShiftId && CanApproveDiscount(user.Role))
            {
                var requestedShift = await shifts.Query()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == requestedShiftId && !s.IsDeleted, ct);

                if (requestedShift is null)
                {
                    return ApiResponses.Failure("الوردية المختارة غير موجودة.");
                }

                if (requestedShift.Status != ShiftStatus.Open)
                {
                    return ApiResponses.Failure("الوردية المختارة مقفولة — اختار وردية مفتوحة.");
                }

                cashierShiftId = requestedShift.Id;
            }

            // قاعدة صاحب المحل: الوردية المفتوحة على النظام لازم تكون وردية اللي داخل.
            // لو فيه وردية مفتوحة على اسم حد تاني (حتى مدير النظام) البيع بيترفض —
            // الفحص هنا على السيرفر كمان، مش في التطبيق بس. القاعدة نفسها في
            // ShiftOwnershipPolicy ومغطاة باختبارات وحدة.
            if (!ShiftOwnershipPolicy.CanUseAnyShift(user.Role))
            {
                var openResult = await mediator.Send(new ListOpenShiftsQuery(), ct);
                var blockReason = ShiftOwnershipPolicy.ForeignShiftBlockReason(
                    user.Role,
                    userId,
                    openResult.IsSuccess ? openResult.Value : null);

                if (blockReason is not null)
                {
                    return ApiResponses.Forbidden(blockReason);
                }
            }

            // منع تكرار الفاتورة: نفس clientRequestId = نفس الفاتورة، مش فاتورة تانية.
            // العلامة بتتحفظ في ملاحظات الفاتورة، فالمطابقة بتشتغل حتى بعد إعادة تشغيل الخدمة.
            var requestMarker = string.IsNullOrWhiteSpace(body.ClientRequestId)
                ? null
                : $"[req:{body.ClientRequestId.Trim()}]";

            if (requestMarker is not null)
            {
                var since = DateTime.Today.AddDays(-7);
                var alreadySaved = await invoices.Query()
                    .AsNoTracking()
                    .Where(i => !i.IsDeleted
                                && i.InvoiceDate >= since
                                && i.Notes != null
                                && i.Notes.Contains(requestMarker))
                    .OrderByDescending(i => i.InvoiceDate)
                    .FirstOrDefaultAsync(ct);

                if (alreadySaved is not null)
                {
                    var saved = await mediator.Send(new GetSalesInvoiceQuery(alreadySaved.Id), ct);
                    if (saved.IsSuccess && saved.Value is not null)
                    {
                        // الخصم مش معروف من الفاتورة المحفوظة (اتسجل كسعر بند)، فبنرجعه صفر.
                        return Results.Ok(MapReceipt(saved.Value, 0m, 0m, null, alreadyProcessed: true));
                    }
                }
            }

            // أسعار الأصناف بتتقرأ من قاعدة البيانات، مش من الطلب:
            // كده مفيش حد يقدر ينزّل السعر في الطلب ويلف حول سقف الخصم.
            var itemCache = new Dictionary<Guid, ItemDto>();
            var lines = new List<SalesLineRequest>(body.Lines.Count);
            decimal catalogueTotal = 0m;
            decimal chargedTotal = 0m;

            foreach (var line in body.Lines)
            {
                if (line.Quantity <= 0m)
                {
                    return ApiResponses.Failure("الكمية لازم تكون أكبر من صفر.");
                }

                if (line.UnitPrice < 0m)
                {
                    return ApiResponses.Failure("سعر البيع لا يمكن يكون سالب.");
                }

                if (!itemCache.TryGetValue(line.ItemId, out var item))
                {
                    var itemResult = await mediator.Send(new GetItemQuery(line.ItemId), ct);
                    if (!itemResult.IsSuccess || itemResult.Value is null)
                    {
                        return ApiResponses.Failure(itemResult.Error ?? "الصنف غير موجود.");
                    }

                    item = itemResult.Value;
                    itemCache[item.Id] = item;
                }

                if (!item.IsActive)
                {
                    return ApiResponses.Failure($"الصنف «{item.Name}» موقوف — مش متاح للبيع.");
                }

                var unit = item.Units.FirstOrDefault(u => u.Id == line.ItemUnitId);
                if (unit is null)
                {
                    return ApiResponses.Failure($"الوحدة المحددة غير مسجلة للصنف {item.Name}.");
                }

                // الكمية بتتقرّب حسب نوع القياس: وزن ٣ خانات (جرام)، طول خانتين (سنتيمتر)، عدد بدون كسور.
                // عشان الأصناف اللي بتتباع بالكيلو/المتر تتسجل بأرقام مضبوطة مش 0.30000000000000004.
                var measurementKind = SaleMeasurement.Kind(unit.UnitName, item.IsWeighed);
                var quantity = SaleMeasurement.RoundQuantity(line.Quantity, measurementKind);
                if (quantity <= 0m)
                {
                    return ApiResponses.Failure(
                        $"كمية الصنف «{item.Name}» أقل من أقل وحدة قياس مسموحة ({SaleMeasurement.Label(measurementKind)}).");
                }

                var cataloguePrice = unit.FinalSellingPrice ?? unit.DefaultSellingPrice;
                catalogueTotal += cataloguePrice * quantity;
                chargedTotal += line.UnitPrice * quantity;

                lines.Add(new SalesLineRequest(
                    line.ItemId,
                    line.ItemUnitId,
                    quantity,
                    cataloguePrice,
                    line.UnitPrice,
                    0m,
                    string.IsNullOrWhiteSpace(line.ScannedBarcode) ? null : line.ScannedBarcode.Trim(),
                    string.IsNullOrWhiteSpace(line.VariantDescription) ? null : line.VariantDescription.Trim()));
            }

            // خصم على إجمالي الفاتورة (مش على بند): بيتحقق إنه مش سالب ومش أكبر من إجمالي التذكرة.
            var invoiceDiscount = SaleDiscountPolicy.NormalizeInvoiceDiscount(body.InvoiceDiscount);

            if (invoiceDiscount > chargedTotal)
            {
                return ApiResponses.Failure(
                    $"خصم الفاتورة ({invoiceDiscount:N2}) أكبر من إجمالي التذكرة ({chargedTotal:N2}).");
            }

            // سقف الخصم: الكاشير ينزل بالسعر لحد 5% من إجمالي التذكرة، وأكتر من كده بموافقة مدير.
            // الخصم اللي بيتحسب على السقف = خصم البنود + خصم الفاتورة، عشان محدش يلف حول السقف.
            var discountGiven = SaleDiscountPolicy.TotalDiscount(catalogueTotal, chargedTotal, invoiceDiscount);
            var discountCeiling = SaleDiscountPolicy.Ceiling(catalogueTotal);

            string? approvedBy = null;

            if (SaleDiscountPolicy.NeedsApproval(discountGiven, discountCeiling) && !CanApproveDiscount(user.Role))
            {
                if (string.IsNullOrWhiteSpace(body.ManagerUsername) || string.IsNullOrWhiteSpace(body.ManagerPassword))
                {
                    return ApiResponses.Forbidden(
                        $"الخصم {discountGiven:N2} أكبر من المسموح للكاشير ({discountCeiling:N2}). محتاج كلمة مرور مدير.");
                }

                // بنتحقق من كلمة مرور المدير هنا مباشرةً (بدون تسجيل دخول)
                // عشان جلسة الكاشير تفضل هي اللي بتكتب الفاتورة والوردية.
                var managerUsername = body.ManagerUsername.Trim();
                var manager = await users.Query()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Username == managerUsername && !u.IsDeleted, ct);

                if (manager is null
                    || !manager.IsActive
                    || string.IsNullOrEmpty(manager.PasswordHash)
                    || !passwordHasher.Verify(body.ManagerPassword, manager.PasswordHash))
                {
                    return ApiResponses.Forbidden("كلمة مرور المدير غير صحيحة.");
                }

                if (!CanApproveDiscount(manager.Role))
                {
                    return ApiResponses.Forbidden("الموظف اللي دخل مش مدير — لازم مدير أو صاحب المحل يوافق على الخصم.");
                }

                approvedBy = manager.DisplayName;
            }

            var notes = new List<string>();
            if (!string.IsNullOrWhiteSpace(body.Notes))
            {
                notes.Add(body.Notes.Trim());
            }

            if (approvedBy is not null)
            {
                notes.Add($"[خصم {discountGiven:N2} بموافقة المدير {approvedBy}]");
            }

            if (requestMarker is not null)
            {
                notes.Add(requestMarker);
            }

            var netChargedTotal = chargedTotal - invoiceDiscount;
            var paidAmount = paymentType == PaymentType.Cash
                ? netChargedTotal
                : Math.Clamp(body.PaidAmount, 0m, netChargedTotal);

            var command = new CreateSalesInvoiceCommand(
                InvoiceDate: DateTime.Now,
                CustomerId: paymentType == PaymentType.Cash ? null : body.CustomerId,
                WarehouseId: body.WarehouseId,
                PaymentType: paymentType.Value,
                // وردية صاحب المحل/المدير المختارة، أو null فيتحدد جوّه الأمر (وردية المستخدم المفتوحة).
                CashierShiftId: cashierShiftId,
                CreatedByUserId: null,
                PaidAmount: paidAmount,
                InstallmentCount: null,
                DownPayment: null,
                Notes: notes.Count == 0 ? null : string.Join("\n", notes),
                Items: lines,
                AllowExpiredLots: body.AllowExpiredLots,
                InvoiceDiscount: invoiceDiscount);

            var result = await mediator.Send(command, ct);
            if (!result.IsSuccess || result.Value is null)
            {
                var message = result.Error ?? "تعذر حفظ الفاتورة.";

                // بضاعة من دفعة منتهية: التطبيق بيعرض تأكيد ويعيد الإرسال بـ AllowExpiredLots.
                if (!body.AllowExpiredLots && message.Contains("منتهية الصلاحية", StringComparison.Ordinal))
                {
                    return Results.Json(
                        new ApiError(message, "expired_lots"),
                        statusCode: StatusCodes.Status409Conflict);
                }

                return ApiResponses.Failure(message);
            }

            return Results.Ok(MapReceipt(result.Value, discountGiven, discountCeiling, approvedBy, alreadyProcessed: false));
        });

        // ٧) طباعة إيصال البيع على طابعة جهاز المحل — نفس أمر الطباعة اللي في البرنامج
        sale.MapPost("/invoices/{id:guid}/print", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new EnqueuePrintJobCommand(ReceiptDocumentType.SaleReceipt, id), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.Failure(result.Error);
            }

            return Results.Ok(new ApiSalePrintDto(result.Value.Id, result.Value.DocumentNumber));
        });

        // ٧ب) فاتورة ببنودها وكمياتها القابلة للرد — شاشة المرتجع على الموبايل
        sale.MapGet("/invoices/{id:guid}", async (
            Guid id,
            IMediator mediator,
            CleverSys.Application.Abstractions.IRepository<SalesReturnItem> returnItems,
            CleverSys.Application.Abstractions.IRepository<SalesReturn> returns,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetSalesInvoiceQuery(id), ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return ApiResponses.NotFound(result.Error ?? "الفاتورة غير موجودة.");
            }

            var invoice = result.Value;

            var returned = await (
                    from ri in returnItems.Query()
                    join r in returns.Query() on ri.SalesReturnId equals r.Id
                    where !r.IsDeleted && r.SalesInvoiceId == invoice.Id
                    group ri by ri.SalesInvoiceItemId into g
                    select new { SalesInvoiceItemId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                .ToListAsync(ct);

            var returnedMap = returned.ToDictionary(x => x.SalesInvoiceItemId, x => x.Quantity);

            return Results.Ok(new
            {
                id = invoice.Id,
                number = invoice.Number,
                invoiceDate = invoice.InvoiceDate,
                customerId = invoice.CustomerId,
                customerName = invoice.CustomerName,
                total = invoice.Total,
                paidAmount = invoice.PaidAmount,
                returnedAmount = invoice.ReturnedAmount,
                isOld = invoice.InvoiceDate.Date < DateTime.Today.AddDays(-7),
                items = invoice.Items.Select(i => new
                {
                    salesInvoiceItemId = i.Id,
                    itemName = i.ItemName,
                    unitName = i.ItemUnitName,
                    quantity = i.Quantity,
                    alreadyReturned = returnedMap.GetValueOrDefault(i.Id),
                    returnable = i.Quantity - returnedMap.GetValueOrDefault(i.Id),
                    unitPrice = i.Quantity > 0 ? i.LineTotal / i.Quantity : i.FinalPrice,
                }).ToList(),
            });
        });

        // ٨) مرتجع بضوابط من الموبايل: سبب إلزامي، كاش أو رصيد على حساب العميل،
        // والقديم (أكثر من أسبوع) بموافقة صاحب المحل بس.
        sale.MapPost("/returns", async (
            ApiSalesReturnRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var mode = body.RefundMode?.Trim().ToLowerInvariant() switch
            {
                "cash" => SalesReturnRefundMode.Cash,
                "credit" or "customercredit" => SalesReturnRefundMode.CustomerCredit,
                _ => SalesReturnRefundMode.Auto,
            };

            var result = await mediator.Send(
                new CreateSalesReturnCommand(
                    body.SalesInvoiceId,
                    body.WarehouseId,
                    body.Notes,
                    (body.Items ?? []).Select(i => new SalesReturnLineRequest(i.SalesInvoiceItemId, i.Quantity)).ToList(),
                    body.Reason,
                    mode),
                ct);

            return result.IsSuccess && result.Value is not null
                ? Results.Ok(new
                {
                    id = result.Value.Id,
                    number = result.Value.Number,
                    total = result.Value.Total,
                    returnDate = result.Value.ReturnDate,
                })
                : ApiResponses.Failure(result.Error);
        }).AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Sales));

        return app;
    }

    private static bool CanApproveDiscount(UserRole? role) => role is UserRole.Admin or UserRole.Manager;

    private static PaymentType? ParsePaymentType(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "cash" or "كاش" => PaymentType.Cash,
        "credit" or "آجل" or "اجل" => PaymentType.Credit,
        _ => null,
    };

    private static ApiSaleItemDetailsDto MapItem(ItemDto item)
    {
        var baseUnit = item.Units.FirstOrDefault(u => u.ConversionFactor == 1m) ?? item.Units.FirstOrDefault();

        var baseUnitName = baseUnit?.UnitName ?? string.Empty;

        return new ApiSaleItemDetailsDto(
            item.Id,
            item.Code,
            item.Name,
            item.IsActive,
            baseUnitName,
            baseUnit is null
                ? item.FinalSellingPrice ?? item.DefaultSellingPrice
                : baseUnit.FinalSellingPrice ?? baseUnit.DefaultSellingPrice,
            item.Stocks.Sum(s => s.AvailableQuantity),
            item.Units
                .Select(u => new ApiSaleUnitDto(
                    u.Id,
                    u.UnitName,
                    u.ConversionFactor,
                    u.FinalSellingPrice ?? u.DefaultSellingPrice,
                    u.WholesalePrice,
                    SaleMeasurement.Kind(u.UnitName, item.IsWeighed)))
                .ToList(),
            item.ExpiryDate,
            item.IsWeighed,
            SaleMeasurement.Kind(baseUnitName, item.IsWeighed));
    }

    private static ApiSaleReceiptDto MapReceipt(
        SalesInvoiceDto invoice,
        decimal discountGiven,
        decimal discountCeiling,
        string? approvedBy,
        bool alreadyProcessed) =>
        new(
            invoice.Id,
            invoice.Number,
            invoice.InvoiceDate,
            invoice.PaymentType == PaymentType.Cash ? "cash" : "credit",
            invoice.CustomerId,
            invoice.CustomerName,
            invoice.WarehouseName ?? string.Empty,
            invoice.SubTotal,
            invoice.DiscountAmount,
            invoice.InvoiceDiscountAmount,
            invoice.Total,
            invoice.PaidAmount,
            invoice.RemainingAmount,
            discountGiven,
            discountCeiling,
            approvedBy,
            alreadyProcessed,
            invoice.Items
                .Select(i => new ApiSaleReceiptLineDto(
                    i.ItemId,
                    i.ItemName,
                    i.ItemUnitName,
                    i.Quantity,
                    i.FinalPrice,
                    i.LineTotal))
                .ToList());
}


