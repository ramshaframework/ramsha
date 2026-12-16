# تحديث ERP بعد نقل تكامل إعدادات Organization إلى رمشة

أنت تعمل داخل مستودع ERP. مكتبات Ramsha المحدثة موفّرة من المالك عبر Local Folder/الربط المحلي المعتمد؛ استخدمها مباشرة، ولا تعِد تنفيذ الكود المنقول إلى framework أو تطلب من المالك التحقق من توفر المكتبات. المطلوب تحديث تكامل الإعدادات والمراجع والواجهة، مع الحفاظ على بيانات ERP وتخصيصاته.

## ما تغيّر في Ramsha

### 1. جسر الإعدادات

أضيفت المكتبة الاختيارية `Ramsha.Organization.Settings` تحت مجلد Organization. تفعيلها عبر `OrganizationSettingsModule` أو `AddOrganizationSettings()`، وليس الاثنين معًا.

تملك الآن:
- `CompanySettingValueResolver` و`BranchSettingValueResolver` لقراءة القيم من `ICurrentOrganization` الموثوق.
- `CompanySettingManagerResolver` و`BranchSettingManagerResolver` لإدارة هدف صريح مستقل عن الشركة المختارة حاليًا.
- `OrganizationSettingManagementAuthorizer`، مع التحقق من هوية الممثل والوصول التنظيمي والشركة/الفرع الفعليين والصلاحية المطلوبة.
- اكتشاف أهداف Company/Branch وبناء مفاتيحها في الخادم.
- التسجيل التلقائي للـresolvers وترتيبها وتكامل التفويض؛ لا يحتاج ERP إلى إعادة تسجيل أي منها.

الأسماء ومساعد المفاتيح موجودة في `Ramsha.Organization.Shared`:

```csharp
OrganizationSettingProviderNames.Company
OrganizationSettingProviderNames.Branch
OrganizationSettingProviderKeys.BuildCompanyKey(companyId)
OrganizationSettingProviderKeys.BuildBranchKey(companyId, branchId)
OrganizationSettingProviderKeys.NormalizeCompanyKey(key)
OrganizationSettingProviderKeys.NormalizeBranchKey(key)
OrganizationSettingProviderKeys.ParseCompanyKey(key)
OrganizationSettingProviderKeys.ParseBranchKey(key) // يرجع (CompanyId, BranchId)
```

لا توجد دوال `TryParseCompanyKey`/`TryParseBranchKey` في هذا المساعد؛ دوال Parse ترفض المفتاح غير الصالح بخطأ validation. لا تفترض تطابق API المساعد القديم حرفيًا.

أسماء المصادر بقيت `Company` و`Branch`، و`C` بقي للـConfiguration. ترتيب runtime الافتراضي:

```text
U → Branch → Company → G → C → M
```

وترتيب management: `U → Branch → Company → G`. قائمة `Providers` في تعريف الإعداد ترشح المصادر ولا تعيد ترتيبها. إعدادات الأعمال التي يجب ألا يتجاوزها المستخدم تستبعد U صراحة، مثل `["Branch", "Company", "G", "C", "M"]`؛ والتفضيلات الشخصية يمكن أن تبقى `["U", "G", "C", "M"]`.

غياب الفرع يسمح بالرجوع إلى Company؛ وغياب Company يتجاوز المصدرين. false و0 والنص الفارغ قيم موجودة وليست غيابًا. حذف override يعيد runtime إلى المصدر التالي ولا يحذف تخصيصات نطاق آخر. إدارة الهدف/المحرر تعرض القيمة الخاصة بالهدف وحالة override، لا قيمة runtime الموروثة. لا يوجد UserCompany/UserBranch أو R كمصدر قيم إعدادات.

### 2. التفويض النهائي المعتمد

التكامل يحافظ على حدود U الآمنة الموجودة في ERP، مع فصل عمليات الإدارة:

