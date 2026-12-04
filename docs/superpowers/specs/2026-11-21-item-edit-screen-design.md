# تصميم: شاشة تعديل الصنف (Item Edit Screen)

التاريخ: 2026-11-21

## الهدف ولماذا
المستخدم يحتاج تعديل بيانات صنف موجود من الواجهة. حالياً `/items` تعرض الأصناف لكن البطاقة غير قابلة للنقر، ولا يوجد مسار تعديل — هذا موثّق كخلل في `docs/qa/ux-ui-audit-2026-09.md` (السطر 47 والسطر 267). `UpdateItemCommand` موجود في Application لكن لا يستدعيه أي Razor Page، وفيه عيبان يمنعان وصله كما هو.

## الأهداف
- شاشة `/items/{Id:guid}` لعرض وتعديل صنف موجود.
- رابط تعديل من بطاقة الصنف في `Items.razor`.
- إصلاح `UpdateItemCommand` ليكون آمناً للاستخدام مع بيانات حقيقية.
- اختبارات تغطي المسار الجديد.

## غير أهداف (Non-goals)
- لا تغيير في `Code` (كود الصنف ثابت في النطاق ولا توجد دالة لتعديله).
- لا تعديل على الرصيد الافتتاحي أو كميات المخزون — هذا شأن حركات المخزون لا شاشة الصنف.
- لا واجهة للبيع بالوزن (`IsWeighed` / `WeightCode`) في هذه الشاشة؛ تُقرأ من الصنف وتُعاد كما هي حتى لا تضيع.
- لا حذف للصنف (لا `DeleteItemCommand` حالياً).
- لا migration قاعدة بيانات — لا حقول جديدة.
- لا لمس لملف `ItemNew.razor` (فيه تعديلات غير محفوظة للمستخدم).

## مضاد الأهداف (Anti-goals)
- أي حل يحذف صفوف `ItemUnits` ثم يعيد إنشائها: سيفشل بسبب FK من 6 جداول فواتير، أو سيفصل الفواتير القديمة عن وحداتها التاريخية.

## القيود المكتشفة
- `SalesInvoiceItem`, `SalesReturnItem`, `SalesCreditNoteItem`, `SalesDebitNoteItem`, `PurchaseInvoiceItem`, `PurchaseReturnItem` كلها تشير إلى `ItemUnitId` مع `OnDelete(DeleteBehavior.Restrict)`.
- `UpdateItemCommandHandler` الحالي ينفّذ `item.Units.Clear()` ثم `AddUnit` لكل عنصر — غير آمن.
- نفس المعالج يمرّر `BarcodeRequest.ItemUnitId` مباشرة كمعرّف سجل `ItemUnit`، بينما شاشة الإنشاء ترسل `UnitOfMeasureId` وتحوّله في `CreateItemCommandHandler` (السطور 147-166). هذا تناقض يسبب FK خاطئاً.
- مدقق التعديل يفتقد شرط `ExpiryDate >= ProductionDate` الموجود في مدقق الإنشاء، وشرط عدم فراغ الباركود، ومعالجة `DbUpdateException` العربية (`TranslateSaveError` موجود في `CreateItemCommandHandler` ويمكن إعادة استخدامه).
- المشروع MAUI Blazor Hybrid بلا REST API؛ كل شيء يمر عبر MediatR.

## المقاربة المختارة (Approaches)
1. **المطابقة في المكان — المختارة.** نُبقي `Units` في `UpdateItemCommand`، لكن المعالج:
   - يبني خريطة `UnitOfMeasureId → ItemUnit` موجود.
   - لكل وحدة في الطلب: إن وُجدت تُحدَّث في المكان عبر دالة `ItemUnit.Update(...)` جديدة (سعر الشراء/البيع/النهائي ومعامل التحويل)، وإلا تُضاف بـ `AddUnit`.
   - **لا تُحذف أي وحدة موجودة**، حتى لو غابت عن الطلب (حماية للفواتير). لذلك لا زر حذف للوحدات في الشاشة.
   - تُحلّ `BarcodeRequest.ItemUnitId` (الذي يعني `UnitOfMeasureId` قادماً من الشاشة) إلى معرّف `ItemUnit` الفعلي — بنفس منطق الإنشاء.
   - الباركودات تُطابق في المكان أيضاً (حسب `Id` المُرسل من الشاشة، ثم حسب قيمة الباركود)، ولا تُمسح إلا الصفوف المحذوفة فعلاً. سبب التنقيح أثناء التخطيط: المسح ثم إعادة الإدراج في نفس `SaveChanges` قد يتعارض مع الفهرس الفريد `IX_ItemBarcodes_Barcode` حسب ترتيب أوامر EF Core. (تنقيح أثناء التخطيط)
2. **إزالة `Units` من أمر التعديل.** أصغر لكن يترك أسعار الوحدات غير قابلة للإصلاح — مرفوض لأنه لا يلبي "تعديل بيانات الصنف".
3. **الإبقاء على المسح وإعادة الإنشاء.** مرفوض للسبب المذكور في مضاد الأهداف.

## التفاصيل المتفق عليها (How)
- **المسار:** `@page "/items/{Id:guid}"` في ملف جديد `src/CleverSys.App/Components/Pages/ItemEdit.razor`.
- **التحميل:** `GetLookupsQuery` + `GetItemQuery(Id)` معاً في `OnInitializedAsync`؛ عند الفشل تظهر رسالة عربية والصفحة لا تُعرض.
- **الحقول القابلة للتعديل:** الاسم، التصنيف الرئيسي/الفرعي، العلامة، المورد الافتراضي، تكلفة الشراء، سعر البيع، السعر النهائي، الملاحظات، تاريخا الإنتاج/الانتهاء، `IsActive`، الوحدات (تحديث/إضافة فقط)، الباركودات (مسح وإعادة إنشاء).
- **حقول للقراءة فقط:** الكود، الرصيد/المخزون (إن عُرض)، البيع بالوزن.
- **الحفظ:** `UpdateItemCommand` عبر `ISender`، ثم رسالة نجاح + زر طباعة ملصق (كما في `ItemNew`) دون تفريغ النموذج.
- **الرابط في القائمة:** زر ✎ بعنوان «تعديل الصنف» داخل `.card-footer` في `Items.razor` بجانب زر الطباعة، يوجه إلى `items/@item.Id`.
- **تحقق مضاف في `UpdateItemCommandValidator`:** `ExpiryDate >= ProductionDate`، وعدم فراغ قيمة الباركود، مع إبقاء تحقق معامل الوحدة الأساسية.
- **معالجة أخطاء الحفظ:** تغليف `SaveChangesAsync` في `UpdateItemCommandHandler` بـ try/catch يستخدم `CreateItemCommandHandler.TranslateSaveError`.
- **لا تغيير في `CreateItemCommand` أو `ItemNew.razor`.**

## متروك للمنفّذ
- نسخ بنية `ItemNew.razor` (الأقسام، الأصناف CSS، مسح الباركود المتواصل، نافذة الطباعة) مع حذف قسم الرصيد الافتتاحي وإضافة قسم التواريخ و`IsActive`.
- إضافة `ItemUnit.Update(...)` في `src/CleverSys.Domain/Entities/ItemUnit.cs` مع `Touch()` (الموروث من `AuditableEntity`).
- اختبارات: `UpdateItemCommand` (يحدّث وحدة موجودة ولا يحذفها، ويحلّ باركود إلى ItemUnit الصحيح)، و bUnit لصفحة `ItemEdit` ولرابط التعديل في `Items`.
- تشغيل_build والاختبارات قبل إعلان الانتهاء.
