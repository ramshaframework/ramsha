# تجربة Settings عبر SimpleAppDemo

الملف `SettingsDemo.http` فيه طلبات جاهزة بالترتيب، وتستخدم **واجهات Ramsha الحقيقية**
`/api/settings` للحفظ والقراءة والحذف. المسارات الإضافية تحت `/api/demo/settings`
لتهيئة قاعدة التجربة ومشاهدة القيم الفعلية فقط، وليست بديلاً عن إدارة الإعدادات.

## التشغيل

يلزم .NET 10 SDK وPostgreSQL ومتطلبات SimpleAppDemo المعتادة (بما فيها قاعدة التطبيق
المهيأة وRedis إذا كان مزود الكاش لديك يستخدمه). لم يتغير إعداد Identity أو بياناته.
لا تحتاج إنشاء مستخدمي Identity لتجربة الهويات المحلية أدناه.

وضع التجربة **معطل افتراضياً**، ولا يتفعّل خارج Development حتى لو وضعت Enabled=true.
ولتشغيله، اضبط متغيرات البيئة في نفس نافذة التشغيل، ولا تحفظ المفتاح في Git:

PowerShell:

```powershell
$env:SettingsDemo__Enabled = "true"
$env:SettingsDemo__Key = ([guid]::NewGuid().ToString("N") + [guid]::NewGuid().ToString("N"))
$env:SettingsDemo__Key # انسخه إلى متغير demoKey في ملف الطلبات عند الحاجة
# غيّر الاتصال إذا كان PostgreSQL عندك مختلفاً:
# $env:ConnectionStrings__SettingsManagement = "Host=localhost;Database=SimpleAppDemoSettings;Username=postgres;Password=..."
dotnet run --project SimpleAppDemo --launch-profile http
```

Bash:

```bash
export SettingsDemo__Enabled=true
export SettingsDemo__Key="$(openssl rand -hex 32)"
# استخدم نفس المتغير في عميل الطلبات، ولا ترسله أو تحفظه في المستودع.
dotnet run --project SimpleAppDemo --launch-profile http
```

العنوان الافتراضي `http://localhost:5149`. استخدمه محلياً فقط، ولا تعرض وضع التجربة
على الإنترنت أو ترسل المفتاح عبر اتصال غير موثوق. يمكن استخدام profile HTTPS أيضاً
مع تعديل baseUrl في ملف الطلبات.

أرسل الرأسين مع الطلبات:

```http
X-Settings-Demo-Key: <المفتاح الذي أنشأته>
X-Settings-Demo-User: admin
```

الهويات المسموحة `admin` و`alice` و`bob`، ومعرفاتها على الترتيب:
`settings-demo-admin` و`settings-demo-alice` و`settings-demo-bob`.
المفتاح الصحيح مع persona=admin يمنح **صلاحية إدارة Settings للتجربة فقط**؛ لا توجد
نقطة وصول عامة لإنشاء أدمن أو تعديل صلاحيات Identity. يُرفض المفتاح على مسارات خارج
Settings وconfiguration. الطلبات بدون رأس التجربة تبقى على آلية تسجيل الدخول الأصلية.

## قاعدة التجربة

في `appsettings.Development.json` اتصال مستقل باسم `SettingsManagement` إلى قاعدة
`SimpleAppDemoSettings`، حتى لا نعدل جدول Settings القديم الموجود في قاعدة التطبيق. عند تفعيل التجربة يستبدل
`DemoSettingsDbContext` سياق Settings فقط، واسم الاتصال مثبت على النوع الفعلي للسياق.
قبل بقية الطلبات نفّذ:

```http
POST /api/demo/settings/database
```

بهويّة admin والمفتاح. ينشئ مخطط Settings الحالي في **قاعدة فارغة مستقلة** عبر
EnsureCreated؛ يلزم مستخدم PostgreSQL لديه صلاحية إنشائها، أو أن تنشئ قاعدة فارغة أولاً.
يرفض initializer استخدام اسم قاعدة التطبيق الرئيسية. لا يحذف قواعد أو بيانات، ولا ينفذ
migrations تلقائية. إذا كانت قاعدة التجربة تحتوي مخططاً قديماً، استخدم قاعدة تجربة جديدة
فارغة أو طبّق migration صريحاً؛ لا يُعد EnsureCreated أداة ترقية. لا تغيّر قاعدة قائمة
بغرض هذه التجربة. الطلب الأول قد ينشئ قاعدة بيانات؛ لا تنفذه إلا على قاعدة التجربة.

## الإعدادات والنتائج

| الاسم | Default | Configuration في Development | العميل | تعديل المستخدم لنفسه |
|---|---|---|---|---|
| Demo.Language | ar | غير محدد | نعم | نعم |
| Demo.PageSize | 25 | 50 | نعم | نعم |
| Demo.NotificationsEnabled | true | غير محدد | نعم | نعم |
| Demo.Title | Title from definition | Title from appsettings | لا | لا |
| Demo.ApiKey | null | غير مستخدم؛ G فقط | لا؛ مشفر | لا |

- `GET /api/demo/settings/effective` يعرض القيم الفعلية حسب U → G → C → M.
- ضع Language=en تحت G كـadmin، ثم Language=fr تحت U كـalice: Alice ترى fr وBob يرى en.
- جرّب PageSize=0 وNotificationsEnabled=false: تبقى هذه قيماً صحيحة ولا يسقط الـfallback.
- إدارة `/api/settings` تفحص نطاق المزود المحدد، وليست بديلاً عن resolver للقيمة الفعلية.
- الحذف/JSON null يزيلان الـoverride: يعود U إلى G ثم C/M حسب الموارد المتاحة.
- `GET /api/configuration` يعرض فقط الثلاثة الآمنة تحت `extraProperties.settings`.
  لا يصدّر Demo.Title أو Demo.ApiKey. هذا المسار يستخدم أيضاً إعدادات اللغات العادية
  في SimpleAppDemo، فقاعدة التطبيق وخدمة localization يجب أن تكونا مهيأتين.
- بعد حفظ ApiKey وهمي، `GET /api/demo/settings/secret-status` كأدمن يعرض configured=true
  عبر القراءة وفك التشفير داخل السيرفر، **ولا يعرض السر**. القراءة الإدارية أيضاً تحجبه.
- يمكن مشاهدة التشفير مباشرة في قاعدة **التجربة**:

```sql
SELECT "Name", "ProviderName", "ProviderKey", "Value"
FROM "Settings" WHERE "Name" = 'Demo.ApiKey';
-- Value يبدأ بـ ramsha-protected:v1: ولا يحتوي القيمة الأصلية.
```

اختبارات الرفض الجاهزة: إدارة G كمستخدم عادي=403، تعديل مستخدم آخر=403، نوع قيمة
غير صحيح=400، provider غير مسموح=400، مفتاح تجربة خاطئ=401.

التعطيل: أوقف التطبيق واحذف متغيرات SettingsDemo__Enabled/SettingsDemo__Key أو اجعل
Enabled=false. بعد التعطيل/في Production لا تُسجل مصادقة التجربة، وعمليات controller
التشخيص لا تنفذ. قيم التجربة تبقى مخزنة حتى تحذف overrides صراحة؛ لا يوجد تنظيف تدميري تلقائي.