- **U:** للمستخدم نفسه فقط، مهما كانت صلاحيات المدير. ممنوع إدارة U لمستخدم آخر حتى مع ManageGlobal. الوصول دائمًا `IsPrivileged=false`؛ وعند فحص إعداد بعينه يجب أن يكون `IsUserEditable=true` وغير سري. نجاح صلاحيات Settings العامة لا يتجاوز هذه القيود. اكتشاف U متاح للمستخدم المصادق عليه بصفة غير privileged.
- **G:** يتطلب `settings:manageGlobal` كمنحة U مباشرة للممثل. الدور العام R أو صلاحية scoped لا يعوضانها.
- **Company:** الشركة نشطة والممثل لديه وصول تنظيمي للشركة، بما في ذلك company membership ذات selected branches وفق النموذج السابق، ثم صلاحية العملية في سياق الشركة الفعلية. الوصول التنظيمي وحده ليس صلاحية إدارة.
- **Branch:** الشركة والفرع نشطان والفرع تابع للشركة والممثل لديه وصول إلى الفرع، ثم صلاحية العملية في سياقه الفعلي.
- صاحب `settings:manageGlobal` يستطيع إدارة G وكل عمليات إعدادات Company/Branch التي لديه وصول تنظيمي إليها، لكنه لا يتجاوز الوصول التنظيمي أو نشاط النطاق أو قيود U الشخصية.
- Read يحتاج `settings`، وWrite يحتاج `settings:update`، وReset يحتاج `settings:reset`. لا تعِد صلاحية Manage موحّدة في ERP. للإبقاء على قدرة المدير القديمة على جميع العمليات يحتاج المنح الثلاثة في النطاق المناسب، ما لم يكن صاحب ManageGlobal.
- التعريفات الحالية للعمليات تحتفظ بـU/R ويضيف الجسر RC/RCB/UC/UCB. تعريف `settings:manageGlobal` هو U-only. هذه مصادر **صلاحيات الإدارة**، وليست مصادر قيم إعدادات.
- الفحص على الهدف الموجود في providerKey، وليس على headers الشركة/الفرع الحالية. سياق المنظمة المؤقت يُستعاد بعد الفحص. لا تجعل GlobalOrganizationAccess بحد ذاته إذن تعديل إعدادات.
- فحوص المصدر والهدف والإعداد والعملية تبقى داخل SettingsService لكل المسارات، لا في helper controller فقط. فحص الأسرار والتشفير والـmutation guards والتحقق والتزام المعاملة تبقى عند رمشة؛ لا تعرِض plaintext الأسرار.
- اكتشاف Company/Branch يخفي المصدر إذا لا يوجد هدف متاح مع صلاحية Read، حتى لو كان المستخدم مديرًا عامًا بلا أي هدف متاح. النطاق غير النشط/غير المسموح قد يرجع Forbidden بدل NotFound القديم؛ لا تعتمد الواجهة على رسالة الخطأ القديمة أو على status واحد لكلا الحالتين.

الهوية التنظيمية في هذا الجسر Guid. لا توسّع هذه المهمة إلى تغيير نوع مفاتيح Identity/Organization أو آلية المصادقة.

### 3. اكتشاف الأهداف

أضيف endpoint عام داخل SettingsManagement، دون اعتماد HTTP على Organization:

```http
GET /api/settings/targets?providerName=Company&search=...
GET /api/settings/targets?providerName=Branch&parentProviderKey=<company.providerKey>&search=...
GET /api/settings/targets?providerName=Branch&operation=Write
```

`operation` اختياري: Read افتراضيًا، أو Write أو Reset. بدون parentProviderKey يمكن جلب الفروع المسموح بإدارتها عبر الشركات المتاحة؛ مدير فرع لا يحتاج صلاحية إدارة إعدادات الشركة ليجد فرعه.

النتيجة قائمة بالعقد:

```text
providerKey, displayName, secondary, companyId, branchId
```

أعد استعمال providerKey كما يرجع من الخادم، ولا تركّب مفاتيح الفروع في الواجهة. البحث على الاسم والكود. فلترة الأهداف تحترم وصول الممثل وصلاحية العملية. بقية `/api/settings` مثل providers/editor/groups والقراءة والحفظ وreset باقية؛ لا تستبدل عميل الإدارة كله ولا تنشئ APIs موازية. خارج HTTP توجد عقود `ISettingManagementTargetService` و`ISettingManagementTargetProvider` في `Ramsha.SettingsManagement.Contracts`. بدون الجسر يرجع اكتشاف الأهداف قائمة فارغة للمستخدم المصادق عليه.

### 4. إعادة تسمية جسر الصلاحيات

تغيّر package/assembly/namespace من `Ramsha.Permissions.Organization` إلى:

```text
Ramsha.Organization.Permissions
```

ومساره في سورس رمشة `src/modules/organization/Ramsha.Organization.Permissions`. لم تتغير أسماء `OrganizationPermissionsModule` أو `AddOrganizationPermissions()` ولا أسماء الصلاحيات أو مفاتيح المنح أو سلوك resolvers. لا توجد حزمة توافق أو namespace قديم يجب إبقاؤه.

## المطلوب تنفيذه في ERP

