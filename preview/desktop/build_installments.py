"""معاينة شاشة «التقسيط» بنفس CSS البرنامج."""
import build

PAGE = '''      <div class="content">
        <div class="page-head">
          <div><h1 class="page-title">خطط التقسيط</h1>
          <p class="page-desc">كل خطط التقسيط اللي اتعملت من نقطة البيع، والأقساط المتبقية والمتأخرة.</p></div>
        </div>
        <div class="app-card">
          <div class="pos-bar">
            <div class="toolbar-search toolbar-search-flex"><span class="icon-embed">⌕</span>
              <input class="toolbar-search-input" placeholder="ابحث برقم الفاتورة أو اسم العميل…" /></div>
            <label class="check-inline"><input type="checkbox" /> إظهار المكتملة</label>
          </div>
          <div class="table-scroll">
          <table class="table table-hover table-compact">
            <thead><tr>
              <th>الفاتورة</th><th>العميل</th><th>البداية</th><th>الأقساط</th><th class="col-secondary">المقدَّم</th>
              <th class="col-secondary">المموَّل</th><th>المدفوع</th><th>المتبقي</th><th>مسدّد/متأخر</th><th></th>
            </tr></thead>
            <tbody>
{rows}
            </tbody>
          </table>
          </div>
        </div>
      </div>
'''

ROWS = [
    ("SAL-10230", "مؤسسة النور التجارية", "2026-09-01", "6", "1,500.00", "8,500.00", "5,666.68", "2,833.32", ("badge-muted badge-overdue", "1 متأخر")),
    ("SAL-10218", "أحمد سعيد محمد", "2026-10-15", "4", "500.00", "3,500.00", "2,625.00", "875.00", ("badge-muted", "3/4 مسدّد")),
    ("SAL-10199", "صيدلية الشفاء", "2026-06-10", "12", "2,000.00", "14,000.00", "14,000.00", "0.00", ("badge-ok", "مكتملة")),
    ("SAL-10241", "محمد عبد الرحمن", "2026-11-20", "3", "700.00", "2,300.00", "766.66", "1,533.34", ("badge-muted", "1/3 مسدّد")),
    ("SAL-10244", "سوبر ماركت الأمانة", "2026-12-02", "6", "3,000.00", "17,000.00", "0.00", "17,000.00", ("badge-muted", "0/6 مسدّد")),
]

ROW = '''              <tr>
                <td><strong>{inv}</strong></td><td><span class="cell-name">{cust}</span></td><td>{start}</td><td>{count}</td>
                <td class="col-secondary">{down}</td><td class="col-secondary">{fin}</td><td>{paid}</td>
                <td><span class="{cls} fw-700">{rem}</span></td>
                <td><span class="{bcls}">{btext}</span></td>
                <td><a class="btn btn-outline btn-xs" href="#">فتح</a></td>
              </tr>'''


def main():
    rows = []
    for inv, cust, start, count, down, fin, paid, rem, (bcls, btext) in ROWS:
        cls = "text-ok" if rem == "0.00" else "text-danger"
        rows.append(ROW.format(inv=inv, cust=cust, start=start, count=count, down=down,
                               fin=fin, paid=paid, rem=rem, cls=cls, bcls=bcls, btext=btext))
    build._write("installments", PAGE.replace("{rows}", "\n".join(rows)), "خطط التقسيط")


if __name__ == "__main__":
    main()
