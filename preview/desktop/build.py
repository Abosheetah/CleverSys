"""بيبني صفحات معاينة لشاشات البرنامج بنفس CSS الحقيقي (app.css) عشان تتصوّر وتتراجع
بالعين على مقاس كمبيوتر ومقاس نافذة صغيرة قبل أي تسليم.
الصفحات دي بتعيد نفس تخطيط ونصوص ملفات .razor المقابلة — معاينة تخطيط، مش سكرين شوت من برنامج شغّال."""
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
CSS = (ROOT / "src/CleverSys.App/wwwroot/app.css").read_text(encoding="utf-8")

SHELL = """<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head><meta charset="utf-8" /><title>معاينة — {title}</title><style>{css}</style></head>
<body>
<div class="dash-shell">
  <header class="topbar">
    <div class="topbar-brand"><div class="brand-text">
      <div class="brand-name">كليفرسيس</div><div class="brand-sub">نظام إدارة المحلات التجارية</div>
    </div></div>
    <div class="topbar-search"><span class="topbar-search-icon">⌕</span>
      <input class="topbar-search-input" placeholder="بحث عام…" /></div>
    <div class="topbar-actions"><div class="profile-block">
      <div class="profile-avatar">م</div>
      <div class="profile-collapse"><div class="profile-name">محمد</div><div class="profile-role">مدير</div></div>
    </div></div>
  </header>
  <div class="dash-body">
    <aside class="sidebar-slim"><div class="slim-nav">
      <div class="slim-group-label">الرئيسية</div>
      <a class="slim-item"><span class="slim-label">الرئيسية</span></a>
      <div class="slim-group-label">المبيعات</div>
      <a class="slim-item"><span class="slim-label">نقطة البيع</span></a>
      <a class="slim-item"><span class="slim-label">الفواتير</span></a>
      <div class="slim-group-label">النظام</div>
      <a class="slim-item"><span class="slim-label">الإعدادات</span></a>
    </div></aside>
    <main class="content-wrap">
{page}
    </main>
  </div>
</div>
</body>
</html>
"""

SERVICE_PAGE = """      <div class="content">
        <div class="page-head">
          <div><h1 class="page-title">خدمة الموبايل</h1>
          <p class="page-desc">الخدمة اللي تطبيق كليفر على الموبايل بيتصل بيها: تشغيلها وإيقافها، المنفذ، التشغيل مع ويندوز، والعنوان اللي تكتبه في الموبايل.</p></div>
          <a class="btn btn-outline" href="#">رجوع للإعدادات</a>
        </div>
        {banner}
        <div class="form-row-card">
          <div class="row-head"><div><h2 class="row-title">الحالة</h2><p class="row-desc">{detail}</p></div>
          <span class="{badge}">{status}</span></div>
          {reason}
          <div class="form-actions">
            <button class="btn btn-primary">تشغيل</button>
            <button class="btn btn-outline">إيقاف</button>
            <button class="btn btn-outline">تحديث الحالة</button>
          </div>
        </div>
        <div class="form-row-card">
          <div class="row-head"><div><h2 class="row-title">المنفذ</h2>
          <p class="row-desc">المنفذ اللي الخدمة بتسمع عليه — 5080 افتراضيًا. غيّره لو برنامج تاني واخد المنفذ، وبعد الحفظ حدّث العنوان في تطبيق الموبايل.</p></div></div>
          <div class="form-grid"><label class="field"><span class="field-label">منفذ الخدمة</span>
          <input class="input" type="number" value="5080" /></label></div>
          <div class="form-actions"><button class="btn btn-primary">حفظ المنفذ</button>
          <span class="form-msg">المنفذ المستخدم دلوقتي: 5080</span></div>
        </div>
        <div class="form-row-card">
          <div class="row-head"><div><h2 class="row-title">التشغيل مع ويندوز</h2>
          <p class="row-desc">لو مفعّل، الخدمة بتقوم لوحدها مع دخول ويندوز (مهمة «CleverSys API») وتفضل شغالة بعد ما تقفل البرنامج.</p></div>
          <span class="{autoBadge}">{autoText}</span></div>
          <div class="form-actions"><button class="btn {autoBtn}">{autoAction}</button></div>
        </div>
        <div class="form-row-card">
          <div class="row-head"><div><h2 class="row-title">العنوان اللي الموبايل يدخل بيه</h2>
          <p class="row-desc">اكتب العنوان ده في تطبيق كليفر ← الإعدادات ← السيرفر، وبعدين سجّل دخول.</p></div></div>
          <div class="mobile-server-address"><span class="form-msg">عنوان Tailscale (يوصل من أي مكان)</span>
          <code class="mobile-server-url" dir="ltr">http://100.101.102.103:5080</code>
          <button class="btn btn-outline">نسخ</button></div>
          <div class="mobile-server-address"><span class="form-msg">عنوان الشبكة المحلية (نفس الواي فاي)</span>
          <code class="mobile-server-url" dir="ltr">http://192.168.1.20:5080</code>
          <button class="btn btn-outline">نسخ</button></div>
        </div>
      </div>
"""

