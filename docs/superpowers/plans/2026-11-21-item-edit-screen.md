# Item Edit Screen Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** تمكين المستخدم من تعديل بيانات صنف موجود من الواجهة عبر شاشة `/items/{Id:guid}`، مع إصلاح `UpdateItemCommand` ليحفظ الوحدات والباركودات بأمان.

**Architecture:** نضيف صفحة Blazor جديدة تقرأ الصنف بـ `GetItemQuery` وتكتبه بـ `UpdateItemCommand`. في طبقة Application نستبدل مسح/إعادة إنشاء الوحدات والباركودات بالمطابقة في المكان (حسب `UnitOfMeasureId` للوحدات، وحسب `Id` ثم قيمة الباركود للباركودات)، لأن فواتير المبيعات/الشراء تشير إلى `ItemUnitId` بـ `Restrict`. لا يوجد REST API؛ كل شيء يمر عبر MediatR.

**Tech Stack:** .NET 10, MAUI Blazor Hybrid, EF Core / SQL Server, MediatR, FluentValidation, bUnit + Moq + xUnit.

**Spec:** `docs/superpowers/specs/2026-11-21-item-edit-screen-design.md`

## Global Constraints

- لا تعديل على `src/CleverSys.App/Components/Pages/ItemNew.razor` (تعديلات غير محفوظة للمستخدم).
- لا تغيير في `Code`؛ لا حذف للوحدات؛ لا تعديل على الرصيد/المخزون أو `IsWeighed`/`WeightCode`.
- لا migration — لا حقول جديدة في قاعدة البيانات.
- كل رسائل الخطأ المعروضة للمستخدم عربية، بنفس نمط الرسائل الموجود في `CreateItemCommandHandler`.
- لا لمس لترتيب الفهارس أو `AppDbContextModelSnapshot` (فيه انحراف معروف؛ لا نُولّد migration في هذه المهمة).
- الأوامر تُشغَّل من جذر الحل `D:\VCProjcts\CleverSys`.

## Review Focus

| الخطر | الاختبار الذي يثبته | المهمة |
|---|---|---|
| حذف وحدة مستخدمة في فاتورة يكسر FK | `UpdateItem_ExistingUnitKeepsIdentity_AndBarcodeResolvesToIt` | 2 |
| تعديل قيمة باركود يعيد إنشاء صف ويتعارض مع الفهرس الفريد | `UpdateItem_EditedBarcodeKeepsItsRowId` | 2 |
| معرّف وحدة الباركود يُفهم كـ `ItemUnitId` بدل `UnitOfMeasureId` | `UpdateItem_BarcodeUnitOfMeasureResolvesToItemUnit` | 2 |
| تاريخ انتهاء قبل الإنتاج يمر عبر المدقق ثم يرمي استثناءً خاماً | `UpdateItem_ExpiryBeforeProduction_FriendlyFailure` | 2 |
| شاشة التعديل ترسل قيم الصنف الخاطئة/لا ترسل `Id` الباركود | `ItemEdit_SaveSuccess_SendsUpdateItemCommandWithIds` | 3 |

## هيكل الملفات

- `src/CleverSys.Domain/Entities/ItemUnit.cs` — إضافة `Update(...)` موحّدة (تפרیق `SetConversionFactor` + `UpdatePricing` في استدعاء واحد).
- `src/CleverSys.Application/Features/Items/CreateItemCommand.cs` — إضافة `Id?` اختياري إلى `BarcodeRequest` (آخر معامل، حتى لا تكسر الاستدعاءات الحالية).
- `src/CleverSys.Application/Features/Items/UpdateItemCommand.cs` — منطق المطابقة في المكان + تحقق إضافي + ترجمة أخطاء الحفظ.
- `src/CleverSys.App/Components/Pages/ItemEdit.razor` — صفحة جديدة (نسخة معدّلة من `ItemNew.razor`).
- `src/CleverSys.App/Components/Pages/Items.razor` — زر ✎ في `.card-footer`.
- `tests/CleverSys.Domain.Tests/ItemUnitTests.cs` — اختبارات دالة `Update` (ملف جديد).
- `tests/CleverSys.IntegrationTests/ItemUpdateIntegrationTests.cs` — اختبارات المعالج على SQL Server (ملف جديد).
- `tests/CleverSys.ComponentTests/Pages/ItemEditTests.cs` — اختبارات الصفحة (ملف جديد).
- `tests/CleverSys.ComponentTests/Pages/ItemsTests.cs` — اختبار رابط التعديل (تعديل).
- `tests/CleverSys.ComponentTests/Support/TestData.cs` — مساعد `ItemDto` مع باركودات/وحدات محددة (تعديل طفيف إن لزم).

