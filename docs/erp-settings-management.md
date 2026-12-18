# Prompt للـERP agent: موديول إعدادات مستقل وواجهات متعددة النطاقات

> **تحديث التكامل:** انتقل دعم Company/Branch القابل لإعادة الاستخدام إلى
> `Ramsha.Organization.Settings`. استخدم [دليل التكامل الحالي](organization-settings.md)
> بدل إعادة تنفيذ providers/authorizer/targets داخل ERP. أبقِ تعريفات التطبيق وDbContext
> وتخصيصاته فقط. الأقسام أدناه تحتفظ بسياق التصميم الأصلي، وليست أمرًا بتكرار الجسر.

نفّذ تكامل SettingsManagement داخل ERP كموديول مستقل وفق تنظيم المشروع، مع صفحة إدارة من الـnav.
أعد استخدام Ramsha.SettingsManagement وعقوده وتخزينه، ولا تبنِ جدول قيم أو كتالوج موازياً. افحص
الموديولات الحالية وCurrentCompany/CurrentBranch والمصادقة وعزل البيانات وdesign system قبل العمل.
هذا prompt تكامل لا يطلب نقل مفهوم الشركات والفروع إلى framework. المثال أدناه يشرح تعريفات demo
وتسجيلها فقط، وليس implementation للشركات والفروع.

## Architecture والـassemblies — متطلب صريح

اتبع نفس نمط موديول Translations الموجود فعلياً داخل ERP، وليس تقسيم طبقات موديولات framework.
افحص Translations وTranslations.Contracts وانسخ نمط التنظيم والتسجيل والتبعيات المناسب، لا كوده.
المطلوب بالضبط مشروعان/assemblyان فقط، بدون App. prefix في أسماء الـassemblies:

1. Settings.Contracts، وكلاس الموديول AppSettingsContractsModule.
   يضم عقود ERP الإضافية فقط وDTOs اللازمة للتكامل والترجمة/تعريفات الإعدادات التي تنتمي لهذه الطبقة
   وفق نمط Translations.Contracts الحالي. استخدم عقود Ramsha الجاهزة ولا تعِد تعريفها محلياً.
2. Settings، وكلاس الموديول AppSettingsModule.
   يعتمد على Settings.Contracts ويضم implementations وruntime/management resolvers وتفويض الإدارة
   وcontrollers والخدمات ودمج persistence وفق نفس نمط Translations الموجود في ERP.

لا تنشئ Settings.Domain أو Settings.Application أو Settings.Persistence أو Settings.Api أو
Settings.Shared كـassemblies إضافية. يمكن تنظيم المسؤوليات بمجلدات داخل المشروعين.
إذا احتاج تكامل التخزين DbContext فاتبع نمط AppTranslationsDbContext في المشروع، وسمّه
AppSettingsDbContext داخل Settings، أو أعد استخدام سياق ERP الذي يستضيف Settings بالفعل عند وجوده؛
لا تضف DbContext أو جدولاً أو schema مكرراً لمجرد وجود موديول جديد. استخدم إعدادات replace/integration
الخاصة بـRamsha وفق النمط الموجود، ولا تبنِ repository/store موازياً.

اجعل AppSettingsModule يعتمد على AppSettingsContractsModule وعلى موديولات Ramsha اللازمة فقط،
وسجّل التكامل في التطبيق بنفس أسلوب Translations الحالي. Contracts لا يعتمد على Settings implementation
ولا على EF أو controllers. لا تطلب إعدادات طويلة من كل مستهلك ما دام الموديول يستطيع تسجيل تكامله.
تنظيم frontend يبقى وفق بنية واجهات المشروع، ولا يعني شرط assemblyين إنشاء واجهة backend إضافية.

## ما لديك في Ramsha

- التعريفات: ISettingDefinitionProvider، ISettingDefinitionContext، SettingDefinition، مجموعات صريحة
  متداخلة بـParentName، مع DisplayName وDescription قابلين للترجمة.
- ISettingResolver يقرأ القيمة الفعالة لأول مصدر يجد قيمة؛ false و0 والنص الفارغ قيم صالحة وليست غياباً.
- الترتيب الافتراضي مع management: U ثم G ثم C ثم M. U مستخدم، G عام، C configuration، M default.
- لا يوجد R للإعدادات؛ لا تنقل فكرة اتحاد صلاحيات الأدوار إلى قيمة إعداد مفردة.
- ISettingManager وISettingManagerStore يديران التخزين؛ ISettingStore يقرأ runtime مع حماية الأسرار.
- ISettingsService/SettingsService واجهة التطبيق المصرّح بها، وSettingsController HTTP.
- Runtime read batching موجود للـU/G. مجرد اشتقاق management resolver مخصص لا يضمن fast-path batch؛
  طبق العقود الاختيارية المناسبة صراحة عند الحاجة مع احترام HasOverride وعدم فك الأسرار للإدارة.

