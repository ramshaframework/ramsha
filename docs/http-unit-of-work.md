# HTTP Unit of Work في Ramsha

## ما الذي يصلحه هذا التغيير؟

إتمام الطلب أصبح مسؤولية middleware واحدة في الإطار، دون الحاجة إلى
FinancialTransactionMiddleware أو FinancialResponseBufferMiddleware أو
UnitOfWorkActionFlushFilter داخل ERP.

السلوك الافتراضي الجديد **تغيير مقصود في توافق دورة حياة طلبات HTTP**:

| الطلب | Transaction | اشتراط معاملة فيزيائية واحدة | حجز الرد إلى ما بعد الإتمام |
|---|---|---|---|
| GET / HEAD / OPTIONS / TRACE | لا | لا | لا |
| POST / PUT / PATCH / DELETE وأي method غير قراءة | نعم | نعم | نعم |

نوع HTTP افتراض وليس تفويضاً أو معرفة بمنطق العملية. لا تُجرِ كتابات تجارية
داخل GET. يمكن تخصيص POST للبحث أو endpoint للـstreaming كما هو موضح أدناه.
طلبات القراءة غير المحجوزة لا تحصل على ضمان تأخير الاستجابة حتى الإتمام.

## ترتيب خط الأنابيب

الترتيب القياسي أصبح:

```text
Exception handler
Routing (اختيار endpoint وmetadata)
Request Unit of Work (بدء الوحدة وخياراتها قبل أي قراءة تطبيقية)
Authentication
Organization context / access checks
Authorization
Endpoint + result serialization into the response buffer (for writes)
Final save → local events → save event changes → commit → UoW callbacks
Publish buffered response
Dispose unit and restore outer scope
```

Routing يسبق الوحدة لاختيار metadata. لا تضع وصولاً تطبيقياً لقاعدة البيانات
قبل middleware الوحدة (بما فيه middleware مخصص أو routing transformer يقوم بقراءات).
الإطار يرفض الانضمام الصامت لوحدة فعالة بدأت قبله، فلا يعلن نجاحاً قبل commit
وحدة خارجية لا يملكها. الـmiddleware المكرر مرفوض أيضاً.

طلب HTTP يبدأ الوحدة فعلياً من البداية؛ لم يعد ينتظر أول repository لتهيئة
حجز بخيارات افتراضية. تبقى APIs الحجز متاحة للمستهلكين خارج هذا المسار.
الوحدات الداخلية العادية تشترك في الوحدة الحالية، ولا تنفذ commit مستقلاً.
لا تستدعِ `Current.CompleteAsync()` من التطبيق؛ مالك الإتمام هو middleware.

## بقاء السياق الصحيح أثناء الإتمام

OrganizationContextMiddleware يسجل factory لإعادة دخول **نفس السياق الذي
تم التحقق منه**. بعد رجوع خط الأنابيب الداخلي، تعيد وحدة الطلب دخول هذا السياق
لتحضير الاستجابة النهائية والحفظ والأحداث المحلية والـcommit والـcallbacks.
ثم تستعيد السياق السابق. لا تعيد قراءة headers ولا تثق في معرفات يرسلها العميل
دون تحقق.

هذه إعادة دخول completion scope، وليست إتماماً مبكراً داخل Organization middleware؛
مالك واحد يتمم الوحدة بعد رجوع جميع middleware الداخلية، ولا توجد محاولة commit
ثانية. واجهة `IRequestUnitOfWorkFeature.AddCompletionScope` متاحة لتكاملات ambient
موثوقة أخرى، وليست آلية تفويض.

الطلبات العالمية تسجل سياقاً بلا منظمة، فلا تلتقط سياقاً خارجياً بالخطأ.
لا يلزم فلتر MVC لحفظ الكيانات قبل إغلاق سياق المنظمة، ويشمل الحل endpoints
غير MVC والأحداث التي تنشئ كيانات أثناء CompleteAsync.

## حجز الاستجابة

الحجز يعترض `IHttpResponseFeature` و`IHttpResponseBodyFeature`، ولا يبدل Stream
فقط. يشمل body/status/headers و`StartAsync` و`CompleteAsync` و`BodyWriter`
و`SendFileAsync`. لا تُرسل استجابة النجاح المحجوزة إلى النقل قبل نجاح الإتمام.

- OnStarting callbacks المسجلة داخل الوحدة تنفذ قبل اتخاذ قرار commit؛ حالة
  HTTP الفاشلة الناتجة عنها تؤدي إلى rollback أيضاً.
- `HasStarted` يبقى false بالنسبة للنقل أثناء الحجز؛ StartAsync لا يرسل headers.
- الحد الافتراضي لجسم الرد 8 MiB، في الذاكرة. تجاوزه يفشل قبل commit، حتى لو
  التقط التطبيق استثناء الكتابة. يمكن زيادة الحد باعتدال، وليس هناك buffering
  غير محدود أو spill-to-disk في هذه النسخة.
- `DisableBuffering` مرفوض في endpoint محجوز؛ عرّف سياسة streaming صريحة.
- عند فشل الحفظ أو الأحداث أو commit، تُستعاد response features الأصلية، ويُهمل
  الرد المحجوز بما فيه headers النجاح، ثم يتولى معالج الأخطاء الخارجي الاستثناء.
- يجب إبقاء exception handler خارج الوحدة، كما يفعل خط Ramsha القياسي.
- middleware خارج الوحدة يستطيع بدء النقل بنفسه؛ لا تضع middleware يرسل
  الاستجابة قبل تنفيذ الوحدة ثم تتوقع ضمان حجبها.

## الفشل والتراجع

