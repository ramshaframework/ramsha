# Prompt للـERP agent: موديول إعدادات مستقل وواجهات متعددة النطاقات

نفّذ تكامل SettingsManagement داخل ERP كموديول مستقل وفق تنظيم المشروع، مع صفحة إدارة من الـnav.
أعد استخدام Ramsha.SettingsManagement وعقوده وتخزينه، ولا تبنِ جدول قيم أو كتالوج موازياً. افحص
الموديولات الحالية وCurrentCompany/CurrentBranch والمصادقة وعزل البيانات وdesign system قبل العمل.
هذا prompt تكامل، لا يتضمن كود ERP جاهزاً ولا يطلب نقل مفهوم الشركات والفروع إلى framework.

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

## UI/UX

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
