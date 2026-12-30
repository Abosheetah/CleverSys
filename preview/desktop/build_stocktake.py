"""معاينة شاشة «تسوية جرد» بنفس CSS البرنامج."""
import build

PAGE = '''      <div class="content">
        <div class="page-head">
          <div><h1 class="page-title">تسوية جرد</h1>
          <p class="page-desc">سجّل الفرق بين الكمية المسجّلة والكمية الفعلية بعد الجرد، وترحيل القيد المحاسبي تلقائيًا.</p></div>
          <a class="btn btn-outline page-head-link" href="#">سجل حركات المخزون ←</a>
        </div>

        <div class="pos-shell">
          <section class="pos-products">
            <div class="pos-bar">
              <div class="toolbar-search pos-search-wide"><span class="icon-embed">⌕</span>
                <input class="toolbar-search-input" placeholder="ابحث بالاسم أو الكود…" /></div>
              <span class="badge-info">64 صنف</span>
            </div>
            <div class="pos-grid">
{products}
            </div>
          </section>

          <aside class="pos-ticket">
            <div class="ticket-head">أصناف التسوية</div>
            <div class="ticket-settings">
              <label class="field">نوع التسوية<select class="form-control"><option>إنقاص (تالف / فاقد)</option></select></label>
              <label class="field">المخزن<select class="form-control"><option>المخزن الرئيسي</option></select></label>
              <label class="field">تاريخ التسوية<input class="form-control" type="date" value="2026-12-30" /></label>
              <label class="field">ملاحظات<input class="form-control" placeholder="اختياري (سبب التسوية…)" value="تالف من النقل" /></label>
            </div>

            <p class="line-hint">لن يُرحَّل إنقاص يتجاوز الكمية المتاحة لأي صنف.</p>

            <div class="ticket-lines">
{lines}
            </div>

            <div class="ticket-totals">
              <div class="tt-row"><span>قيمة التسوية</span><span class="num money-total">186.00 ج.م.</span></div>
            </div>

            <button class="btn btn-sale btn-block">ترحيل التسوية ✓</button>
          </aside>
        </div>
      </div>
'''

PRODUCTS = [
    ("لبن جهينة كامل الدسم ١ لتر", "SKU-10231", "36"),
    ("أرز مصري فاخر ٥ كيلو", "SKU-40012", "12"),
    ("زيت عافية ذرة ٢ لتر", "SKU-77120", "8"),
    ("سكر ناعم ١ كيلو", "SKU-30055", "60"),
    ("شاي العروسة ٢٥٠ جرام", "SKU-90411", "21"),
    ("مكرونة إيطالية ٤٠٠ جرام", "SKU-11873", "44"),
]

LINES = [
    ("زيت عافية ذرة ٢ لتر", "8", "2", "285.50"),
    ("جبنة رومي كيلو", "5", "1", "310.00"),
]


def main():
    products = "\n".join(
        f'''              <button class="pos-card">
                <span class="pos-card-name">{n}</span>
                <span class="pos-card-code">{c}</span>
                <span class="pos-card-meta">متاح {q}</span>
              </button>'''
        for n, c, q in PRODUCTS
    )
    lines = "\n".join(
        f'''              <div class="ticket-line">
                <div class="tl-top"><span class="tl-name">{n}</span><button class="tl-remove">×</button></div>
                <div class="tl-body">
                  <span class="tl-unit tl-available">متاح: {avail}</span>
                  <div class="tl-qty"><button class="qty-btn">−</button>
                    <input class="form-control qty-input" value="{q}" /><button class="qty-btn">+</button></div>
                  <input class="form-control qty-input" value="{cost}" title="تكلفة الوحدة" />
                </div>
                <div class="money-total">{total} ج.م.</div>
              </div>'''
        for n, avail, q, cost in LINES
        for total in [f"{float(q) * float(cost):,.2f}"]
    )
    build._write("stocktake", PAGE.replace("{products}", products).replace("{lines}", lines), "تسوية جرد")


if __name__ == "__main__":
    main()
