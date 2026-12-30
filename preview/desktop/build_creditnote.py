"""معاينة شاشة «إشعار دائن» بنفس CSS البرنامج."""
import build

PAGE = '''      <div class="content">
        <div class="page-head">
          <div><h1 class="page-title">إشعار دائن</h1>
          <p class="page-desc">تخفيض مديونية عميل على فاتورة بيع مرحّلة أو مستقل، مع ترحيل القيد المحاسبي تلقائياً.</p></div>
          <a class="btn btn-outline page-head-link" href="#">عرض فواتير البيع ←</a>
        </div>

        <div class="form-row-card">
          <div class="form-row-head"><span>إصدار إشعار دائن</span><span class="badge-info">24 فاتورة مرحّلة</span></div>

          <div class="form-grid form-grid-4">
            <label class="field">الربط<select class="form-control"><option>فاتورة بيع</option></select></label>
            <label class="field">الفاتورة<select class="form-control"><option>SAL-10231 — مؤسسة النور التجارية</option></select></label>
            <label class="field">التاريخ<input class="form-control" type="date" value="2026-12-30" /></label>
            <label class="field">الفرع<select class="form-control"><option>الفرع الرئيسي</option></select></label>
          </div>

          <div class="entry-summary">
            <div class="entry-summary-row"><span>رقم الفاتورة</span><span class="num">SAL-10231</span></div>
            <div class="entry-summary-row"><span>العميل</span><span>مؤسسة النور التجارية</span></div>
            <div class="entry-summary-row"><span>تاريخ الفاتورة</span><span>2026-12-20</span></div>
            <div class="entry-summary-row"><span>إجمالي الفاتورة</span><span class="num">9,850.00 ج.م</span></div>
            <div class="entry-summary-row"><span>المدفوع</span><span class="num">4,000.00 ج.م</span></div>
            <div class="entry-summary-row"><span>المتبقي للفاتورة</span><span class="num text-ok">5,850.00 ج.م</span></div>
          </div>

          <div class="form-grid form-grid-4 form-gap-top">
            <label class="field field-span-2">سبب الإصدار
              <input class="form-control" placeholder="مثال: خصم تجاري — خصم على مشتريات..." value="خصم تجاري على أصناف تالفة" />
            </label>
            <label class="field">العناصر (قبل الضريبة)<input class="form-control" type="number" value="750.00" /></label>
            <label class="field">الإجمالي مع الضريبة<input class="form-control" readonly value="862.50 ج.م" /></label>
          </div>

          <div class="form-row-inline">
            <label class="checkbox"><input type="checkbox" /> رد نقدي فوري (تحقق من رصيد الخزينة وترحيل قيد تسوية)</label>
          </div>

          <div class="form-actions">
            <button class="btn btn-primary">ترحيل إشعار دائن</button>
            <span class="price-badge">إجمالي الإشعار: 862.50 ج.م</span>
          </div>
        </div>

        <div class="form-row-card">
          <div class="form-row-head"><span>سجل إشعارات الدائن</span><span class="badge-muted">4 إشعار</span></div>
          <div class="table-responsive">
            <table class="table table-hover table-compact">
              <thead><tr><th>الرقم</th><th>التاريخ</th><th>فاتورة</th><th>العميل</th>
                <th class="col-secondary">الضريبة</th><th>الإجمالي</th><th>الحالة</th><th>التسوية</th><th></th></tr></thead>
              <tbody>
{rows}
              </tbody>
            </table>
          </div>
        </div>
      </div>
'''

ROWS = [
    ("CN-2026-0042", "2026-12-30", "SAL-10231", "مؤسسة النور التجارية", "112.50", "862.50", "مرحّل", "مفتوح"),
    ("CN-2026-0041", "2026-12-22", "SAL-10198", "أحمد سعيد محمد", "45.00", "345.00", "مرحّل", "مسوّى"),
    ("CN-2026-0039", "2026-12-11", "SAL-10155", "صيدلية الشفاء", "300.00", "2,300.00", "مسودة", "—"),
    ("CN-2026-0036", "2026-11-28", "—", "سوبر ماركت الأمانة", "60.00", "460.00", "مرحّل", "مسوّى"),
]

ROW = '''                <tr><td>{num}</td><td>{date}</td><td>{inv}</td>
                  <td><span class="cell-name">{cust}</span></td>
                  <td class="col-secondary">{tax}</td><td class="num">{total} ج.م</td>
                  <td>{status}</td><td>{settle}</td>
                  <td><a class="btn btn-outline btn-xs" href="#">تفاصيل</a></td></tr>'''


def main():
    rows = "\n".join(ROW.format(num=n, date=d, inv=i, cust=c, tax=tx, total=tot, status=st, settle=se)
                     for n, d, i, c, tx, tot, st, se in ROWS)
    build._write("creditnote", PAGE.replace("{rows}", rows), "إشعار دائن")


if __name__ == "__main__":
    main()