SERVICE_STATES = {
    "stopped": dict(banner="", detail="مش شغالة دلوقتي.", badge="badge-danger", status="واقفة",
                    reason='<p class="form-msg text-danger">المنفذ 5080 مشغول ببرنامج تاني — الخدمة مش هتقدر تفتحه. غيّر المنفذ أو اقفل البرنامج اللي واخده.</p>',
                    autoBadge="badge-muted", autoText="مقفول", autoBtn="btn-primary", autoAction="تشغيل مع ويندوز"),
    "running": dict(banner='<div class="badge-success">الخدمة شغالة على المنفذ 5080. جرّب العنوان من الموبايل.</div>',
                    detail="شغالة كخدمة ويندوز — بتفضل شغالة بعد ما تقفل البرنامج.", badge="badge-success",
                    status="شغالة", reason="", autoBadge="badge-success", autoText="مفعّل",
                    autoBtn="btn-outline", autoAction="إلغاء التشغيل مع ويندوز"),
}

SALE_PAGE = """      <div class="content">
        <div class="page-head">
          <div><h1 class="page-title">نقطة البيع</h1>
          <p class="page-desc">اضغط الصنف ثم حدد الكمية — كاش أو آجل أو تقسيط.</p></div>
          <a class="btn btn-outline page-head-link" href="#">الفواتير ←</a>
        </div>
        <div class="pos-shell">
          <section class="pos-products">
            <div class="pos-scan">
              <div class="toolbar-search"><span class="icon-embed">▤</span>
                <input class="pos-scan-input" placeholder="امسح الباركود أو اكتبه ثم Enter…" /></div>
              <button class="btn btn-outline">إضافة</button>
            </div>
            <div class="pos-bar">
              <div class="toolbar-search pos-search-wide"><span class="icon-embed">⌕</span>
                <input class="toolbar-search-input" placeholder="ابحث بالاسم أو الكود أو الباركود…" /></div>
              <span class="badge-info">128 صنف</span>
            </div>
            <div class="pos-grid">
{products}
            </div>
          </section>
          <aside class="pos-ticket">
            <div class="ticket-head">تذكرة الفاتورة</div>
            <div class="ticket-settings">
              <label class="field">المخزن<select class="form-control"><option>المخزن الرئيسي</option></select></label>
              <label class="field">نوع الدفع<select class="form-control"><option>كاش</option></select></label>
              <label class="field">ملاحظات<input class="form-control" placeholder="اختياري" /></label>
            </div>
            <div class="ticket-lines">
{lines}
            </div>
            <div class="ticket-totals">
              <div class="tt-row"><span>الإجمالي</span><span class="num money-total">312.50 ج.م.</span></div>
              <div class="tt-row tt-pay"><span>المدفوع</span><span class="num money-total">312.50 ج.م.</span></div>
            </div>
            <button class="btn btn-sale btn-block">إتمام البيع كاش ✓</button>
          </aside>
        </div>
      </div>
"""

PRODUCTS = [
    ("لبن جهينة كامل الدسم ١ لتر", "SKU-10231", "24.50", "36"),
    ("أرز مصري فاخر ٥ كيلو", "SKU-40012", "185.00", "12"),
    ("زيت عافية ذرة ٢ لتر", "SKU-77120", "142.75", "8"),
    ("سكر ناعم ١ كيلو", "SKU-30055", "38.00", "60"),
    ("شاي العروسة ٢٥٠ جرام", "SKU-90411", "67.00", "21"),
    ("مكرونة إيطالية ٤٠٠ جرام", "SKU-11873", "19.25", "44"),
    ("جبنة رومي كيلو", "SKU-55902", "310.00", "5"),
    ("عصير جوافة ١ لتر — عبوة عائلية كبيرة", "SKU-22319", "31.50", "17"),
]

LINES = [
    ("لبن جهينة كامل الدسم ١ لتر", "24.50", "4", "98.00"),
    ("أرز مصري فاخر ٥ كيلو", "185.00", "1", "185.00"),
    ("سكر ناعم ١ كيلو", "38.00", "1", "29.50"),
]


def _write(name, page, title):
    html = SHELL.replace("{css}", CSS).replace("{page}", page).replace("{title}", title)
    path = pathlib.Path(__file__).resolve().parent / f"{name}.html"
    path.write_text(html, encoding="utf-8")
    print("wrote", path)


def build_service():
    for state, values in SERVICE_STATES.items():
        page = SERVICE_PAGE
        for key, value in values.items():
            page = page.replace("{" + key + "}", value)
        _write(f"mobile-service-{state}", page, "خدمة الموبايل")


def build_sale():
    products = "\n".join(
        f'''              <button class="pos-card">
                <span class="pos-card-name">{n}</span>
                <span class="pos-card-code">{c}</span>
                <span class="product-price">{p} ج.م.</span>
                <span class="pos-card-stock">متاح: {s}</span>
              </button>'''
        for n, c, p, s in PRODUCTS
    )
    lines = "\n".join(
        f'''              <div class="ticket-line">
                <div class="tl-top"><div><span class="tl-name">{n}</span></div><button class="tl-remove">×</button></div>
                <div class="tl-body">
                  <select class="form-control tl-unit"><option>علبة</option></select>
                  <div class="tl-qty"><button class="qty-btn">−</button>
                    <input class="form-control qty-input" value="{q}" /><button class="qty-btn">+</button></div>
                  <input class="form-control tl-price" value="{p}" />
                </div>
                <div class="money-total">{t} ج.م.</div>
              </div>'''
        for n, p, q, t in LINES
    )
    page = SALE_PAGE.replace("{products}", products).replace("{lines}", lines)
    _write("sale", page, "نقطة البيع")


if __name__ == "__main__":
    build_service()
    build_sale()
