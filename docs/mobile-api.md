# CleverSys API — خدمة الموبايل على جهاز المحل

خدمة صغيرة (ASP.NET Core) بتشتغل على جهاز المحل جانب برنامج كليفر، وبتقرأ من **نفس قاعدة البيانات**.
مفيش كلاود ومفيش نسخة تانية من البيانات: الموبايل بيكلم الخدمة دي على شبكة Tailscale بس.

- قراءة فقط في النسخة الأولى (مفيش أي نقطة بتكتب في القاعدة).
- الدخول بنفس مستخدمي البرنامج (admin / manager)، وبنفس كلمات المرور المخزّنة.
- التوكن صالح 12 ساعة (قابل للتغيير).

## ١. التشغيل

من جذر الريبو:

```bat
dotnet build src\CleverSys.Api\CleverSys.Api.csproj -c Release
dotnet run --project src\CleverSys.Api\CleverSys.Api.csproj -c Release
```

أو دوس على `run-api.bat`.

للإنتاج على جهاز العميل (نسخة مستقلة):

```bat
dotnet publish src\CleverSys.Api\CleverSys.Api.csproj -c Release -o C:\CleverSysApi
C:\CleverSysApi\CleverSys.Api.exe
```

> الخدمة بتقرأ نفس متغير البيئة `CleverSys_Conn` بتاع برنامج سطح المكتب.
> لو مش متظبط، بتستخدم `Server=localhost\SQLEXPRESS;Database=CleverSys;Trusted_Connection=True;TrustServerCertificate=True`.

الخدمة **مش** بتعمل هجرات ولا بتزرع بيانات — البرنامج هو اللي بيملك الشكل ده.

## ٢. الشبكة: Tailscale بس

1. نزّل Tailscale على جهاز المحل وعلى الموبايل، وسجّل الاتنين على نفس الحساب.
2. الخدمة بتسمع على `http://0.0.0.0:5080` (من `appsettings.json` → `CleverSysApi:Urls`).
   لو عايز تقفلها على شبكة المحل، حط IP التيلسكيل بس: `http://100.x.y.z:5080`.
3. في جدار الحماية (Windows Firewall) اسمح للمنفذ 5080 على واجهة Tailscale بس.
4. **متبوّبش المنفذ على الراوتر.** مفيش بورت مفتوح على الإنترنت، ومفيش كلاود.
5. المرور جوه Tailscale مشفّر (WireGuard)، فـ HTTP على التيلسكيل مقبول ومش محتاج شهادة SSL.

## ٣. النقاط

| # | النقطة | الوصف |
|---|--------|-------|
| 1 | `POST /api/auth/login` | `{ "username": "admin", "password": "..." }` → `{ token, expiresAtUtc, user }` |
| 2 | `GET /api/health` | فحص الاتصال وقاعدة البيانات (بدون توكن) |
| 3 | `GET /api/dashboard` | أرقام النهاردة + الشهر + المديونيات + عدد الأصناف الناقصة + الأكثر رواجًا |
| 4 | `GET /api/items/low-stock?limit=50` | الأصناف اللي خلصت أو تحت حد الخطر |
| 5 | `GET /api/items/top-selling?days=30&limit=10` | الأكثر رواجًا في فترة |
| 6 | `GET /api/customers/debts?limit=100` | مديونيات العملاء من دفتر الحسابات |
| 7 | `GET /api/customers/{id}` | تفاصيل عميل + آخر 20 فاتورة + آخر 10 سندات قبض |
| 8 | `GET /api/items/{id}` | تفاصيل صنف + رصيده في كل مخزن |
| 9 | `GET /api/sync/pull?since=ISO8601&limit=300` | الأصناف والعملاء اللي اتغيروا بعد وقت معين (للمزامنة) |

كل النقاط من 3 لـ 9 محتاجة هيدر `Authorization: Bearer <token>`.

### أمثلة

```bash
# دخول
curl -s http://100.x.y.z:5080/api/auth/login -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"YOUR_PASSWORD"}'

# لوحة التحكم
curl -s http://100.x.y.z:5080/api/dashboard -H "Authorization: Bearer $TOKEN"

# المديونيات
curl -s "http://100.x.y.z:5080/api/customers/debts?limit=50" -H "Authorization: Bearer $TOKEN"

# مزامنة من آخر وقت
curl -s "http://100.x.y.z:5080/api/sync/pull?since=2026-12-19T21:00:00Z" -H "Authorization: Bearer $TOKEN"
```

شكل الخطأ في كل النقاط واحد:

```json
{ "error": "العميل غير موجود." }
```

### ملاحظات على البيانات

- **«قرب يخلص»**: الصنف بيظهر لو كميته الإجمالية في كل المخازن ≤ صفر (خلص)، أو لو له حد خطر أكبر من صفر وكميته ≤ الحد. الأصناف اللي مش ضابط لها حد خطر ومش ناقصة مبتظهرش.
- **«المديونيات»**: الرصيد من دفتر حسابات العملاء (`IPartnerLedgerService`) — نفس مصدر أرقام البرنامج، مش من عمود مخزّن.
- **الأكثر رواجًا**: فواتير البيع المرحّلة (`Posted`) بس، والإرجاعات مش مطروحة من الكمية.
- **المزامنة**: سحب بس. التطبيق بيبعت آخر `serverTimeUtc` عنده، والسيرفر بيرجّع اللي اتغير بعده. المحذوف بييجي بـ `isDeleted: true` عشان التطبيق يمسحه من عنده.

## ٤. الأمان

- التوكن HMAC-SHA256 موقّع بمفتاح بيتولد أول مرة ويتخزن في `api-signing.key` جانب التطبيق. امسح الملف ده لو عايز تلغي كل التوكنات.
- 5 محاولات دخول فاشلة كل 5 دقايق لكل اسم مستخدم + IP، بعدها 429.
- التطبيق للأدمن والمدير بس: أي مستخدم بدور Cashier أو Viewer بياخد 403.
- مفيش نقطة كتابة في النسخة الأولى، فالتطبيق مش قادر يعدّل بيانات المحل بالغلط.

## ٥. اللي مش موجود في النسخة الأولى

- تعديل بيانات من الموبايل (أصناف/فواتير/عملاء).
- إشعارات فورية (push) لما يحصل بيع.
- نسخة للكاشير أو المندوب — دي المرحلة اللي بعدها.
