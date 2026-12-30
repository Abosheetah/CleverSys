"""معاينة شاشة «تقرير الخزنة» بنفس CSS البرنامج."""
import build

PAGE = '''      <div class="content">
        <div class="page-head">
          <div><h1 class="page-title">تقرير الخزنة</h1>
          <p class="page-desc">عرض حركات النقد على حسابات الخزنة مع الرصيد الافتتاحي والمجاميع والرصيد الجاري - متابعة يومية للخزينة.</p></div>
          <a class="btn btn-outline page-head-link" href="#">التقارير</a>
        </div>

        <div class="app-card card-gap">
          <div class="section-title">التصفية</div>
          <div class="form-row form-row-end">
            <label class="field">من تاريخ<input class="form-control" type="date" value="2026-12-01" /></label>
            <label class="field">إلى تاريخ<input class="form-control" type="date" value="2026-12-31" /></label>
            <label class="field">حساب الخزنة<select class="form-control"><option>كل حسابات النقد (الافتراضي)</option></select></label>
            <button class="btn btn-primary">عرض</button>
          </div>
        </div>

        <div class="app-card">
          <div class="section-title">حركات الخزنة - {count}</div>
          <div class="table-scroll">
            <table class="table table-hover">
              <thead><tr><th>التاريخ</th><th>المرجع</th><th>البيان</th>
                <th class="num">وارد</th><th class="num">صادر</th><th class="num">الرصيد الجاري</th></tr></thead>
              <tbody>
{rows}
              </tbody>
              <tfoot><tr>
                <td colspan="3"><strong>المجموع (الرصيد الافتتاحي: 12,450.00)</strong></td>
                <td class="num fw-700 num-in">18,320.50</td>
                <td class="num fw-700 num-out">9,780.25</td>
                <td class="num fw-700">20,990.25</td>
              </tr></tfoot>
            </table>
          </div>
        </div>
      </div>
'''

ROWS = [
    ("01/12/2026", "SAL-10231", "فاتورة بيع كاش — عميل نقدي", "1,240.00", "-", "13,690.00"),
    ("01/12/2026", "PUR-4410", "شراء أصناف من مورد — دفعة كاش", "-", "3,150.00", "10,540.00"),
    ("02/12/2026", "SAL-10232", "فاتورة بيع كاش — عميل نقدي", "860.50", "-", "11,400.50"),
    ("02/12/2026", "EXP-118", "مصروف نقل بضاعة", "-", "220.00", "11,180.50"),
    ("03/12/2026", "SAL-10233", "فاتورة بيع كاش — عميل نقدي", "2,410.00", "-", "13,590.50"),
    ("03/12/2026", "SAL-10234", "تحصيل آجل — مؤسسة النور", "1,900.00", "-", "15,490.50"),
    ("04/12/2026", "EXP-119", "مصروف كهرباء المحل", "-", "640.25", "14,850.25"),
]

ROW_TEMPLATE = '''                <tr><td>{d}</td><td>{ref}</td><td>{desc}</td>
                  <td class="num num-in">{inc}</td><td class="num num-out">{out}</td>
                  <td class="num fw-700">{bal}</td></tr>'''


def main():
    rows = "\n".join(
        ROW_TEMPLATE.format(d=d, ref=ref, desc=desc, inc=inc, out=out, bal=bal)
        for d, ref, desc, inc, out, bal in ROWS
    )
    page = PAGE.replace("{count}", str(len(ROWS))).replace("{rows}", rows)
    build._write("treasury", page, "تقرير الخزنة")


if __name__ == "__main__":
    main()