## تعريفات demo حقيقية داخل Contracts

أضف تعريفات إعدادات تجريبية في طبقة Contracts لأي موديول مناسب موجود (أو Settings.Contracts)،
وليس في implementation أو controller. اجعل الاسم والمساحة واضحين مثل Demo:Settings بحيث لا
تتصادم مع إعدادات الإنتاج. تعريفات الموديولات تبقى عند الموديول المالك؛ لا تنقل كل تعريفات ERP
إلى Settings.Contracts لمجرد أنه يحتوي واجهة الإدارة.

أنشئ كلاساً يطبق ISettingDefinitionProvider ثم عرّف في Define مجموعات متداخلة وإعدادات typed.
مثال توضيحي يستعمل AppResource المشترك؛ للتعريفات الفعلية استخدم مورد الموديول المالك المسجل
وفق نمط موارد Translations.Contracts، مع تمديد AppResource بالطريقة المعتمدة عند الحاجة:

```csharp
using Ramsha.Settings;
using Ramsha.Localization.Abstractions;
// أضف using لمساحة AppResource الفعلية في ERP.

public sealed class DemoSettingDefinitionProvider : ISettingDefinitionProvider
{
    private static ILocalizableString L(string key) => LocalizableString.Create<AppResource>(key);

    public void Define(ISettingDefinitionContext context)
    {
        context.Group("Demo:Settings", group =>
        {
            group.DisplayName(L("DemoSettings:Title"))
                .Description(L("DemoSettings:Description"));

            group.Setting("Demo:Settings:PageSize", 25)
                .DisplayName(L("DemoSettings:PageSize"))
                .Description(L("DemoSettings:PageSizeHelp"))
                .Providers(["U", "G", "C", "M"])
                .UserEditable()
                .ExposeToClient();

            group.Group("Demo:Settings:Receipts", receipts =>
            {
                receipts.DisplayName(L("DemoSettings:Receipts"))
                    .Description(L("DemoSettings:ReceiptsHelp"));

                receipts.Setting("Demo:Settings:Receipts:Copies", 1)
                    .DisplayName(L("DemoSettings:Copies"))
                    .Description(L("DemoSettings:CopiesHelp"))
                    .Providers(["Branch", "Company", "G", "C", "M"]);

                receipts.Setting("Demo:Settings:Receipts:Enabled", true)
                    .DisplayName(L("DemoSettings:Enabled"))
                    .Description(L("DemoSettings:EnabledHelp"))
                    .Providers(["Branch", "Company", "G", "C", "M"]);
            });

            group.Setting<string>("Demo:Settings:IntegrationSecret")
                .DisplayName(L("DemoSettings:Secret"))
                .Description(L("DemoSettings:SecretHelp"))
                .Providers(["G"])
                .Encrypt();
        });
    }
}
```

سجّل الكلاس مرة واحدة في DI وأضفه إلى RamshaSettingsOptions.DefinitionProviders من BuildServices
في كلاس الموديول Contracts المالك. إذا وضعت التعريفات في Settings.Contracts فمكان التسجيل
AppSettingsContractsModule. مثال جزء التسجيل:

```csharp
context.Services.AddTransient<DemoSettingDefinitionProvider>();
context.Configure<RamshaSettingsOptions>(options =>
    options.DefinitionProviders.TryAdd<DemoSettingDefinitionProvider>());
```

أضف using لـMicrosoft.Extensions.DependencyInjection ولـRamsha.Settings وتبعيات module/assembly
اللازمة وفق الموجود، ولا تضف dependency من Contracts إلى Settings implementation. تحقق من عدم
تسجيل التعريف أو أسماء المجموعات مرتين عبر الاكتشاف التلقائي والتسجيل الصريح. أعد استخدام نمط
resource registration/embedded JSON في الموديول الحالي، وأضف جميع مفاتيح المثال إلى ar/en.