---

### Task 1: `ItemUnit.Update(...)` في النطاق

**Files:**
- Modify: `src/CleverSys.Domain/Entities/ItemUnit.cs` (بعد `UpdatePricing` في السطر 73)
- Test: `tests/CleverSys.Domain.Tests/ItemUnitTests.cs` (جديد)

**Interfaces:**
- Produces: `public void ItemUnit.Update(decimal conversionFactor, decimal purchaseCost, decimal defaultSellingPrice, decimal? finalSellingPrice = null)` — يتحقق من `conversionFactor > 0` وعدم سالبية الأسعار، يعيّن القيم الأربع، يستدعي `Touch()`.

- [ ] **Step 1: اكتب الاختبار الفاشل**

```csharp
using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

public sealed class ItemUnitTests
{
    [Fact]
    public void Update_ChangesFactorAndPricing_AndTouches()
    {
        var unit = ItemUnit.Create(Guid.NewGuid(), Guid.NewGuid(), 1m, 10m, 20m);

        unit.Update(2m, 18m, 150m, 140m);

        Assert.Equal(2m, unit.ConversionFactor);
        Assert.Equal(18m, unit.PurchaseCost);
        Assert.Equal(150m, unit.DefaultSellingPrice);
        Assert.Equal(140m, unit.FinalSellingPrice);
        Assert.NotNull(unit.ModifiedAt);
    }

    [Fact]
    public void Update_WithZeroFactor_Throws()
    {
        var unit = ItemUnit.Create(Guid.NewGuid(), Guid.NewGuid(), 1m, 10m, 20m);
        Assert.Throws<ArgumentOutOfRangeException>(() => unit.Update(0m, 10m, 20m));
    }
}
```

- [ ] **Step 2: شغّل الاختبار وتأكد أنه يفشل**

Run: `dotnet test tests/CleverSys.Domain.Tests/CleverSys.Domain.Tests.csproj --filter FullyQualifiedName~ItemUnitTests`
Expected: FAIL — `ItemUnit` لا يحتوي `Update`.

- [ ] **Step 3: نفّذ الدالة**

أضف `Update(...)` في `ItemUnit.cs` بنفس قواعد التحقق الموجودة في `SetConversionFactor` و`UpdatePricing`، مع استدعاء `Touch()` مرة واحدة في النهاية. لا تحذف الدالتين القديمتين.

- [ ] **Step 4: شغّل الاختبار وتأكد أنه ينجح**

Run: `dotnet test tests/CleverSys.Domain.Tests/CleverSys.Domain.Tests.csproj --filter FullyQualifiedName~ItemUnitTests`
Expected: PASS (2 اختبارات).

- [ ] **Step 5: Commit**

```bash
git add src/CleverSys.Domain/Entities/ItemUnit.cs tests/CleverSys.Domain.Tests/ItemUnitTests.cs
git commit -m "feat: add atomic ItemUnit.Update for in-place edits"
```

---

### Task 2: إصلاح `UpdateItemCommand` (المطابقة في المكان + التحقق)

**Files:**
- Modify: `src/CleverSys.Application/Features/Items/CreateItemCommand.cs:11`
- Modify: `src/CleverSys.Application/Features/Items/UpdateItemCommand.cs:30-48, 96-134`
- Test: `tests/CleverSys.IntegrationTests/ItemUpdateIntegrationTests.cs` (جديد، `[Collection("db")]`)

**Interfaces:**
- Consumes: `ItemUnit.Update(...)` من Task 1؛ `CreateItemCommandHandler.TranslateSaveError(DbUpdateException)` و`ComputeWeightCode(...)` (دوال `internal static` موجودة).
- Produces: `BarcodeRequest(string Barcode, bool IsPrimary, Guid? ItemUnitId = null, string? Description = null, Guid? Id = null)`؛ `UpdateItemCommand` بنفس التوقيع الحالي.

