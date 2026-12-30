"""معاينة شاشة «سجل حركات المخزون» بنفس CSS البرنامج."""
import build

PAGE = '''      <div class="content">
        <div class="page-head">
          <div><h1 class="page-title">سجل حركات المخزون</h1>
          <p class="page-desc">كل حركة داخلة أو خارجة على المخزون: بيع، شراء، تسوية، تحويل — مع المستند اللي سببها.</p></div>
          <div class="form-actions">
            <a class="btn btn-outline page-head-link" href="#">تسوية الجرد ←</a>
            <a class="btn btn-outline page-head-link" href="#">التقارير ←</a>
          </div>
        </div>

        <div class="app-card card-gap">
          <div class="section-title">التصفية</div>
          <div class="form-row form-row-end">
            <label class="field">من تاريخ<input class="form-control" type="date" value="2026-12-01" /></label>
            <label class="field">إلى تاريخ<input class="form-control" type="date" value="2026-12-31" /></label>
            <label class="field">المخزن<select class="form-control"><option>كل المخازن</option></select></label>
            <label class="field">الصنف<select class="form-control"><option>كل الأصناف</option></select></label>
            <button class="btn btn-primary">عرض</button>
          </div>
        </div>

        <div class="app-card card-gap-sm">
          <div class="section-title">الحركات</div>
          <div class="table-scroll">
            <table class="table table-hover table-compact">
              <thead><tr><th>التاريخ</th><th>الصنف</th><th class="col-secondary">المخزن</th><th>النوع</th>
                <th>دخول</th><th>خروج</th><th class="col-secondary">رقم المستند</th>
                <th class="col-secondary">ملاحظات</th></tr></thead>
              <tbody>
{rows}
              </tbody>
              <tfoot><tr>
                <td colspan="4"><strong>الإجمالي (لكل النتائج، آخر 500)</strong></td>
                <td class="num fw-700 num-in">1,240</td>
                <td class="num fw-700 text-danger">986</td>
                <td class="num fw-700 col-secondary">الصافي 254</td><td class="col-secondary"></td>
              </tr></tfoot>
            </table>
          </div>
        </div>
      </div>
'''

ROWS = [
    ("30/12/2026 18:42", "لبن جهينة كامل الدسم ١ لتر", "SKU-10231", "المخزن الرئيسي", "بيع", "4", "—", "SAL-10231", "—"),
    ("30/12/2026 17:10", "أرز مصري فاخر ٥ كيلو", "SKU-40012", "المخزن الرئيسي", "شراء", "—", "24", "PUR-4410", "توريد المورد"),
    ("30/12/2026 12:05", "زيت عافية ذرة ٢ لتر", "SKU-77120", "المخزن الرئيسي", "تسوية جرد", "—", "2", "ADJ-118", "تالف"),
    ("29/12/2026 20:31", "سكر ناعم ١ كيلو", "SKU-30055", "فرع المعادي", "تحويل", "12", "—", "TRF-77", "تحويل لفرع المعادي"),
]

ROW = '''                <tr><td>{date}</td>
                  <td><span class="cell-name fw-700">{name}</span> <span class="badge-muted">{code}</span></td>
                  <td class="col-secondary">{wh}</td><td><span class="badge">{type}</span></td>
                  <td class="num num-in">{inc}</td><td class="num text-danger">{out}</td>
                  <td class="col-secondary">{doc}</td><td class="col-secondary">{note}</td></tr>'''


def main():
    rows = "\n".join(ROW.format(date=d, name=n, code=c, wh=w, type=t, inc=i, out=o, doc=doc, note=note)
                     for d, n, c, w, t, i, o, doc, note in ROWS)
    build._write("stockmovements", PAGE.replace("{rows}", rows), "سجل حركات المخزون")


if __name__ == "__main__":
    main()
