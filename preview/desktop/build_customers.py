"""معاينة شاشة «العملاء» بنفس CSS البرنامج."""
import build

PAGE = '''      <div class="content">
        <div class="page-head">
          <h1 class="page-title">العملاء</h1>
          <p class="page-desc">كل عملاء المحل — أرصدتهم وحدود الائتمان وحالتهم.</p>
        </div>
        <div class="actions-row"><a class="btn btn-primary page-head-link" href="#">+ عميل جديد</a></div>

        <div class="toolbar">
          <div class="toolbar-search toolbar-search-narrow"><span class="icon-embed">⌕</span>
            <input class="toolbar-search-input" placeholder="ابحث بالاسم أو الكود أو الهاتف…" /></div>
          <span class="badge-info">182 عميل</span>
        </div>

        <div class="app-card">
          <div class="table-scroll">
          <table class="table table-hover table-compact">
            <thead><tr><th>العميل</th><th>النوع</th><th class="col-secondary">رقم الهاتف</th>
              <th class="col-secondary">حد الائتمان</th><th>المديونية</th><th>الحالة</th><th></th></tr></thead>
            <tbody>
{rows}
            </tbody>
          </table>
          </div>
        </div>
      </div>
'''

ROWS = [
    ("مؤسسة النور التجارية", "شركة النور · C-1023", "شركة", "0100 123 4567", "20,000.00", ("due", "عليه 17,000.00 ج.م."), "نشط"),
    ("أحمد سعيد محمد", "— · C-1044", "فرد", "0111 987 6543", "5,000.00", ("due", "عليه 2,150.00 ج.م."), "نشط"),
    ("صيدلية الشفاء", "الشفاء · C-1011", "شركة", "0122 555 0011", "10,000.00", ("ok", "مسدد 850.00"), "نشط"),
    ("سوبر ماركت الأمانة", "الأمانة · C-1002", "شركة", "0100 777 8899", "50,000.00", ("none", "0.00 ج.م."), "غير نشط"),
]

ROW = '''              <tr>
                <td><span class="cell-name">{name}</span> <span class="muted-block">{company}</span></td>
                <td>{type}</td><td class="col-secondary">{phone}</td><td class="col-secondary">{limit}</td>
                <td>{balance}</td><td>{status}</td>
                <td><a class="btn btn-link btn-link-sm" href="#">كشف حساب</a>
                    <a class="btn btn-link btn-link-sm" href="#">تعديل</a></td>
              </tr>'''


def main():
    rows = []
    for name, company, ctype, phone, limit, (bkind, btext), status in ROWS:
        if bkind == "due":
            bal = f'<span class="badge-due">{btext}</span>'
        elif bkind == "ok":
            bal = f'<span class="badge-ok">{btext}</span>'
        else:
            bal = f'<span class="muted-block">{btext}</span>'
        st = '<span class="badge-ok">نشط</span>' if status == "نشط" else '<span class="badge-muted">غير نشط</span>'
        rows.append(ROW.format(name=name, company=company, type=ctype, phone=phone, limit=limit, balance=bal, status=st))
    build._write("customers", PAGE.replace("{rows}", "\n".join(rows)), "العملاء")


if __name__ == "__main__":
    main()