- [ ] **Step 1: اكتب اختبارات التكامل الفاشلة**

أنشئ `ItemUpdateIntegrationTests.cs` باستخدام `TestFixture` و`ISender` كما في `ItemCreationIntegrationTests`، مع أربع نظائر:

```csharp
[Collection("db")]
public sealed class ItemUpdateIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task UpdateItem_ExistingUnitKeepsIdentity_AndBarcodeResolvesToIt()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var piece = await scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>()
            .Query().FirstAsync(u => u.Name == "قطعة");

        var created = await sender.Send(new CreateItemCommand("ITM-UPD-1", "صنف تحديث", null, null, null, null,
            10m, 100m, null, null, null, null,
            [new ItemUnitRequest(piece.Id, 1, 10m, 100m, 100m)],
            [new BarcodeRequest("6290000000101", true, piece.Id)], []));
        Assert.True(created.IsSuccess, created.Error);

        var originalUnitId = created.Value.Units[0].Id;
        var result = await sender.Send(new UpdateItemCommand(created.Value.Id, "صنف معدّل", null, null, null, null,
            12m, 120m, null, null, null, null, true,
            [new ItemUnitRequest(piece.Id, 1, 12m, 120m, 120m)],
            [new BarcodeRequest("6290000000101", true, piece.Id, null, created.Value.Barcodes[0].Id)]));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(originalUnitId, result.Value.Units[0].Id);
        Assert.Equal(originalUnitId, result.Value.Barcodes[0].ItemUnitId);

        var persisted = await items.Query().AsNoTracking()
            .Include(i => i.Units).SingleAsync(i => i.Id == created.Value.Id);
        Assert.Equal(originalUnitId, Assert.Single(persisted.Units).Id);
    }

    [Fact]
    public async Task UpdateItem_BarcodeUnitOfMeasureResolvesToItemUnit()
    {
        // أنشئ صنفاً بوحدتين (قطعة + كرتونة)، الباركود على الكرتونة بـ carton.Id (UnitOfMeasure).
        // حدّثه بنفس الوحدات والباركود مع Id الباركود؛ تأكد أن ItemUnitId = معرّف وحدة الكرتونة
        // وأن ConversionFactor = 2 في result.Value.
    }

    [Fact]
    public async Task UpdateItem_EditedBarcodeKeepsItsRowId()
    {
        // أنشئ صنفاً بباركودين، حدّث قيمة أحدهما مع تمرير Id الخاص به،
        // وتأكد أن معرّف الصف لم يتغير والباركود الآخر ما زال موجوداً.
    }

    [Fact]
    public async Task UpdateItem_ExpiryBeforeProduction_FriendlyFailure()
    {
        var result = await sender.Send(new UpdateItemCommand(Guid.NewGuid(), "صنف", null, null, null, null,
            0m, 1m, null, new DateOnly(2026, 6, 1), new DateOnly(2026, 5, 1), null, true,
            [new ItemUnitRequest(piece.Id, 1, 0m, 1m)], []));

        Assert.False(result.IsSuccess);
        Assert.Contains("تاريخ الانتهاء", result.Error);
    }
}
```

- [ ] **Step 2: شغّل الاختبارات وتأكد أنها تفشل**

Run: `dotnet test tests/CleverSys.IntegrationTests/CleverSys.IntegrationTests.csproj --filter FullyQualifiedName~ItemUpdateIntegrationTests`
Expected: FAIL — `BarcodeRequest` لا يقبل `Id`، والتحديث يحذف الوحدة (أو يفشل بـ FK).

- [ ] **Step 3: أضف `Id` إلى `BarcodeRequest`**

في `CreateItemCommand.cs:11` أضف المعامل الاختياري الأخير `Guid? Id = null` دون تغيير الترتيب الحالي. لا تلمس منطق `CreateItemCommandHandler`.

- [ ] **Step 4: أصلح `UpdateItemCommandValidator`**

أضف:
- `RuleFor(x => x.ExpiryDate).GreaterThanOrEqualTo(x => x.ProductionDate).When(...)` بنفس رسالة `CreateItemCommandValidator`.
- `RuleForEach(x => x.Barcodes).ChildRules(b => b.RuleFor(x => x.Barcode).NotEmpty()...)`.

