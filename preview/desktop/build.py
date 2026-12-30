"""بيبني صفحات معاينة لشاشة «خدمة الموبايل» بنفس CSS البرنامج (app.css) عشان تتصوّر
وتتراجع بالعين على مقاس موبايل صغير ومقاس كمبيوتر قبل أي تسليم.
الشاشة الحقيقية هي MobileServiceSettings.razor — الصفحة دي بتعيد نفس التخطيط ونفس النصوص
عشان الصورة تبقى ممثلة للشاشة، مش بديل عنها."""
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
CSS = (ROOT / "src/CleverSys.App/wwwroot/app.css").read_text(encoding="utf-8")

SHELL = """<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
<meta charset="utf-8" />
<title>معاينة — خدمة الموبايل</title>
<style>
{css}
</style>
</head>
<body>
<div class="dash-shell">
  <header class="topbar">
    <div class="topbar-brand">
      <div class="brand-text">
        <div class="brand-name">كليفرسيس</div>
        <div class="brand-sub">نظام إدارة المحلات التجارية</div>
      </div>
    </div>
    <div class="topbar-search">
      <span class="topbar-search-icon">⌕</span>
      <input class="topbar-search-input" placeholder="بحث عام…" />
    </div>
    <div class="topbar-actions">
      <div class="profile-block">
        <div class="profile-avatar">م</div>
        <div class="profile-collapse">
          <div class="profile-name">محمد</div>
          <div class="profile-role">مدير</div>
        </div>
      </div>
    </div>
  </header>
  <div class="dash-body">
    <aside class="sidebar-slim">
      <div class="slim-nav">
        <div class="slim-group-label">الرئيسية</div>
        <a class="slim-item"><span class="slim-label">الرئيسية</span></a>
        <div class="slim-group-label">المبيعات</div>
        <a class="slim-item"><span class="slim-label">نقطة البيع</span></a>
        <a class="slim-item"><span class="slim-label">الفواتير</span></a>
        <div class="slim-group-label">النظام</div>
        <a class="slim-item"><span class="slim-label">الإعدادات</span></a>
        <a class="slim-item slim-item-active"><span class="slim-label">خدمة الموبايل</span></a>
      </div>
    </aside>
    <main class="content-wrap">
{page}
    </main>
  </div>
</div>
</body>
</html>
"""

PAGE = """      <div class="content">
        <div class="page-head">
          <div>
            <h1 class="page-title">خدمة الموبايل</h1>
            <p class="page-desc">الخدمة اللي تطبيق كليفر على الموبايل بيتصل بيها: تشغيلها وإيقافها، المنفذ، التشغيل مع ويندوز، والعنوان اللي تكتبه في الموبايل.</p>
          </div>
          <a class="btn btn-outline" href="#">رجوع للإعدادات</a>
        </div>

        {banner}

        <div class="form-row-card">
          <div class="row-head">
            <div>
              <h2 class="row-title">الحالة</h2>
              <p class="row-desc">{detail}</p>
            </div>
            <span class="{badge}">{status}</span>
          </div>

          {reason}

          <div class="form-actions">
            <button type="button" class="btn btn-primary">تشغيل</button>
            <button type="button" class="btn btn-outline">إيقاف</button>
            <button type="button" class="btn btn-outline">تحديث الحالة</button>
          </div>
        </div>

        <div class="form-row-card">
          <div class="row-head">
            <div>
              <h2 class="row-title">المنفذ</h2>
              <p class="row-desc">المنفذ اللي الخدمة بتسمع عليه — 5080 افتراضيًا. غيّره لو برنامج تاني واخد المنفذ، وبعد الحفظ حدّث العنوان في تطبيق الموبايل.</p>
            </div>
          </div>
          <div class="form-grid">
            <label class="field">
              <span class="field-label">منفذ الخدمة</span>
              <input class="input" type="number" value="{port}" />
            </label>
          </div>
          <div class="form-actions">
            <button type="button" class="btn btn-primary">حفظ المنفذ</button>
            <span class="form-msg">المنفذ المستخدم دلوقتي: {port}</span>
          </div>
        </div>

        <div class="form-row-card">
          <div class="row-head">
            <div>
              <h2 class="row-title">التشغيل مع ويندوز</h2>
              <p class="row-desc">لو مفعّل، الخدمة بتقوم لوحدها مع دخول ويندوز (مهمة «CleverSys API») وتفضل شغالة بعد ما تقفل البرنامج.</p>
            </div>
            <span class="{autoBadge}">{autoText}</span>
          </div>
          <div class="form-actions">
            <button type="button" class="btn {autoBtn}">{autoAction}</button>
          </div>
        </div>

        <div class="form-row-card">
          <div class="row-head">
            <div>
              <h2 class="row-title">العنوان اللي الموبايل يدخل بيه</h2>
              <p class="row-desc">اكتب العنوان ده في تطبيق كليفر ← الإعدادات ← السيرفر، وبعدين سجّل دخول.</p>
            </div>
          </div>
          <div class="mobile-server-address">
            <span class="form-msg">عنوان Tailscale (يوصل من أي مكان)</span>
            <code class="mobile-server-url" dir="ltr">http://100.101.102.103:{port}</code>
            <button type="button" class="btn btn-outline">نسخ</button>
          </div>
          <div class="mobile-server-address">
            <span class="form-msg">عنوان الشبكة المحلية (نفس الواي فاي)</span>
            <code class="mobile-server-url" dir="ltr">http://192.168.1.20:{port}</code>
            <button type="button" class="btn btn-outline">نسخ</button>
          </div>
        </div>
      </div>
"""

STATES = {
    "stopped": dict(
        banner='<div class="alert-error">المنفذ 5080 مشغول ببرنامج تاني. غيّر المنفذ من الكارت اللي تحت، أو اقفل البرنامج اللي واخده، وجرّب تاني.</div>',
        detail="مش شغالة دلوقتي.",
        badge="badge-danger",
        status="واقفة",
        reason='<p class="form-msg text-danger">المنفذ 5080 مشغول ببرنامج تاني — الخدمة مش هتقدر تفتحه. غيّر المنفذ أو اقفل البرنامج اللي واخده.</p>',
        port="5080",
        autoBadge="badge-muted",
        autoText="مقفول",
        autoBtn="btn-primary",
        autoAction="تشغيل مع ويندوز",
    ),
    "running": dict(
        banner='<div class="badge-success">الخدمة شغالة على المنفذ 5080. جرّب العنوان من الموبايل.</div>',
        detail="شغالة كخدمة ويندوز — بتفضل شغالة بعد ما تقفل البرنامج.",
        badge="badge-success",
        status="شغالة",
        reason="",
        port="5080",
        autoBadge="badge-success",
        autoText="مفعّل",
        autoBtn="btn-outline",
        autoAction="إلغاء التشغيل مع ويندوز",
    ),
}

out = pathlib.Path(__file__).resolve().parent
for name, values in STATES.items():
    page = PAGE
    for key, value in values.items():
        page = page.replace("{" + key + "}", value)
    html = SHELL.replace("{css}", CSS).replace("{page}", page)
    (out / f"mobile-service-{name}.html").write_text(html, encoding="utf-8")
    print("wrote", out / f"mobile-service-{name}.html")
