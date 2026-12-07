# تجربة Settings عبر SimpleAppDemo

الملف `SettingsDemo.http` فيه طلبات جاهزة بالترتيب، وتستخدم **واجهات Ramsha الحقيقية**
`/api/settings` للحفظ والقراءة والحذف. المسارات الإضافية تحت `/api/demo/settings`
لمشاهدة القيم الفعلية فقط، وليست بديلاً عن إدارة الإعدادات.

## التشغيل

يلزم .NET 10 SDK وPostgreSQL ومتطلبات SimpleAppDemo المعتادة (بما فيها قاعدة التطبيق
المهيأة وRedis إذا كان مزود الكاش لديك يستخدمه). لم يتغير إعداد Identity أو بياناته.
لا تحتاج إنشاء مستخدمي Identity لتجربة الهويات المحلية أدناه.

التجربة **جاهزة ومفعّلة في Development** بمفتاح تجريبي ثابت ومتطابق مع ملف الطلبات.
لا تحتاج PowerShell أو متغيرات بيئة أو User Secrets أو نسخ مفتاح.

1. تأكد أن migration `UpdateSettings` الموجودة بالمشروع مطبّقة على قاعدة التطبيق.
2. في Visual Studio اختر **SimpleAppDemo** مشروع التشغيل، واختر profile **http** ثم شغّله.
3. افتح `SimpleAppDemo/SettingsDemo.http` واضغط **Send Request** على الطلبات بالترتيب.

العنوان الجاهز `http://localhost:5149`. أول طلب يقرأ القيم الفعلية كـAlice.
المفتاح الموجود بالفعل في إعدادات Development وملف الطلبات هو:

```text
ramsha-settings-local-demo-key-123456789
```

**هذا مفتاح عينة عام وليس سراً أو حماية لخادم منشور. استخدم هذا الوضع محلياً فقط،
ولا تعرض التطبيق على الإنترنت أو شبكة مشتركة وهو مفعّل.** لا تتفعّل مصادقة التجربة
خارج Development حتى لو وضعت Enabled=true. لم يتغير إعداد مصادقة الإنتاج.

إذا كنت قد ضبطت SettingsDemo سابقاً في User Secrets أو متغيرات البيئة، احذف القيم
القديمة لأنها تتغلب على `appsettings.Development.json`، ثم أعد تشغيل التطبيق.
إذا اخترت profile **https**، عدّل `baseUrl` في ملف الطلبات إلى `https://localhost:7112`.

الرأسان موجودان في كل طلب يحتاج هوية؛ لا تحتاج إضافتهما يدوياً:

```http
X-Settings-Demo-Key: ramsha-settings-local-demo-key-123456789
X-Settings-Demo-User: admin
```

الهويات المسموحة `admin` و`alice` و`bob`، ومعرفاتها على الترتيب:
`settings-demo-admin` و`settings-demo-alice` و`settings-demo-bob`.
المفتاح الصحيح مع persona=admin يمنح **صلاحية إدارة Settings للتجربة فقط**؛ لا توجد
نقطة وصول عامة لإنشاء أدمن أو تعديل صلاحيات Identity. يُرفض المفتاح على مسارات خارج
Settings وconfiguration. الطلبات بدون رأس التجربة تبقى على آلية تسجيل الدخول الأصلية.

## قاعدة البيانات والـmigrations

Settings تستخدم **`AppDbContext` نفسه وقاعدة بيانات التطبيق** عبر اتصال `Default`.
السياق ينفذ `ISettingsManagementDbContext` ويعرض `DbSet<Setting>`، والتسجيل يستبدل
سياق الموديول بـ`AppDbContext` دائماً، وليس فقط عند تفعيل وضع التجربة.
لا يوجد سياق/اتصال مستقل لـSettings ولا endpoint لإنشاء قاعدة البيانات.

**المشروع يحتوي migration باسم `UpdateSettings` أضفتها أنت. تأكد من تطبيقها قبل إرسال الطلبات**،
مع تحديد `--context AppDbContext` عند استخدام أدوات EF. لا تحتاج إنشاء migration مكررة.
جدول Settings القديم يحتاج تحديث النموذج الحالي بما فيه `ConcurrencyStamp` وتطبيع
`ProviderKey` إلى سلسلة فارغة للنطاق العام والفهرس الفريد على Name/ProviderName/ProviderKey.
راجع الـmigration والبيانات القديمة والتكرارات قبل تطبيقه، وخذ نسخة احتياطية عند الحاجة.
لم يُنفذ `EnsureCreated` أو `Migrate` تلقائياً؛ تطبيق الـmigration يبقى يدوياً.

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
- يمكن مشاهدة التشفير مباشرة في **قاعدة التطبيق**:

```sql
SELECT "Name", "ProviderName", "ProviderKey", "Value"
FROM "Settings" WHERE "Name" = 'Demo.ApiKey';
-- Value يبدأ بـ ramsha-protected:v1: ولا يحتوي القيمة الأصلية.
```