- [ ] **Step 5: أعد كتابة منطق الحفظ في `UpdateItemCommandHandler`**

استبدل الكتلة من `item.Barcodes.Clear()` إلى `EnsurePrimaryBarcodeOrDefault` (الأسطر 116-130) بالتالي:

1. ابنِ `existingUnits = item.Units.ToDictionary(u => u.UnitOfMeasureId, u => u.Id)` قبل أي تعديل.
2. لكل `unit` في الطلب: إن وُجد في `existingUnits` استدعِ `existing.Update(...)`؛ وإلا `item.AddUnit(...)` (أول وحدة جديدة يجب أن بمعامل 1 — القاعدة الحالية). **لا تستدعِ `Clear()` أبداً.**
3. ابنِ `existingBarcodes = item.Barcodes.ToList()` وخريطتين: بالإصدار `Id` وبالقيمة المُطبعّة (`Trim` + `OrdinalIgnoreCase`).
4. لكل `barcode` في الطلب: اختر صفاً موجوداً إما بـ `Id` أو (إن لم يُوجد) بقيمة الباركود؛ إن وُجد استخدم `ChangeBarcode` و`UpdateVariantDescription` و`SetUnit` و`SetPrimary`، وإلا `item.AddBarcode(...)`.
5. احلّ `barcode.ItemUnitId` (القادم كـ `UnitOfMeasureId`) إلى معرّف `ItemUnit` عبر الخريطة من الخطوة 1، مع رسالة الفشل نفسها الموجودة في `CreateItemCommandHandler:159`.
6. احذف من `item.Barcodes` فقط الصفوف الموجودة التي لم تُستخدم في الطلب (هذا يمنع تعارض الفهرس الفريد عند إعادة استخدام قيمة باركود محذوفة في نفس الحفظ).
7. استدعِ `item.EnsurePrimaryBarcodeOrDefault(item.Code)`.

ثم غلّف `await unitOfWork.SaveChangesAsync(ct)` بـ try/catch يستدعي `CreateItemCommandHandler.TranslateSaveError(ex)` عند `DbUpdateException`.

- [ ] **Step 6: شغّل الاختبارات وتأكد أنها تنجح**

Run: `dotnet test tests/CleverSys.IntegrationTests/CleverSys.IntegrationTests.csproj --filter FullyQualifiedName~ItemUpdateIntegrationTests`
Expected: PASS (4 اختبارات). يتطلب SQL Server ومتغير البيئة `CleverSys_Conn` (كما في بقية اختبارات التكامل).

- [ ] **Step 7: شغّل اختبارات التكامل كاملة للتأكد من عدم انكسار الإنشاء**

Run: `dotnet test tests/CleverSys.IntegrationTests/CleverSys.IntegrationTests.csproj`
Expected: PASS.

- [ ] **Step 8: Commit**

```bash
git add src/CleverSys.Application/Features/Items/CreateItemCommand.cs src/CleverSys.Application/Features/Items/UpdateItemCommand.cs tests/CleverSys.IntegrationTests/ItemUpdateIntegrationTests.cs
git commit -m "fix: update items in place without breaking invoice unit references"
```

---

### Task 3: صفحة `ItemEdit.razor`

**Files:**
- Create: `src/CleverSys.App/Components/Pages/ItemEdit.razor`
- Test: `tests/CleverSys.ComponentTests/Pages/ItemEditTests.cs` (جديد)

**Interfaces:**
- Consumes: `GetItemQuery(Guid)`, `GetLookupsQuery`, `UpdateItemCommand(...)`, `BarcodeRequest(..., Id)` من Task 2؛ `ComponentTestFactory.Create`, `TestData.Lookups()`, `TestData.Item()`, `SenderSetup.Returns/Fails`.
- Produces: مكوّن بـ `@page "/items/{Id:guid}"` و`[Parameter] public Guid Id { get; set; }`؛ يعرض `.form-row-card`، `#item-code` للقراءة فقط، و`.actions-row button` للحفظ.

- [ ] **Step 1: اكتب اختبارات المكوّن الفاشلة**