تعريف default لا يحتاج seed لسجل قيمة في DB. لا تكتب defaults كتخصيصات تلقائية؛ يجب أن تظهر
hasOverride=false حتى يحفظ مستخدم مخول تخصيصاً. لا تستخدم سراً حقيقياً في المثال ولا default مشفراً
أو plaintext للسر، ولا تجمع Encrypt مع ExposeToClient أو UserEditable. لا تجعل التجربة تغيّر قواعد
أعمال ERP الحقيقية. PageSize وحده هنا مصنف صراحة للعميل لأنه تفضيل آمن؛ البقية ليست client-visible.

يجب أن تتيح demo تجربة bool=false وnumber=0 وstring فارغ (أضف نص ReceiptPrefix تجريبياً)، ومجموعات
متداخلة، وتخصيص عام وشركة وفرع، وreset وعرض حالة سر بدون إرجاعه. قراءة القيم الفعالة الموثوقة
تكون عبر ISettingResolver أو ISettingGroupReader على الخادم؛ لا تعرض ناتجهما كاملاً كـHTTP لأنهما
قد يقرآن أسراراً. ValueType ليس UI schema؛ لا تخترع خيارات enum لا يرسلها الخادم.

## نطاقات ERP

أضف Company وBranch أو أسماء غير متعارضة ومتسقة؛ لا تستخدم C للشركة لأنه configuration بالفعل.
لكل نطاق runtime value resolver وmanagement resolver مع DI وتسجيل قائمة options المناسبة. runtime
يقرأ السياق الموثوق، وmanagement يستقبل هدفاً صريحاً قد يختلف عن شركة المدير الحالية.

Company key معرف الشركة، وBranch key ثابت وغير متعارض يضم الشركة والفرع، يُبنى ويُتحقق منه server-side
ولا يركبه frontend. تحقق من وصول المستخدم وتبعية الفرع وصحة النطاق قبل التفويض/قراءة البيانات.
شركة بدون فرع تتجاهل Branch وتقرأ Company؛ لا تختار فرعاً تلقائياً ولا تجمع قيم فروع مختلفة.
غياب الشركة ليس نطاق جميع الشركات، والنطاق الممنوع لا يتحول بصمت إلى قراءة G.

ترتيب مقترح لإعدادات العمل: Branch ثم Company ثم G ثم C ثم M. قيد Providers لكل تعريف حتى لا
يستطيع U العام تجاوز قواعد العمل الإلزامية؛ Providers=[] تسمح بكل المسجل. لتفضيلات المستخدم استخدم
U ثم G ثم C ثم M. احتفظ بمعنى U ومفتاح UserId الحالي. لا تضف UserCompany/UserBranch إلا إذا احتاجها
التطبيق فعلاً، ولا توسع هذا التكليف بها تلقائياً.

حذف تخصيص الفرع يرجع القراءة إلى الشركة، وتعديل الشركة لا يمسح تخصيصات فروعها. إعدادات الشركة
ليست bulk update لكل الفروع. عملية تشمل فروعاً متعددة تحتاج قراءة كل نطاق مستهدف أو قاعدة عمل صريحة.
لا تفترض أن قيمة القراءة في «جميع الفروع» تمثل overrides الفروع المختلفة.

## تفويض الإدارة

استبدل/زيّن ISettingManagementAuthorizer. المورد SettingManagementResource يحمل العملية
DiscoverProvider/Read/Write/Reset، المصدر، المفتاح المطبّع، واسم الإعداد/المجموعة عند توفره، وخصائص
IsSecret/IsUserEditable. اكتشاف المصدر بلا مفتاح هدف؛ لا تحاول فك CompanyId في هذه الحالة.

scope checks لا تحمل اسم إعداد؛ item checks تأتي قبل إخراج بياناته أو قراءته أو تعديله. يمكن السماح
بالقراءة ورفض Write أو Reset؛ المحرر يعكس ذلك بـcanEdit/canReset ويعاد التفويض عند الحفظ. item 403
في قراءة collection يحذف الإعداد قبل استعلام قيمته. IsPrivileged=true للنطاق يسمح بالنظر في التعريفات
غير الشخصية/السرية لكنه لا يلغي item checks، ولا يتيح قراءة قيمة سرية.

احتفظ بالسلوك الآمن الافتراضي: غير المدير لا يدير إلا U لنفسه لإعداد user-editable وغير سري. اربط
تفويض المدير بالنطاق المستهدف والإعداد والعملية، لا بصفة admin عامة تفتح كل الشركات. G يحتاج إدارة
عامة مناسبة. امنع التصعيد والوصول إلى شركة أخرى أو بيانات مستخدم آخر بتغيير providerKey.
كل endpoints الأصلية والإضافية يجب أن تطبق السياسة؛ wrapper محمي وحده لا يكفي.