اختبارات الرفض الجاهزة: إدارة G كمستخدم عادي=403، تعديل مستخدم آخر=403، نوع قيمة
غير صحيح=400، provider غير مسموح=400، مفتاح تجربة خاطئ=401.

التعطيل: اجعل `SettingsDemo:Enabled=false` في إعدادات Development ثم أعد تشغيل التطبيق. بعد التعطيل/في Production لا تُسجل مصادقة التجربة، وعمليات controller
التشخيص لا تنفذ. قيم التجربة تبقى مخزنة حتى تحذف overrides صراحة؛ لا يوجد تنظيف تدميري تلقائي.

## تجربة المجموعات من Scalar

بعد التشغيل، أضف رأسي التجربة الموجودين أعلاه إلى الطلب، ثم:

1. `GET /api/settings/groups?providerName=G` كـadmin: المجموعات التي تحتوي إعدادات مسموحة
   لهذا النطاق، مع `displayName` و`description` و`settingCount`.
2. `GET /api/settings/groups/SettingsDemo/definitions?providerName=G`: تعريفات المجموعة
   لبناء شاشة الموديول، وتشمل النوع وDefault الآمن والخيارات والمزوّدات.
3. `GET /api/settings?groupName=SettingsDemo&providerName=G`: قيم هذه المجموعة فقط.
   `hasOverride` يوضح وجود قيمة في النطاق المحدد. إذا كان false فقد يكون `value` هو
   Default التعريف؛ هذه ليست قراءة الـfallback الفعلية. `Demo.PageSize` مثلاً قد يرجع
   25 هنا بينما `/api/demo/settings/effective` يرجع 50 من Configuration.
4. كرر قراءة التعريفات كـalice مع `providerName=U`: تظهر إعداداتها القابلة للتعديل فقط؛
   لا تظهر Title أو ApiKey. لا ترسل providerKey عند إدارة المستخدم الحالي.
5. `groupName=Missing` يرجع 404. محاولة Alice قراءة المجموعات بنطاق G ترجع 403.

المجموعة لا تنشئ namespace أو صلاحية جديدة، ولا تُخزّن مع كل صف قيمة.
الإعدادات غير المحفوظة موجودة في النتائج لأن القائمة تأتي من التعريفات.
الطلبات 26–31 في `SettingsDemo.http` تغطي هذه الحالات. لا توجد migrations جديدة.

## المجموعات المتداخلة والقراءة الجماعية

الديمو يحتوي شجرة صريحة:

```text
SettingsDemo
└── SettingsDemo.Receipt
    └── SettingsDemo.Receipt.Printing
```

من Scalar استخدم نفس رأسي التجربة ثم:
- قائمة المجموعات تعرض `parentName` و`settingCount` للإعدادات المباشرة و`totalSettingCount`
  للمجموعة وأبنائها، محسوبة بعد فحص الصلاحيات والمزوّدات.
- `GET /api/settings/groups/SettingsDemo/definitions?providerName=G` يعرض التعريفات المباشرة فقط.
- أضف `&includeChildren=true` لضم كل المستويات الفرعية.
- `GET /api/settings?groupName=SettingsDemo&providerName=G&includeChildren=true` يعرض قيم الشجرة
  للنطاق المطلوب مع حجب السر. لا تزال هذه قراءة إدارية، وليست effective fallback.
- `groupName=SettingsDemo.Receipt` مع `includeChildren=true` يختار الإيصال والطباعة فقط.

التداخل لا يغيّر أسماء الإعدادات ولا يورّث الصلاحيات أو Providers تلقائياً.
المزوّدان المدمجان U وG يدعمان القراءة على دفعات؛ المزوّدات القديمة تبقى متوافقة بالقراءة الفردية.
مسار effective في الديمو يقرأ دفعة أسماء آمنة صريحة ولا يصدّر كل المجموعة أو أسرارها.
الطلبات 32–37 جاهزة في ملف HTTP. لم تتغير جداول البيانات أو الـmigrations.

## أسماء عرض قابلة للترجمة

`SettingDef` يستخدم `LocalizableString.Create<AppResource>(key)` لأسماء المجموعة الرئيسية
والإيصال والطباعة، وكذلك اسم إعداد اللغة. الترجمات موجودة في `Resources/App/ar.json`
و`Resources/App/en.json`، مع بقاء أسماء المجموعات والإعدادات الثابتة بدون تغيير.

من Scalar جرّب قائمة المجموعات مع `culture=ar&ui-culture=ar` ثم `culture=en&ui-culture=en`.
ستتغير `displayName` حسب لغة الطلب، وليس حسب قيمة `Demo.Language` المحفوظة. ويمكن تجربة
تعريفات المجموعة بنفس المعاملات لعرض اسم إعداد اللغة المترجم. الطلبات 38–40 جاهزة في ملف HTTP.
لا تحتاج migration، ولا تغيّر آلية الصلاحيات أو فلترة الأسرار.
