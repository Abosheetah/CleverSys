"""معاينة شاشة «فواتير البيع» بنفس CSS البرنامج."""
import build

PAGE = '''      <div class="content">
        <div class="page-head">
          <h1 class="page-title">فواتير البيع</h1>
          <p class="page-desc">كل فواتير البيع الكاش والآجل — مع حالة الدفع.</p>
        </div>
        <div class="actions-row"><a class="btn btn-primary" href="#">+ فاتورة بيع جديدة</a></div>

        <div class="app-card">
          <div class="table-scroll">
          <table class="table table-hover table-compact">
            <thead><tr><th>الرقم</th><th>التاريخ</th><th>العميل</th><th class="col-secondary">المخزن</th>
              <th>الدفع</th><th>الإجمالي</th><th class="col-secondary">المردودات</th><th>المدفوع</th>
              <th>المتبقي</th><th>الحالة</th><th></th></tr></thead>
            <tbody>
{rows}
            </tbody>
          </table>
          </div>
        </div>
      </div>
'''

ROWS = [
    ("SAL-10244", "3 صنف", "2026-12-30", "سوبر ماركت الأمانة", "المخزن الرئيسي", "آجل", "17,000.00", "—", "0.00", "17,000.00", "مسجلة"),
    ("SAL-10243", "7 صنف", "2026-12-30", "كاش", "المخزن الرئيسي", "كاش", "1,240.50", "—", "1,240.50", "0", "مسجلة"),
    ("SAL-10242", "2 صنف", "2026-12-30", "أحمد سعيد محمد", "فرع المعادي", "تقسيط", "3,000.00", "150.00", "700.00", "2,150.00", "مسجلة"),
    ("SAL-10241", "12 صنف", "2026-12-29", "صيدلية الشفاء", "المخزن الرئيسي", "كاش", "5,860.00", "—", "5,860.00", "0", "مسجلة"),
    ("SAL-10240", "1 صنف", "2026-12-29", "كاش", "المخزن الرئيسي", "كاش", "185.00", "185.00", "0.00", "0", "ملغية"),
]

ROW = '''              <tr>
                <td><strong>{num}</strong> <span class="muted-block">{count}</span></td>
                <td>{date}</td><td><span class="cell-name">{cust}</span></td>
                <td class="col-secondary">{wh}</td><td>{pay}</td><td>{total}</td>
                <td class="col-secondary">{ret}</td><td>{paid}</td>
                <td>{rem}</td><td>{status}</td>
                <td><a class="btn btn-outline btn-xs" href="#">فتح</a></td>
              </tr>'''


def main():
    rows = []
    for num, count, date, cust, wh, pay, total, ret, paid, rem, status in ROWS:
        rem_cell = ('<span class="text-ok fw-700">0</span>' if rem == "0"
                    else f'<span class="text-danger fw-700">{rem}</span>')
        status_cell = ('<span class="badge-muted">ملغية</span>' if status == "ملغية"
                       else '<span class="badge-ok">مسجلة</span>')
        rows.append(ROW.format(num=num, count=count, date=date, cust=cust, wh=wh, pay=pay,
                               total=total, ret=ret, paid=paid, rem=rem_cell, status=status_cell))
    build._write("sales", PAGE.replace("{rows}", "\n".join(rows)), "فواتير البيع")


if __name__ == "__main__":
    main()