1. حدّث PackageReferences والـusing للمكتبة المعاد تسميتها، وأضف مرجع `Ramsha.Organization.Settings` في مشروع التكامل المناسب. حدّث ملف الربط المركزي `Ramsha.Local.targets` من النسخة التي تشمل الاسمين الجديدين إذا كان ERP يستخدم source integration. احتفظ بآلية التبديل المركزية وبـPackageReferences؛ لا تضف مشاريع Ramsha إلى solution الخاصة بـERP ولا تنشئ overrides منفصلة لكل csproj.
2. أبقِ `AppSettingsModule`، وأضف له `.DependsOn<OrganizationSettingsModule>()` مع `using Ramsha.Organization.Settings;`، أو استخدم builder extension مرة واحدة في موضع التركيب المناسب. احتفظ بتفعيل Organization وSettingsManagement الموجودين. جسر الإعدادات لا يثبت جذور persistence تلقائيًا، ولا يغني عن Organization.Permissions لتقييم الصلاحيات التنظيمية؛ احتفظ بتفعيله الموجود وتبعيات Permissions المعتادة.
3. احذف **كلاس `AppSettingManagementAuthorizer` وتسجيله المحلي بالكامل**؛ السلوك العام أصبح داخل رمشة، بما فيه حماية U الشخصية. احذف `RegisterAuthorizer` و`AddScoped<AppSettingManagementAuthorizer>` وReplace الخاص به. لا تسجل نسخة أخرى فوق الجسر.
4. احذف نسخ Company/Branch runtime/management resolvers من ERP وتسجيلها. احذف `RegisterResolvers` ودوال EnsureRuntimeResolverBefore/EnsureManagementResolverBefore/IndexOfAny والـoptions insertion المحلية. وجود النسختين يكرر أسماء providers ويكسر resolution.
5. استبدل AppSettingProviderNames/AppSettingProviderKeys بالمساعدات الجديدة وحدّث جميع الاستعمالات. **افحص مساعد المفاتيح القديم والصفوف الفعلية قبل حذفه**: مفتاح الشركة الجديد Guid بصيغة lowercase D، والفرع `companyGuid:branchGuid` بنفس الصيغة. إذا اختلفت الصيغة أو case المخزن، لا تفترض أن قبول Parse للصيغة القديمة يعني أن التخزين مطابق، ولا تغيّر المفاتيح أو الصفوف بصمت. وضّح التعارض واطلب قرار توافق/تحويل بيانات منفصل قبل rollout للجزء المتأثر؛ لا تُعد إنشاء overrides كحل.
6. حدّث عميل الواجهة من `/api/settingsTargets/companies` و`/api/settingsTargets/branches?companyId=...` إلى endpoint الأهداف العام أعلاه، ثم احذف `SettingsTargetsController` المحلي وDTO المحلي المكرر إن لم يبقَ له استعمال. استخدم `SettingTargetOptionDto` من Contracts عند الحاجة في backend. لا تستخدم Company target selection كشرط إجباري لمن لا يدير إلا فرعًا.
7. حدّث استعمالات AppSettingsPermissions وتعريفات/موارد الصلاحيات العامة المكررة إلى `SettingsManagementPermissions` من `Ramsha.SettingsManagement.Shared`: Default/Update/Reset/ManageGlobal. احتفظ فقط بصلاحيات ERP الإضافية الفعلية. عيّن grants القديمة للجديدة عمدًا، مع الحفاظ على scope: Manage القديم لا يعني تلقائيًا منحة G أو U عامة. لا تنسخ منح RC/RCB إلى R، ولا تمنح ManageGlobal آليًا، ولا تحذف منحًا/سجلات بلا موافقة. حدّث guards وتسميات الواجهة دون جعلها مصدر التفويض.
8. **أبقِ دون حذف:** AppSettingsContractsModule وتعريفات إعدادات ERP ومجموعاتها ومواردها وتخصيصاتها، AppSettingsDbContext والـschema والـconnection string، ConfigureCommonPersistenceModule وReplaceDbContext<ISettingsManagementDbContext>()، التشفير والبيانات المحفوظة. الموديول المحلي يصبح thin composition بدل إعادة تنفيذ الجسر. لا تنقل تعريفات ERP الخاصة إلى رمشة.
9. لا تولّد أو تطبق migrations لهذه المهمة، ولا تحذف migrations أو snapshots الخاصة بـSettings، ولا تغيّر قاعدة البيانات أو جداولها أو تشغّل تحويل بيانات تلقائيًا. نقل الجسر وإعادة تسمية مكتبة الصلاحيات لا يحتاجان تغيير schema.

## التحقق والتسليم

نفّذ build واختبارات التكامل المتاحة، واختبر: U للنفس فقط ولو كان الممثل مديرًا عامًا؛ رفض الأسرار وغير UserEditable في U؛ فصل Read/Write/Reset؛ منع G بلا منحة ManageGlobal U مباشرة؛ عدم كفاية عضوية Organization وحدها؛ منع هدف غير مسموح أو فرع يتبع شركة أخرى؛ اكتشاف أهداف مدير فرع فقط؛ تجاهل headers نطاق آخر عند إدارة هدف صريح؛ وعدم تكرار providers.

اختبر runtime بـfalse و0 وstring فارغ، وBranch override ثم reset إلى Company ثم G، وعدم مسح تخصيصات الفروع عند تعديل Company. تحقق من بقاء القيم الحالية بعد مطابقة صيغة المفاتيح، ومن عدم إرجاع الأسرار في الشبكة.

سلّم ملخص الملفات المحذوفة/المعدّلة، المراجع والتسجيلات المتبقية، أي تعارض في مفاتيح التخزين أو خطة grant mapping تحتاج اعتمادًا، ونتائج البناء والاختبارات الفعلية. لا تدّع نجاح اختبار لم يُشغّل. اختبارات Ramsha المكتوبة لهذه الإضافة لم تُنفذ في بيئة تطويرها لغياب .NET SDK؛ هذا ليس بديلًا عن التحقق داخل ERP.