هذا authorizer لا يستقبل القيم السرية المقترحة ولا يحل محل تحقق قواعد العمل: أضف validations المناسبة
للإعدادات التجارية في موديولها المالك، مع الحفاظ على type validation والتشفير الموجودين. استخدم
التدقيق الحالي دون تسجيل plaintext للأسرار، ولا تسجل نتيجة ناجحة قبل نجاح المعاملة. أي invalidation
أو تحديث runtime cache يكون بعد commit الفعلي وبعزل الشركة/الفرع/المستخدم؛ لا تضف كاشاً عاماً للتكليف.

## APIs وDTOs

راجع docs/settings-management-editor.md في Ramsha للعقود والمثال الكامل:
- GET /api/settings/providers: مصادر الإدارة المسموحة، لا C/M للكتابة، ولا دليل على إذن إدارة كل الأهداف.
- GET /api/settings/editor?providerName=...&providerKey=...&groupName=...&includeChildren=true:
  groupName اختياري، includeChildren=false افتراضياً ولا يكون true دون groupName.
- Root: providerName وproviderKey وgroups وsettings. المجموعات flat بـparentName مع أسلاف مصرحين.
- العنصر: definition وoverrideValue وhasOverride وcanEdit وcanReset. definition تحمل النوع والاسم
  والمجموعة والعنوان والوصف وdefaultValue غير السري وisSecret وisUserEditable وisVisibleToClients وproviders.
- overrideValue تخصيص الهدف نفسه فقط؛ ليست قيمة المدير الحالية أو قيمة موروثة. عند الغياب تكون null
  وhasOverride=false، مع بقاء defaultValue معلومة مستقلة. لا تعرض default وكأنه قيمة Company موروثة.
- الأسرار overrideValue/defaultValue لها null دائماً. اعرض «مضبوط» حسب hasOverride مع استبدال/إزالة،
  لا حقول عرض السر، ولا placeholder يرسل masked text كقيمة جديدة.
- POST /api/settings/{settingName}: body يحوي providerName وproviderKey وsettingValue typed JSON.
- DELETE /api/settings/{settingName}?providerName=...&providerKey=... لإزالة التخصيص.
  POST مع settingValue=null أو غائبة reset أيضاً، وليس تخزين literal null. فرّق عن string فارغ.
- لا يوجد bulk save ذري. اعتمد حفظاً مستقلاً واضحاً لكل إعداد، ولا تعرض مجموعة طلبات كعملية واحدة.
- المسارات القديمة للقيم/التعريفات/المجموعات باقية. لا تستخدم runtime Resolve لملء محرر هدف آخر.
- لا يوجد API جاهز للقيمة الموروثة أو مصدرها لهدف إداري arbitrary؛ لا تختلقهما. إذا احتاجهما العمل
  لاحقاً صمّم عقد قراءة هدف صريحاً ومصرحاً به، وليس تبديل سياق المدير العام.

## UI/UX — واجهة جميلة وحديثة وسهلة الاستخدام مطلب أساسي

لا أريد صفحة إدارية خاماً أو جدول inputs مزدحماً. صمّم تجربة منتج احترافية وجميلة ومتناسقة مع
نظام ERP: hierarchy بصري واضح، مسافات متوازنة، typography مقروءة، ألوان هادئة، ومعلومات النطاق
في مكان ثابت. لا تغيّر مكتبة الواجهة أو تضف design system موازياً لمجرد التجميل.

على desktop اجعل تنقل المجموعات في جانب ومحتوى الإعدادات في المساحة الرئيسية، وشريطاً واضحاً
لاختيار المصدر والهدف وملخص النطاق. استخدم أقساماً/cards عند فائدتها بدون card لكل معلومة صغيرة.
على mobile اجعل اختيار المجموعة عبر drawer/select مناسب، وحقولاً كاملة العرض دون scroll أفقي.
لا تجعل أزرار الحفظ الثابتة تغطي المحتوى أو لوحة المفاتيح.

اعرض أسماء مفهومة مثل «عام التطبيق / مستخدم / شركة / فرع» بدلاً من الرموز وحدها، مع إظهار
الهدف دائماً. إظهار تخصيص موجود/لا تخصيص/سري مضبوط يكون بشارات ونص واضح لا بلون وحده.
حفظ كل إعداد مستقل مع حالة loading/saved/error ومراجعة reset عند احتمال فقد قيمة؛ لا تعرض زر
«حفظ الكل» يوهم بمعاملة ذرية غير مدعومة. لا تحفظ كل ضغطة كتابة بطلب منفصل.