- استثناء أو إلغاء قبل نجاح الإتمام: rollback باستخدام CancellationToken.None.
- HTTP status >= 400: rollback، دون معالجة أحداث الإتمام أو commit.
- وحدة أُلغيَت صراحة ثم تحاول إرجاع نجاح: يفشل الطلب، لا يصدر نجاح مضلل.
- `200` مع `{ success: false }` ليس فشلاً يستطيع الإطار تخمينه؛ أعد HTTP failure
  أو ارفع استثناء مناسباً.
- فشل OnCompleted callback بعد commit لا يلغي البيانات ولا يعيد commit أو يعيد
  محاولة العملية. قد يرى العميل خطأ رغم تثبيت البيانات؛ يلزم idempotency للعمل
  التجاري الحساس، وOutbox للآثار الخارجية التي تتطلب تسليماً موثوقاً.
- انقطاع العميل أثناء إرسال الرد بعد commit لا يلغي البيانات المثبتة.

`IsRolledBack` أضيفت إلى IUnitOfWork بقيمة افتراضية تحافظ على تطبيقات الواجهة
المخصصة؛ التنفيذ الأساسي وChildUnitOfWork يرجعان الحالة الحقيقية.

## الذرّية وEF Core

طلبات الكتابة الافتراضية تستخدم `RequireAtomicTransaction()`: كل DbContexts
المشاركة يجب أن تستخدم **نفس الاتصال والمعاملة الفيزيائيين**. وجود connection
string متطابق وحده لا يكفي. اضبط مشاركة الاتصال عبر تكامل ExistingConnection
المدعوم عند إنشاء السياقات. الوحدة ترفض تكويناً غير ذري قبل حفظ التغييرات.

هذا ليس distributed transaction. قواعد بيانات مستقلة أو HTTP أو الملفات لا
تصبح جزءاً من transaction واحدة. لا تعطل الفحص لإخفاء خطأ تهيئة مالي.

كما لم يعد UoWDbContextProvider يبتلع فشل BeginTransaction ويواصل دون معاملة.
طلب transaction غير المدعوم يفشل بوضوح حتى عند تعطيل اشتراط الذرّية.

## التخصيص الاختياري

لا تحتاج المسارات المالية الاعتيادية إلى أي middleware أو filter خاص.

### POST للبحث فقط

```csharp
[RequestUnitOfWork(
    IsTransactional = false,
    BufferResponse = false,
    RequireAtomicTransaction = false)]
public Task<SearchResult> SearchAsync(...) { ... }
```

الـattribute في namespace `Ramsha.AspNetCore` وتقرأ من endpoint metadata، ويمكن
استخدام `WithMetadata` مع minimal APIs. هذه ليست UnitOfWorkAttribute القديمة
المعلقة الخاصة بالـinterception.

### سياسة مركزية عند الحاجة

```csharp
builder.Services.Configure<RamshaRequestUnitOfWorkOptions>(options =>
{
    options.MaxBufferedResponseBytes = 16 * 1024 * 1024;
    // اختياري: SelectPolicy يتقدم على metadata أيضاً.
    // options.SelectPolicy = http => new RequestUnitOfWorkPolicy(...);
});
```

`RequestUnitOfWorkPolicy` يتضمن IsTransactional وBufferResponse و
RequireAtomicTransaction وIsolationLevel وTimeout. Timeout بالمللي ثانية في
تكامل RamshaDbContext الحالي، ويطبق كـcommand timeout وليس مهلة كلية للطلب.

Streaming يتطلب BufferResponse=false صراحة؛ عند تعطيله لا يوجد ضمان منع رد
مبكر، لذلك لا تخلط بثاً طويلاً وترحيلاً مالياً يجب إعلان نجاحه بعد commit.

Jobs/Console لا تتأثر بافتراضات HTTP؛ تبقى خيارات Begin الصريحة هي المرجع.

## تحديث ERP

بعد تحديث حزم Ramsha والتحقق من الاختبارات في بيئة التطبيق:

1. احذف تسجيل واستخدام FinancialResponseBufferMiddleware.
2. احذف FinancialTransactionPipelineContributor وFinancialTransactionMiddleware.
3. احذف UnitOfWorkActionFlushFilter وتسجيله في MVC.
4. أبقِ UseRamsha وتكامل Organization وخيارات مشاركة اتصال DbContexts العادية.
5. عرّف فقط استثناءات حقيقية مثل POST للبحث أو streaming، لا قائمة مسارات مالية.
6. اختبر ترحيلاً كاملاً وفشل الحفظ والـcommit وعدم تكرار الطلبات على ERP.

## الاختبارات وحالة التحقق

`RequestUnitOfWorkTests` تستخدم TestServer وSQLite وUoWDbContextProvider الحقيقي
ومعاملات فعلية وCompanyOwned/BranchOwned interceptors. تغطي الحفظ المؤجل وكتابات
الأحداث وسياق callbacks، وفشل save/event/commit، وHTTP failures بعد flush،
وStartAsync/BodyWriter/CompleteAsync، وحدود الحجز، والإلغاء، ورفض المنظمة،
والسياسات الافتراضية وread-only POST، وعدم fallback عند فشل بدء transaction.

اختبارات AtomicUnitOfWorkTests الحالية تغطي مشاركة السياقات والمعاملة الفيزيائية
ورفض الاتصالات المستقلة. شغّل:

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --filter 'FullyQualifiedName~RequestUnitOfWorkTests|FullyQualifiedName~AtomicUnitOfWorkTests|FullyQualifiedName~UnitOfWorkTests'
```

لا يتوفر .NET SDK في بيئة التحرير؛ لم يتم بناء أو تشغيل الاختبارات هنا.
فحص صياغة C# وgit diff لا يثبت صحة التكامل أو نجاح الاختبارات.
