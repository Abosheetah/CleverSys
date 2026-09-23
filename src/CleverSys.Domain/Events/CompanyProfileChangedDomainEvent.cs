using CleverSys.Domain.Common;

namespace CleverSys.Domain.Events;

/// <summary>
/// يُثار عند أي تغيير في بيانات ملف الشركة أو تخطيط الترويسة/التذييل —
/// يُستخدم لإعادة توليد المطبوعات المستقبلية وتحديد نسخة اللوحات للمستندات الجديدة.
/// </summary>
public sealed record CompanyProfileChangedDomainEvent(Guid ProfileId, int LayoutVersion) : IDomainEvent;