استخدم تجربة بسيطة ومباشرة للمستخدم غير التقني، مع help text مختصر وإفصاح تدريجي للتفاصيل
التقنية بدلاً من إظهار providerKey وCLR type للجميع. حافظ على الوصول للبيانات التقنية عند الحاجة
الإدارية دون أن تطغى على العمل اليومي. أضف transitions خفيفة فقط واحترم reduced-motion.


صفحة مستقلة «إدارة الإعدادات» من nav، مع مصدر إدارة واختيار هدف مناسب (عام/مستخدم/شركة/فرع).
استعمل selectors قابلة للبحث لا raw IDs، وحل الأهداف في backend مع التحقق من الوجود والملكية.
أظهر الهدف والنطاق دائماً، ولا تبدل CurrentCompany العام بمجرد تصفح إعدادات هدف آخر.

مجموعات وشجرة تنقل من ParentName الصريح، بحث محلي بالعناوين والأوصاف والأسماء، احتفاظ بالأسلاف،
وقراءة group/subtree عند الحاجة. ادعم ungrouped settings ولا تخفِها خطأً. العدادات في editor تخص
الاختيار المصرح المعاد فقط، وليس كامل التطبيق عند تقييد المجموعة.

محررات مناسبة للأنواع المعروفة: boolean switch وnumber وtext ونحوها. ValueType CLR metadata وليس
أمراً بتحميل نوع أو توليد نموذج معقد تلقائياً. الأنواع المركبة تحتاج محرراً صريحاً أو JSON editor
متحققاً منه حسب conventions المشروع، ولا تدّع وجود enum/options/UI schema لا يرسله framework.

ميّز «تخصيص موجود» عن default وعن «لا تخصيص». زر reset واضح مع شرح أنه يعيد سلسلة fallback ولا
ينسخ قيمة الشركة إلى الفرع. احترم canEdit/canReset، ولا تعرض read-only كقابل للحفظ. بعد الحفظ أعد
تحميل الهدف مع إظهار نجاحه/فشله، واحذر مسح تعديلات أحدث أو تطبيق رد متأخر لهدف سابق.

ادعم dirty guard وتبديل النطاق والرجوع وdeep links، وإلغاء الطلبات القديمة، ومنع submit المتكرر،
وحالات skeleton/empty/search-empty/401/403/error/retry. التزم بالـdesign system وresponsive وRTL/LTR
والعربية والإنجليزية وإمكانية الوصول ولوحة المفاتيح. لا حاجة إلى واجهة إدارة عامة على حساب صفحة
تفضيلات المستخدم الذاتية؛ أعد استخدامها إن كانت موجودة دون توسيع صلاحياتها.

حدّث فقط state/cache العميل المتأثر بعد النجاح. لا توسع ExposeToClient تلقائياً لمجرد إدارة إعداد؛
إعدادات عامة كثيرة وأسرار يجب ألا تصل إلى /api/configuration. backend يبقى مرجع الأمان لا flags الواجهة.

## تنظيم وتسليم

التزم بالمشروعين Settings وSettings.Contracts والكلاسين AppSettingsModule وAppSettingsContractsModule
بنفس نمط Translations، ولا تعِد بناء module Ramsha أو adapters طويلة بلا حاجة.
موارد Shared/Resources/AppResource.cs وShared/Resources/App/{ar,en}.json للمشترك فقط. موارد موديول
Settings توضع في Settings.Contracts بحسب نمط Translations.Contracts، مع تمديد AppResource عند الحاجة؛
لا تنشئ Settings.Shared assembly أو Localization folder موازياً. أعد استخدام الترجمات الموجودة.
الأسماء والمصادر مفاتيح ثابتة لا تُترجم. لا تغيّر مسارات configuration/localization canonical.

لا تعدل أو تكرر migrations framework. نفّذ سياسة مشروع ERP إذا ظهرت حاجة حقيقية لتخزين خاص به؛
قيم الإعدادات ذاتها يجب أن تستخدم نفس Setting store الحالي. لا تضف bulk save أو dynamic definition
جداول أو user-scoped-company providers من غير طلب. سلّم ملخص الموديول والنطاقات وترتيب القراءة
وتفويض الأهداف والواجهات، وأي قيود باقية بوضوح.