```csharp
using Bunit;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Lookups;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class ItemEditTests
{
    private static void WithData(Mock<ISender> sender, ItemDto item)
    {
        sender.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
        sender.Returns<GetItemQuery, ItemDto>(item);
        sender.Returns<UpdateItemCommand, ItemDto>(item);
    }

    [Fact]
    public void ItemEdit_LoadFailure_ShowsErrorAndNoForm()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
                s.Fails<GetItemQuery, ItemDto>("الصنف غير موجود.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemEdit>(
            p => p.Add(c => c.Id, Guid.NewGuid()));

        Assert.Contains("الصنف غير موجود", cut.Find(".inline-msg.error").TextContent);
        Assert.Equal(0, cut.FindAll(".form-row-card").Count);
    }

    [Fact]
    public void ItemEdit_LoadedItem_ShowsReadOnlyCodeAndName()
    {
        var item = TestData.Item(name: "شامبو", code: "1001");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemEdit>(
            p => p.Add(c => c.Id, item.Id));

        Assert.Equal("1001", cut.Find("#item-code").GetAttribute("value"));
        Assert.True(cut.Find("#item-code").HasAttribute("readonly"));
        Assert.Equal("شامبو", cut.Find("#item-name").GetAttribute("value"));
        Assert.DoesNotContain("رصيد افتتاحي", cut.Markup);
    }

    [Fact]
    public void ItemEdit_UnitsHaveNoRemoveButton()
    {
        var item = TestData.Item();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemEdit>(
            p => p.Add(c => c.Id, item.Id));

        var unitsCard = cut.FindAll(".form-row-card")
            .First(c => c.TextContent.Contains("وحدات"));
        Assert.DoesNotContain("إزالة", unitsCard.TextContent);
    }

    [Fact]
    public void ItemEdit_SaveSuccess_SendsUpdateItemCommandWithIds()
    {
        var item = TestData.Item();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemEdit>(
            p => p.Add(c => c.Id, item.Id));

        cut.Find("#item-name").TriggerEvent("oninput",
            new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شامبو جديد" });
        cut.Find(".actions-row button").Click();

        sender.Verify(m => m.Send(It.Is<UpdateItemCommand>(c =>
            c.Id == item.Id
            && c.Name == "شامبو جديد"
            && c.Units.Count > 0
            && c.Barcodes.All(b => b.Id is not null)), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("تم حفظ التعديلات", cut.Markup);
    }
}
```

- [ ] **Step 2: شغّل الاختبارات وتأكد أنها تفشل**

Run: `dotnet test tests/CleverSys.ComponentTests/CleverSys.ComponentTests.csproj --filter FullyQualifiedName~ItemEditTests`
Expected: FAIL — الصنف `ItemEdit` غير موجود.

- [ ] **Step 3: أنشئ `ItemEdit.razor`**

انسخ بنية `ItemNew.razor` (@using، حقن `ISender` و`IBarcodeScannerService`، `@implements IDisposable`، الأقسام، أصناف CSS، `BarcodePrintModal`) مع هذه التعديلات:
- `@page "/items/{Id:guid}"`، `[Parameter] public Guid Id { get; set; }`، عنوان «تعديل الصنف».
- `OnInitializedAsync`: استدعِ `GetLookupsQuery` و`GetItemQuery(Id)` معاً؛ املأ الحقول من `ItemDto`؛ عند فشل أي منهما اعرض `_error = result.Error` ولا تعرض النموذج (`_gateOk`).
- `#item-code` بحقل `readonly`.
- احذف قسم «رصيد افتتاحي» بالكامل؛ أضف حقلَي `type="date"` للتاريخين وcheckbox لـ `IsActive` في قسم البيانات الأساسية.
- قسم الوحدات يعرض الوحدات الموجودة بأسمائها من `UnitOfMeasureId` مع حقول سعر/معامل قابلة للتعديل، وزر «+» لإضافة وحدة جديدة، **بدون زر إزالة**.
- قسم الباركودات يملأ `BarcodeRow.Id` من `ItemBarcodeDto.Id` ويرسله في `BarcodeRequest`.
- `Save()`: لا تحقق من الكود (حقل `readonly`)؛ تحقق من الاسم والسعر والوحدة الأساسية كـ `ItemNew`؛ أرسل `UpdateItemCommand(Id, ...)` بكل الحقول، مع تمرير `IsWeighed`/`WeightCode` من الصنف المحمّل كما هما. عند النجاح اعرض «تم حفظ التعديلات بنجاح» ولا تُفرغ النموذج، وأبقِ زر طباعة الملصق.

- [ ] **Step 4: شغّل الاختبارات وتأكد أنها تنجح**

Run: `dotnet test tests/CleverSys.ComponentTests/CleverSys.ComponentTests.csproj --filter FullyQualifiedName~ItemEditTests`
Expected: PASS (4 اختبارات).

- [ ] **Step 5: Commit**

```bash
git add src/CleverSys.App/Components/Pages/ItemEdit.razor tests/CleverSys.ComponentTests/Pages/ItemEditTests.cs
git commit -m "feat: add item edit page wired to UpdateItemCommand"
```

---

### Task 4: رابط التعديل من قائمة الأصناف

**Files:**
- Modify: `src/CleverSys.App/Components/Pages/Items.razor:102-111`
- Test: `tests/CleverSys.ComponentTests/Pages/ItemsTests.cs`

**Interfaces:**
- Consumes: `ItemListItemDto.Id` (موجود بالفعل).
- Produces: `<a class="icon-btn card-edit" title="تعديل الصنف" href="items/@item.Id">✎</a>` داخل `.card-footer`.

- [ ] **Step 1: اكتب الاختبار الفاشل**

أضف إلى `ItemsTests`:

```csharp
[Fact]
public void Items_EachCardHasEditLinkToItemId()
{
    var item = TestData.ItemListItem(id: Guid.Parse("11111111-1111-1111-1111-111111111111"));
    var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new[] { item }));
    using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

    var edit = cut.Find(".data-card .card-footer a.card-edit");
    Assert.Equal("items/11111111-1111-1111-1111-111111111111", edit.GetAttribute("href"));
    Assert.Equal("تعديل الصنف", edit.GetAttribute("title"));
}
```

- [ ] **Step 2: شغّل الاختبار وتأكد أنه يفشل**

Run: `dotnet test tests/CleverSys.ComponentTests/CleverSys.ComponentTests.csproj --filter FullyQualifiedName~Items_EachCardHasEditLinkToItemId`
Expected: FAIL — لا يوجد عنصر `.card-edit`.

- [ ] **Step 3: أضف الرابط**

داخل `.card-footer` في `Items.razor` وقبل زر الطباعة، أضف `<a class="icon-btn card-edit" title="تعديل الصنف" href="items/@item.Id">✎</a>`. لا تضف `@onclick` (البطاقة نفسها غير قابلة للنقر).

- [ ] **Step 4: شغّل الاختبار وتأكد أنه ينجح**

Run: `dotnet test tests/CleverSys.ComponentTests/CleverSys.ComponentTests.csproj --filter FullyQualifiedName~Items_EachCardHasEditLinkToItemId`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/CleverSys.App/Components/Pages/Items.razor tests/CleverSys.ComponentTests/Pages/ItemsTests.cs
git commit -m "feat: link item cards to the edit screen"
```

---

### Task 5: تحقق شامل

- [ ] **Step 1: بناء الحل**

Run: `dotnet build CleverSys.slnx`
Expected: 0 errors, 0 warnings جديدة.

- [ ] **Step 2: كل اختبارات الوحدة والمكوّنات والهندسة**

Run: `dotnet test tests/CleverSys.Domain.Tests/CleverSys.Domain.Tests.csproj` ثم `dotnet test tests/CleverSys.ComponentTests/CleverSys.ComponentTests.csproj` ثم `dotnet test tests/CleverSys.ArchitectureTests/CleverSys.ArchitectureTests.csproj`
Expected: PASS.

- [ ] **Step 3: اختبارات التكامل**

Run: `dotnet test tests/CleverSys.IntegrationTests/CleverSys.IntegrationTests.csproj`
Expected: PASS.

- [ ] **Step 4: تأكيد أن `ItemNew.razor` لم يُلمس**

Run: `git status --short -- src/CleverSys.App/Components/Pages/ItemNew.razor`
Expected: يبقى كما كان (M) دون تغيير من هذه المهمة.

- [ ] **Step 5: Commit نهائي إن وُجدت فروق توثيقية**

```bash
git add docs/superpowers/specs/2026-11-21-item-edit-screen-design.md docs/superpowers/plans/2026-11-21-item-edit-screen.md
git commit -m "docs: record item edit screen design and plan"
```
