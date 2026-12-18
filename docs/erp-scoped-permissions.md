# Prompt شامل للـERP agent: صفحة إدارة الصلاحيات والأدوار المقيّدة بالنطاق

انسخ التعليمات التالية إلى الـagent الذي يعمل داخل مستودع الـERP. المطلوب تنفيذ التكامل والواجهات
هناك باستخدام وحدات Ramsha الجاهزة. لا تنسخ خدمات الصلاحيات أو علاقات الوصول إلى ERP.
راجع أولًا [التكامل الحالي](permissions-workspace.md) و[تقسيم صلاحيات الأدوار](scoped-role-access.md)؛
هما المرجع الحالي لتوزيع المسؤوليات والترحيل. لا توجد هنا implementation snippets للـERP.

---

أنت تعمل على ERP مبني على Ramsha. أريد تطوير تجربة إدارة الصلاحيات إلى صفحة مركزية مستقلة من
الـnavigation، مع الحفاظ على نقاط الدخول الحالية من المستخدمين والأدوار، وتفعيل scoped user roles
وصلاحيات الشركة والفرع. نفّذ تكاملاً فعلياً وواجهة احترافية ومرنة، لا صفحة mock ولا نظام صلاحيات موازياً.

## 1. الوضع الحالي الذي يجب الحفاظ عليه

- في قائمة Users، إجراء «الصلاحيات» يفتح حالياً dialog مجمّعاً حسب مجموعات الصلاحيات، ويعدل منح
  المستخدم المباشرة باستخدام ProviderName=U وProviderKey=UserId.
- في قائمة Roles، الإجراء نفسه يفتح dialog لصلاحيات الدور باستخدام ProviderName=R
  وProviderKey=RoleName. المفتاح الحالي هو اسم الدور بالفعل، وليس RoleId.
- يوجد منطق حالي لإظهار/إخفاء الصفحات أو التنقل بحسب صلاحيات المستخدم. طريقة تنفيذه غير محسومة
  لدينا؛ افحصها فعلياً، ولا تفترض أنها صحيحة أو أنها تعمل بتحديث لحظي آمن.
- توجد CurrentCompany وCurrentBranch. شركة بدون فرع تعني نطاق جميع فروع تلك الشركة، وليس شركة
  مجهولة أو فرعاً افتراضياً.

ابدأ بتتبّع التدفق الموجود: صفحات Users/Roles، dialogs، API clients، permission hooks/store، route
وnav guards، endpoint الذي يفحص الصلاحيات، auth/session، اختيار النطاق، وإسنادات الأدوار. أعد استخدام
ما يصلح، واستبدل التكرار بالصفحة المشتركة. لا تفترض إطار frontend جديداً أو تغيّر نظام التصميم.

## 2. كيف تعمل الصلاحيات داخل Ramsha

هناك ثلاث طبقات مختلفة يجب ألا تخلطها:

1. تعريف الصلاحية: اسمها الثابت ومجموعتها والأبناء والعناوين والأوصاف والمصادر المسموحة.
2. المنح المباشر: سجل لصلاحية محددة مع ProviderName وProviderKey.
3. الصلاحية الفعالة: نتيجة تقييم جميع المصادر المطبقة على principal المستخدم وفي نطاق العملية.

### التعريفات والكتالوج

- IPermissionDefinitionProvider وIPermissionDefinitionContext: تعريف المجموعات والصلاحيات.
- PermissionGroupDefinition وPermissionDefinition: بيانات المجموعة والصلاحية؛ Children شجرة صريحة
  وProviders قائمة مصادر مسموحة. النقاط أو النقطتان في الاسم لا تنشئان علاقة أب/ابن.
- PermissionGroupBuilder وPermissionBuilder وChildPermissionBuilder: بناء التعريفات.
- IPermissionDefinitionStore وتنفيذه الافتراضي InMemoryPermissionDefinitionStore: يحتفظ بالكتالوج
  المكتشف من الكود. لا تخزن فيه صلاحيات مستخدم معين أو ترجمة خاصة بطلب واحد.
- IPermissionDefinitionManager وPermissionDefinitionManager: الوصول للكتالوج والمجموعات والتعريفات.
- DisplayName وDescription يقبلان نصاً عادياً أو LocalizableString عبر Localization.Abstractions.
  الترجمات تحل عند إنشاء DTO حسب لغة الطلب، وليس عند بناء الكتالوج المشترك.
- Providers فارغة تعني أن كل المصادر المسجلة مسموحة، لا «لا مصادر». تسجيل resolver جديد قد يجعله
  مطبقاً على التعريفات غير المقيدة. راجع التصنيف المقصود، ولا تغيّر هذه الدلالة.
- الأب لا يمنح أبناءه تلقائياً. اختيار مجموعة/شجرة في UI عملية جماعية صريحة، لا قاعدة وراثة أمنية.

### الفحص وقت التشغيل

- IPermissionChecker وPermissionChecker هما محرك فحص الصلاحية الفعالة.
- استخدم overload الذي يستقبل ClaimsPrincipal واسم الصلاحية. overload ذي اسم الصلاحية فقط
  غير منفذ حالياً داخل Framework؛ لا تبنِ التكامل على أنه يعمل.
- PermissionResolveContext يحمل PermissionDefinition وPrincipal؛ لا توجد فيه CompanyId أو BranchId
  جاهزة. تنفيذات ERP تقرأ النطاق الموثوق من خدمات ERP المرتبطة بالطلب.
- RamshaPermissionOptions.ValueResolvers يحدد أنواع resolvers الفعالة. تسجيل النوع في DI وحده لا
  يفعله؛ يجب أيضاً أن يكون في القائمة، بدون تكرار أسماء المصادر.
- PermissionProviderResolversManager يحل الأنواع المسجلة، ويرفض وجود resolverين بنفس ProviderName.
- PermissionChecker يتجاهل المصادر غير المسموحة في تعريف الصلاحية. إذا لم توجد الصلاحية أو معرف
  المستخدم المطلوب، تكون النتيجة false. Allow من مصدر يكفي إذا لم يعد أي مصدر آخر Deny.
- PermissionStatus هو None أو Allow أو Deny. None يعني أن المصدر لم يمنح، وليس منعاً صريحاً.
  Deny يتغلب على Allow. لا تعمل short-circuit عند أول Allow إذا كانت هناك مصادر Deny لاحقة.
- منظومة تخزين المنح الحالية قائمة على وجود السجل؛ لا تدعم تخزين negative grants. لا تحول إزالة
  grant إلى Deny ولا تصمم زر «منع صريح» يوهم بميزة غير موجودة.
- RamshaAuthorizationPolicyProvider يجد أولاً policies الصريحة، وإلا ينشئ policy لاسم صلاحية معرّفة.
  PermissionAuthorizationHandler يستدعي checker للمستخدم المصادق عليه. احمِ عمليات الخادم بهذه
  الآلية أو بالتحقق المكافئ، لا بإخفاء الصفحة أو الزر فقط.

### المصادر والتخزين

- IPermissionValueResolver وPermissionValueResolver هما عقد وأساس resolver.
- U: UserPermissionValueResolver، ويستخدم UserId كما في المنح الحالية.
- R: RolePermissionValueResolver، موجودة ومسجلة افتراضياً مع U.
- IRolePermissionKeyProvider هو نقطة تخصيص مفاتيح أدوار المستخدم الفعالة. التنفيذ الافتراضي
  ClaimsRolePermissionKeyProvider يستخدم قيم role claims من الهوية المصادق عليها؛ غالباً RoleName.
- IPermissionStore هو عقد lookup لمنح اسم صلاحية مع مصدر ومفتاح. مع Permissions module، التنفيذ
  PersistPermissionStore يقرأ IPermissionRepository. لا يوجد حالياً batch runtime API أو distributed
  permission cache أو real-time push تلقائي للصلاحيات داخل هذا المسار.
- Permission، IPermissionRepository وEFCorePermissionRepository تمثل المنح المخزنة. لا تنشئ جدول
  grants موازياً للـERP. GetAllAsync الإداري يجمع منح provider/key واحد باستعلام، لكنه ليس batch
  evaluation engine للصلاحيات الفعالة عبر جميع المصادر.

### الإدارة والحفظ

- IPermissionManager وPermissionManager واجهات خادم موثوق لقراءة وكتابة المنح؛ لا تعرضها مباشرة
  لعميل غير موثوق بدون تفويض إداري.
- IPermissionsService وPermissionsService طبقة التطبيق؛ تفوّض جميع نقاط الدخول قبل الوصول للبيانات،
  وتجهز التعريفات المترجمة والمصادر ومحرر المنح.
- عقود العرض: PermissionProviderDto وPermissionEditorDto وPermissionEditorGroupDto و
  PermissionEditorItemDto للمحرر، وPermissionDefinitionDto للكتالوج المسطح. UpdatePermissionsRequest
  وPermissionInput لعقد الحفظ، وPermissionInfo للمنح المباشرة القديمة. لا تعِد تعريف DTOs محلية
  متعارضة مع العقود أو تستنتج effective access من مجرد أسمائها.
- PermissionsController يعرض HTTP endpoints المحمية بالمصادقة.
- IPermissionManagementAuthorizer وPermissionManagementAuthorizer مسؤولان عن تفويض الإدارة.
- التنفيذ الموحّد PermissionManagementAuthorizer يفحص صلاحيات permissions وإدارة الهدف والنطاق
  وحدود التفويض. أزيل مسار claim الإداري القديم؛ يمكن استبدال/تزيين العقد لتفويض ERP.
- PermissionManagementResource يحمل Operation وProviderName وProviderKey وChanges المقترحة للكتابة.
  العمليات ReadCatalog وReadAssignments وUpdateAssignments. استخدمها لفحص الهدف وحدود التفويض،
  ولا تجعل كل authenticated user مدير صلاحيات.

## 3. حافظ على RoleName واستخدم علاقات الوصول الجاهزة

يبقى R عامًا ومفتاحه RoleName المطابق تمامًا، ولا تحوّله إلى RoleId. يستخدم التنقل والإسناد
RoleId مرجعًا ثابتًا، ويحل backend الاسم الموثوق والمفتاح الفعلي. لا توجد صيانة تلقائية لمنح
R/RC/RCB عند إعادة تسمية الدور أو حذفه، ولا حارس تلقائي للمنح اليتيمة عند إعادة استخدام اسمه.
راجع المنح واسحبها أو أعد منحها صراحة حسب سياسة التطبيق؛ إعادة استخدام الاسم قد تفعل منحًا قديمة.
يبقى تنظيف RoleCompanyAssignment وRoleBranchAssignment عند حذف الدور داخل Organization.Identity مستقلًا
عن منح الصلاحيات، ولا تنسخ هذا التنظيف داخل ERP.

استخدم RoleCompanyAssignment(UserId, RoleId, CompanyId) و
RoleBranchAssignment(UserId, RoleId, CompanyId, BranchId) من Organization، مع التفعيل والانتهاء.
هكذا يمكن إسناد نفس الدور لأحمد في شركة ألف ولسارة في فرع بشركة باء دون تداخل.
لا تنشئ OrganizationRoleAssignment قديمة أو جدول إسناد موازٍ. يحتفظ كل من الجدولين بالمستخدم.
خدمة/API إسناد الأدوار الموحدة تدير الجدولين حسب وجود BranchId.

## 4. فعّل المصادر النطاقية من وحدات الفريمورك

فعّل AddOrganizationPermissions أو DependsOn<OrganizationPermissionsModule> بدل إنشاء resolvers
داخل ERP. التكامل يعتمد على Contracts فقط ولا يفعّل Application؛ فعّل OrganizationModule وPermissionsModule
أو PermissionsApplicationModule وOrganizationApplicationModule والبنية التحتية المناسبة صراحة من موديولات التطبيق المالكة لها، ولا تعتمد على التكامل
لتسجيل DbContexts أو middleware. التكامل لا يفعّل Identity تلقائيًا؛ مع Identity المدمج فعّل IdentityModule و
OrganizationIdentityModule صراحة من موديولات التطبيق المالكة لهما، أو استخدم
AddIdentity().AddOrganizationIdentity().AddPermissions().AddOrganizationPermissions(). يبقى تنظيف روابط الأدوار
عند الحذف في OrganizationIdentityModule؛ لا تُسقط تفعيله إذا احتجت هذا التنظيف.
مع نظام مستخدمين بديل سجّل IUserFinder<Guid>/IRoleFinder<Guid> دون موديولات Identity.
اترك AppOrganizationDbContext مستقلًا ويستبدل IOrganizationDbContext بالطريقة المعتادة.

- U عامة للمستخدم، وR عامة لأدواره العادية عبر UserRole.
- UC للمستخدم في الشركة وفروعها، وUCB للمستخدم في فرع محدد.
- RC للدور المرتبط بالمستخدم عبر RoleCompanyAssignment في الشركة وفروعها.
- RCB للدور المرتبط بالمستخدم عبر RoleBranchAssignment في ذلك الفرع فقط.
- إسناد نطاقي لا يستهلك منح R ولا يتحول إلى UserRole عامة، وRC وRCB لا يستبدل أحدهما الآخر.
- لا تستبدل IRolePermissionKeyProvider لتنفيذ النطاق؛ يبقى مصدر الأدوار العامة فقط.
- مفاتيح RC/RCB يولدها backend من الاسم المطابق والنطاق، ولا يركبها frontend أو يحوّلها إلى RoleId.
- تحقق عضوية المستخدم وملكية الفرع وعزل البيانات مستقل عن منح الصلاحيات. منح عامة لا تفتح الشركات.
- عملية شركة بلا فرع تتطلب AllBranches؛ إسناد فرع لا يجيز عملية جميع الفروع.

إذا كانت قاعدة البيانات تحتوي OrganizationRoleAssignments أو منح R استُخدمت قديمًا للإسنادات
النطاقية، نفذ ترحيلًا مراجعًا في التطبيق كما في scoped-role-access.md. لا تنقل أو تنسخ المنح تلقائيًا،
ولا تولد أو تطبق migration غير مطلوبة. أبقِ منح U وR العامة الحالية بلا تغيير صامت.

### 4.1 حدود المشاريع والمسؤوليات المتفق عليها

- في ERP اجعل وحدتي التنظيم المملوكتين للتطبيق Organization وOrganization.Contracts؛ لا تنشئ
  OrganizationRoles أو وحدة Permissions Application ثانية أو integration project موازيًا.
  ضع Department وسلوك الأقسام الخاص بالـERP في وحدته، مع الاستفادة من Organization للنطاق المشترك.
- Permissions.Organization في الفريمورك يعتمد على Permissions.Contracts وOrganization.Contracts
  فقط، وليس Application. الـhost وموديولات التطبيق المالكة تختار Application/Persistence/API صراحة.
  يوجد PermissionsApplicationModule واحد؛ لا تعالج نقص التسجيل بإضافة اعتماد Application للتكامل.
- IScopedRoleAssignmentReader عقد محايد في Ramsha.Common.Domain؛ Organization يوفر التنفيذ المباشر.
  لا تنشئ عقدًا آخر أو adapter في ERP، ولا تنقله إلى Core.
- IScopedRoleAssignmentAuthorizer في Permissions.Contracts لتفويض الكتابة فقط؛ قراءات actor/capabilities/scope
  عبر IPermissionManagementAccess. لا تعِد DTOs مكررة أو read methods محذوفة إلى authorizer.
- AppOrganizationDbContext وAppIdentityDbContext وAppDbContext تبقى مستقلة؛ لا تجمعها لحل المعاملات
  أو مشاكل EF. التطبيق يملك migrations؛ لا تولد/تطبق migrations تلقائية ولا تكرر migration موجودة.

### 4.2 حذف الدور: معاملة فعلية واحدة، لا مجرد UoW مشتركة

تغيّر الفريمورك بحيث يستدعي Identity role manager واجهة IUnitOfWork.RequireAtomicTransaction عند
وجود deletion handlers. بذلك لا يُقبل حذف Identity role وتنظيف RoleCompanyAssignment وRoleBranchAssignment
بالتزامين مستقلين قد ينجح أحدهما ويفشل الآخر. لا تعِد تنفيذ التنظيف في ERP.

المطلوب منك في إعداد ERP:
- أبقِ DbContexts منفصلة، لكن اجعل Identity وOrganization للعملية في قاعدة علائقية واحدة واتصال
  DbConnection فعلي واحد ومعاملة DbTransaction فعلية واحدة. تشابه connection strings وحده غير كافٍ.
- راجع إعدادات provider وRamshaDbContextOptionsFactory؛ مسار Ramsha القياسي يمرر ExistingConnection
  إلى سياق لاحق عند الاشتراك في transaction API نفسها. استخدم إعداد provider الذي يحترمه؛ لا تنشئ
  اتصالًا جديدًا دائمًا داخل custom options factory، وراجع اتساق connection strings الفعلية للسياقين.
- الحارس يفحص السياقات المسجلة والقادمة وقبل save/commit. قواعد بيانات أو اتصالات أو معاملات
  مستقلة للعملية غير مدعومة وستُرفض؛ هذه ليست distributed transaction ولا two-phase commit.
  إذا كان ERP يستخدم قواعد مستقلة فاذكر العائق بوضوح، ولا تتحايل بتعطيل الحارس أو حذف الدور أولًا.
- إن وُجدت UoW transactional خارجية فالعملية تنضم إليها؛ نجاح child Complete ليس commit.
  callbacks لا تعمل إلا بعد نجاح commit الأب، ولا تعمل عند rollback أو فشل الالتزام.
- تنظيف assignment لا يعني تنظيف منح R/RC/RCB: قرار إبقاء المنح وعدم إعادة منحها أو ترحيلها
  تلقائيًا عند rename/delete ما زال قائمًا. راجع التعامل الإداري مع الأسماء المعاد استخدامها.

### 4.3 تغيّر الوصول: إبطال كاش الطلب بعد commit

أضاف الفريمورك IOrganizationChangeHandler محايدًا في Common.Domain. خدمات Organization ومسار
GlobalOrganizationAccessSeeder يستدعيانه بعد commit الفعلي؛ التنفيذ المسجّل من Permissions.Organization
يمسح IPermissionEvaluationCacheInvalidator وIPermissionBatchPreloader في DI scope المستدعي.
يشمل ذلك تغيير وصول الشركة، اختيار الفروع/AllBranches، الوصول العام، وتغييرات الكيانات التنظيمية
والإسنادات المارة بخدمات Organization. Organization لا يعتمد على Permissions لتنفيذ ذلك.

- استخدم خدمات Organization العامة بدل الكتابة المباشرة في جداول الوصول من ERP؛ الكتابة المباشرة
  وSQL الخارجية لا تشغّل هذا المسار تلقائيًا. ابحث عن مسارات ERP القديمة وانقلها إلى الخدمات.
- بعد نجاح commit، فحص لاحق في نفس DI scope يعيد قراءة الوصول بدل استخدام Allow مخزّن قبل السحب.
  لا تضف Clear عشوائيًا قبل commit ولا تبطل الكاش عند rollback؛ child Complete وحده لا يكفي.
- هذا ضمان لكاش الفريمورك scoped، وليس broadcast للجلسات الأخرى ولا إبطالًا تلقائيًا لكاش ERP
  أو frontend. نفّذ تحديث snapshot/navigation بعد نجاح الحفظ حسب القسم 8، ولا تعتبر الواجهة مصدر تفويض.
- لا تسجّل خدمات تقييم الصلاحيات أو هذا handler كـsingleton، ولا تحل الكاش من scope جديد داخل
  callback: المطلوب إبطال كاش المستدعي نفسه. للمهام الخلفية أنشئ DI scope طبيعيًا.

### 4.4 تحديث Identity: أدوار افتراضية وأدوار النظام

راجع [تحديث Identity](identity-role-management.md) وطبّق الآتي في ERP:
- استبدل IsBase بـIsDefault في DTOs/clients والواجهة، وIsBaseRole بـIsDefaultRole في permission
  targets. الاسم الجديد يعني إسنادًا افتراضيًا للمستخدمين الجدد، لا دورًا إداريًا أو وراثة صلاحيات.
- اعرض IsSystem كحالة ملكية للنظام. عطّل حذف/إعادة تسمية الدور النظامي في UI، مع بقاء حماية الخادم
  هي المرجع. لا تمنع تعديل permission grants لمجرد IsSystem؛ اعتمد التفويض وCanUpdate.
- لا ترسل IsSystem من create/update؛ الدور النظامي يحدده trusted bootstrap عبر MarkAsSystem.
  IsDefault قابل للتغيير مستقلًا، ولا يضيف/يسحب عضويات المستخدمين الحاليين بأثر رجعي.
- في migration التطبيق المراجعة احتفظ ببيانات IsBase عند rename إلى IsDefault وأضف IsSystem=false؛
  لا تعتبر جميع الأدوار القديمة أو الافتراضية نظامية، ولا تولّد/تطبّق migration تلقائية أو مكررة.
- GET /api/roles وGetList() لا يحتاجان id. تحديث الدور يقبل isDefault الاختيارية؛ حذفها من الطلب
  يحافظ على القيمة. حدّث custom facades إن كانت تعيد تعريف العقد.
- كلمات المرور وتعيين email/username/lockout تُرسل في JSON body حسب الدليل، وليس query string.
  استخدم lockoutEnabled/lockoutEnd/accessFailedCount في عرض المستخدم بدل افتراض حالته.
- امنح صلاحيات IdentityPermissions المناسبة لكل عملية من خلال نظام المنح؛ لا تستخدم سياسة Identity الإدارية القديمة.
  controllers الإدارة ترفض الوصول افتراضيًا حتى تُضبط السياسة؛ لا تكتفِ RequireAuthenticatedUser.
  هذه endpoints إدارية لأهداف تعسفية، وليست self-service للمستخدم العادي.

### 4.5 موارد الترجمة الجديدة في الفريمورك

راجع [دليل موارد الوحدات](builtin-module-localization.md) المستند إلى نمط الـPDF المرفق.
كل وحدة Identity/Translations/Organization/Permissions/SettingsManagement تملك في Shared:
- Ramsha…Resource يمتد من RamshaResource عبر Extend ويبقى server-only.
- Ramsha…UiResource مستقل بلا آباء ومصنف ExposeToClient.

فعّل AppIdentityResource بامتداد RamshaIdentityResource وAppIdentityUiResource بامتداد
RamshaIdentityUiResource، وكرر النمط للوحدات الأخرى. سجّل ExposeToClient للـApp…Ui عند مالكه؛
التصنيف لا يُورّث تلقائيًا. الموارد وJSON والتسجيلات تكون في Shared، وContracts تعتمد عليها؛
استخدم namespace Ramsha.…Shared لموارد الفريمورك. لا تجعل UI يرث المورد الخلفي أو AppResource الخلفي. استخدم أسماء
موارد فريدة وEmbeddedResource prefixes المطابقة لمشروعك. أضف مفاتيح ERP فقط أو overrides
مقصودة، ولا تنسخ كتالوج الفريمورك كاملًا ولا تنقل مفردات Department/dashboard إلى Ramsha.
موارد IdentitySettings/Organization/PermissionsUi السابقة للفريمورك استُبدلت بالأسماء المذكورة
في الدليل؛ راجع الموارد والـallowlist وترجمات قاعدة البيانات دون تغيير موارد ERP المتشابهة عشوائيًا.

## 5. صفحة مستقلة من الـnavigation مع الحفاظ على الإجراءات الحالية

أنشئ وجهة واحدة لإدارة الصلاحيات ضمن قسم الإدارة/الأمان في الـnav وفق تنظيم التطبيق. لا تترك
منطقي dialogs مستقلين يتطوران بعيداً عن الصفحة الجديدة.

نقاط الدخول:
1. من nav: افتح الصفحة مع اختيار المصدر والهدف، أو استعد اختياراً آمناً وفق conventions المشروع.
2. Users ← إجراءات المستخدم ← الصلاحيات: انتقل إلى الصفحة نفسها مع U والمستخدم المحدد مسبقاً.
3. Roles ← إجراءات الدور ← الصلاحيات: انتقل إلى الصفحة نفسها مع R والدور المحدد مسبقاً، مع بقاء
   المفتاح المستخدم للحفظ RoleName الحالي.

أبقِ أسماء الإجراءات ووجودها عندما يكون المستخدم مخولاً بها؛ غيّر الوجهة من dialog إلى الصفحة.
مرّر هوية الهدف في URL/route state بأسلوب المشروع، ويفضل RoleId المستقر للتنقل ثم حل RoleName
الموثوق في backend. تعامل مع refresh وdeep links وback/forward، وقدّم رجوعاً مناسباً إلى القائمة
الأصلية. لا تعتمد على object عابر فقط يضيع عند تحديث الصفحة. لا تعتبر بيانات URL مصدراً موثوقاً
للتفويض أو لاسم المستخدم/الدور. لا تستخدم return URL خارجي أو مفتوحاً لإعادة توجيه غير آمنة.

افصل حالة «الهدف الذي أدير منحَه» عن «نطاق عملي الحالي»؛ قد يدير مسؤول هدفاً مصرحاً في شركة أخرى.
تحقق من حقه في إدارة الهدف دون تبديل CurrentCompany العام أو سياق الجلسة لمجرد تغيير فلاتر المحرر.
إذا كان ERP يقصر الإدارة على النطاق الحالي فاجعل ذلك قيداً صريحاً على الخادم والواجهة.

## 6. UI وUX المطلوبان

صمّم تجربة أنيقة قابلة للتوسع باستخدام design system الموجود، لا مجموعة حقول raw IDs:

- عنوان الصفحة وbreadcrumbs، ونوع المصدر، واسم الهدف وصورته/رمزه، وملخص نطاق واضح دائماً.
- اعرض U وR وUC وUCB المتاحة فعلياً من backend، مع تسميات مفهومة: مستخدم عام، دور، مستخدم في
  شركة، مستخدم في فرع. افصل provider value الثابت عن النص المترجم، وادعم امتداد مصادر أخرى.
- selectors قابلة للبحث في المستخدمين والأدوار؛ شركة ثم فرع تابع لها عند الحاجة. أظهر «كل فروع
  الشركة» بوضوح، ولا تعرض branch selector لـR لتوهم أن تعديل grants الدور محلي لفرع.
- وضّح أن R تعدل تعريف صلاحيات الدور المشترك، بينما إسناد الدور للمستخدم في نطاق ما شاشة/عملية
  منفصلة. تغيير grants دور مشترك يؤثر في جميع إسناداته، ويتطلب صلاحية إدارة مناسبة لملكيته.
- تخطيط desktop مريح: مجموعات في جانب، وشجرة/قائمة الصلاحيات في المحتوى، وملخص للهدف والتغييرات.
  على الشاشات الصغيرة استخدم تنقلاً مناسباً دون أعمدة مزدحمة أو قص محتوى.
- دعم العربية والإنجليزية وRTL/LTR، وأوصاف مساعدة، وتباين واضح، وتسميات accessible، واستخدام
  لوحة المفاتيح وإدارة focus وحالات تحديد جزئي. لا تعتمد على اللون وحده.
- بحث محلي سريع في الاسم والعنوان والوصف والمجموعات، مع إبقاء الآباء للسياق عند تطابق الأبناء.
- فلاتر للممنوح مباشرة وغير الممنوح وغير المسموح بالمصدر والتغييرات غير المحفوظة، مع عدادات دقيقة.
- checkbox الأب نفسه منفصل عن أمر «تحديد الأبناء/المجموعة». اشرح نطاق الاختيار الجماعي: كل المجموعة
  أم النتائج المفلترة، ولا تعدل صلاحيات مخفية أو غير مؤهلة دون أمر صريح.
- isAllowed=false يمنع الإضافة، لكنه لا يمنع سحب grant قديم موجود. أبقِ الشجرة مفهومة عند اختلاف
  eligibility بين الأب والأبناء.
- حفظ وإلغاء ثابتان وسهلان، وعدد التغييرات، ومراجعة موجزة لما سيمنح وما سيسحب قبل العمليات الواسعة
  أو U العامة الحساسة، دون dialog تأكيد مزعج لكل checkbox.
- dirty-state guard عند تبديل المصدر/الهدف/النطاق أو مغادرة الصفحة، مع خيارات حفظ/تجاهل/بقاء واضحة.
- حالات initial/loading/skeleton/empty/no-results/401/403/error/retry/success، وعدم ترك checkboxes
  على بيانات الهدف السابق أثناء التحميل أو الفشل. منع الحفظ المكرر وحفظ الحالة عند خطأ قابل للتصحيح.
- ألغِ الطلبات القديمة أو تجاهل استجابتها إذا تغير الهدف أو النطاق، ولا تسمح لطلب حفظ على هدف أن
  يحدّث واجهة هدف آخر. بعد الحفظ أعد تحميل الحقيقة من الخادم، ولا تمسح تغييرات أحدث بالخطأ.
- لا تسمّ عدم وجود المنحة «منعاً صريحاً». الصفحة الافتراضية لإدارة المنح المباشرة، لا الحقيقة النهائية
  لوصول المستخدم. إلغاء U مثلاً قد يترك الوصول من R أو UC أو UCB.

يمكن إضافة تبويب منفصل «الأدوار والنطاقات» لإسنادات الأدوار، أو ربطه بشاشة المستخدم الحالية إذا كانت
مناسبة، بشرط الاتساق والفصل الواضح بين منح صلاحيات الدور وإسناده للمستخدم.

## 7. عقود HTTP الجاهزة التي يجب استخدامها

كل المسارات التالية إدارية ومحمية؛ لا تستخدمها endpoint عاماً لإظهار/إخفاء nav:

| المسار | الاستخدام |
| --- | --- |
| GET /api/permissions/providers | name وpermissionCount للمصادر المسجلة؛ العدد أهلية تعريفات لا عدد منح الهدف |
| GET /api/permissions/editor?providerName=...&providerKey=... | محرر مجمّع وشجري لمنح هدف واحد |
| GET /api/permissions/definitions | التعريفات المسطحة المتوافقة مع السابق، مع providers والترجمات |
| GET /api/permissions?providerName=...&providerKey=... | المنح المباشرة باستخدام name وisAssigned |
| PUT /api/permissions | تغييرات الهدف فقط عبر providerName وproviderKey وpermissions من name وisEnabled |
| POST /api/permissions/{permissionName} وDELETE للمسار نفسه | منح/سحب فردي، مع التحقق نفسه الخاص بالكاتب الجماعي |

editor يرجع providerName وproviderKey وgroups. المجموعة name وdisplayName وdescription وpermissions.
العقدة name وdisplayName وdescription وisGranted وisAllowed وchildren. النصوص مترجمة بلغة الطلب.
التعريفات غير المسموحة بالمصدر تبقى ظاهرة لمعالجة منح قديمة؛ لا تعتبر وجودها إذناً بمنحها.

PUT يحدّث الأسماء المرسلة فقط. isEnabled=false يحذف المنحة المباشرة، وما لم يرسل لا يتغير.
الحد 1–1000 تغيير؛ كل طلب معاملة ذرية، لكن عدة طلبات ليست معاملة واحدة. لا تعمل استبدالاً شاملاً
أو حذفاً لكل grants الهدف لأن المستخدم حفظ نتائج بحث جزئية. لا تفترض concurrency token موجودة؛
إذا كانت إدارة التعديلات المتزامنة مطلوبة فأضف حلاً موثوقاً في ERP، وإلا وضّح سياسة التعديل الحالية.

يمكن إضافة ERP endpoint لحل target selectors والمفاتيح المركبة مع التحقق من الملكية والتفويض.
لا تكرر خدمات framework، ولا تترك المسارات الأصلية مكشوفة كطريق لتجاوز الـwrapper المحمي.

## 8. صلاحيات العرض والأداء والتحديث: لا تنفذ طلباً لكل زر

افحص مسار permission checks الحالي قبل تغييره، ثم اجعله واضحاً ومركزياً:

- frontend يستخدم permission state موحداً للمستخدم الحالي والنطاق الحالي. nav وroute guards والأزرار
  تقرأ منه محلياً، لا تنفذ HTTP check من كل render أو لكل صفحة/زر بشكل منفصل.
- افصل bootstrap/effective permissions للمستخدم الحالي عن صفحة إدارة grants لهدف اختاره المدير.
  لا تجعل اختيار مستخدم آخر في المحرر يغير صلاحيات جلسة المدير أو nav الخاص به.
- أعد استخدام endpoint المناسب الحالي إذا كان صحيحاً. إن لم يوجد، أضف endpoint مصادقاً عليه داخل
  ERP يعيد snapshot الصلاحيات الفعالة اللازمة للواجهة للمستخدم الحالي ونطاقه المتحقق منه فقط.
- لا تفترض وجود /api/permissions/effective داخل Ramsha؛ لا يوجد عقد جاهز بهذا الاسم. كذلك
  /api/configuration لا يحتوي افتراضياً على permission snapshot؛ هو قابل للتمديد بمساهمين، لكن
  لا تغيّر canonical configuration/localization routes أو تجعل bootstrap العام يتطلب إدارة permissions.
- استخدم قائمة صريحة من أسماء صلاحيات الواجهة/الموديولات اللازمة، وليس كل تفاصيل grants والهدف
  أو مفاتيح providers. أي lookup arbitrary target/admin effective preview يحتاج endpoint وتفويضاً منفصلين.
- حتى مع HTTP request واحد، لا تخفِ N×roles استعلام قاعدة بيانات خلفه. PersistPermissionStore الحالي
  يفحص grant منفرداً؛ حسّن التكامل داخل ERP عبر تحميل grants اللازمة لكل provider/key على دفعات
  ضمن النطاق، أو store decorator مناسب مع memoization مرتبطة بالطلب، مع الحفاظ على semantics.
- اجلب الأدوار الفعالة مرة للطلب/النطاق، وأعد استخدام النتيجة. لا تنفذ استعلام العضوية لكل permission.
- لا تشغّل عمليات EF بالتوازي على DbContext مشترك. اجعل التجميع مقصوداً وأمان النطاق قابلاً للتدقيق،
  ولا تستنتج من تحسين GetAllAsync الإداري أن checker أصبح batch تلقائياً.
- امنع cache stampedes والطلبات المتكررة في frontend، واستعمل إمكانات إدارة server-state الموجودة.
- مفتاح حالة العرض/الكاش يشمل session/user والشركة والفرع، مع null صريح لنطاق الشركة، وأي policy
  version أو grant revision يعتمد عليها التصميم. لا تستخدم مفتاحاً عاماً لكل المستخدمين أو الفروع.
- عند login/logout أو تبديل المستخدم/الشركة/الفرع، ألغِ الطلبات القديمة وصفّر أو علّق الصلاحيات القديمة
  إلى أن تصل نتيجة النطاق الجديد. الحالة المجهولة/pending ليست Allow؛ استعمل loading بدلاً من flash
  لمحتوى إداري غير مصرح. لا تعِد استخدام snapshot من localStorage كمرجع تفويض موثوق.

تحديث الصلاحيات بعد الحفظ:
- حدّث editor بعد نجاح العملية، وأبطل snapshot الجلسة الحالية إذا تأثرت بمنح المستخدم أو أدواره.
- تغيير grants دور يؤثر على مستخدميه، وتغيير UC يؤثر على قرارات الشركة وفروعها، وتغيير membership
  يؤثر على الأدوار الفعالة. راعِ ذلك عند invalidation؛ لا تبطل بيانات نافذة المدير فقط.
- للتحديث في جلسات أخرى، استخدم آلية التطبيق الحالية إن وجدت. إذا كانت هناك حاجة فعلية، يمكن إرسال
  invalidation notification عبر قناة مصادق عليها ومقيدة بالمستلمين ثم إعادة جلب snapshot؛ لا تبث
  grants أو مفاتيح أهداف حساسة، ولا تجعل رسالة العميل تمنح صلاحية بذاتها.
- لا تسمِّ النظام real-time لمجرد أنه يخفي nav عند الحفظ. اشرح سياسة freshness بصدق: متى تتحدث
  الواجهة، وكيف ينعكس السحب على طلب الخادم التالي. لا تضف polling مستمراً بلا داعٍ.
- ابدأ بكاش مرتبط بالطلب. أي كاش عابر للطلبات/العقد يحتاج versioning/invalidation بعد commit، مع
  تغطية كل مسارات الكتابة وتغيير الأدوار والإسنادات، لا المسار الجديد فقط. TTL وحدها تعني نافذة تقادم
  وليست سحباً فورياً. لا تسمح لكاش عرض قديم بأن يصبح مرجع سماح لعملية حساسة في الخادم.

إخفاء nav والزر تحسين UX فقط. كل قراءة بيانات أو عملية تغيير يجب أن تفحص تفويض الخادم ونطاق
السجل الفعلي؛ الفشل أو 403 لا يتحول إلى Allow. حتى مع تحديث الواجهة فوراً، طلب سبق تفويضه ليس
قابلاً للإلغاء بأثر رجعي تلقائياً، وأي ضمان أقوى للعمليات الحساسة يحتاج تصميمها صراحة.

## 9. تفويض الإدارة ومنع التصعيد

اربط سياسة إدارة الصلاحيات بصلاحيات الإدارة الفعلية في ERP، لا بكون المستخدم logged-in أو يعرف
userId/roleName. استخدم resource-aware authorization أو IPermissionManagementAuthorizer لفحص:

- هوية الهدف وصحة وجوده وعدم تعطيله، وملكية الدور والشركة والفرع.
- حق المدير في قراءة/تعديل grants لذلك الهدف والمصدر.
- قائمة Changes نفسها وحدود ما يحق له تفويضه، ومنع self-escalation وتعديل عضوية أو دور للالتفاف
  على تلك الحدود. لا تجعل claim الإدارة قابلة للتغيير الذاتي.
- الدور المشترك بين شركات يحتاج تفويضاً عاماً مناسباً لتعديل grants؛ فلتر شركة في الشاشة لا يغير
  نطاق أثر تعديل R. الأدوار المملوكة للشركة تحتاج تحقق ملكية واضحاً.
- جميع endpoints الأصلية والإضافية، لا frontend ولا wrapper الجديد وحده. لا تعتمد على permission
  snapshot للمدير الذي يعرض الواجهة بدلاً من تفويض الهدف والتغييرات على الخادم.

استفد من نظام auditing الحالي لتسجيل المنح والسحب وإسنادات الأدوار وتغيير نطاقها، مع المنفذ والهدف
والنطاق والتغييرات والنتيجة. سجّل النجاح بعد نجاح الحفظ، ولا تعتبر محاولة فاشلة تغييراً مطبقاً.

## 10. الترجمة والتنظيم والتسليم

التزم ببنية المشروع الحالية. موارد التطبيق المشتركة في Shared/Resources/AppResource.cs و
Shared/Resources/App/{ar,en}.json، وShared الجذري للمشترك فقط؛ موارد Module.Shared تمدد AppResource
عند الحاجة. لا تضف Localization folder موازياً أو تكرر التكامل. استخدم أسماء الصلاحيات الثابتة
كمفاتيح للتعامل البرمجي، لا العناوين المترجمة. احتفظ بالعناوين والأوصاف كبيانات عرض.

هذه ليست قائمة موديولات حصرية؛ افحص ما لدى ERP وأعد استخدامه. لا تكرر إعدادات framework أو تبني
Permissions module آخر. لا تعدّل جداول framework ولا تولّد migrations مكررة؛ التزم بسياسة المشروع
للتغييرات الضرورية في إسنادات ERP. المطلوب تنفيذ حقيقي من nav إلى حفظ grants وفحص الوصول.

في التسليم اشرح بإيجاز: مسار الصفحة ونقاط الدخول من Users/Roles، مصدر الصلاحيات الفعالة للواجهة،
كيفية الحفاظ على R/RoleName والمنح القديمة، منطق الشركة فقط مقابل الفرع، أمان تفويض الإدارة، وسياسة
الكاش والتحديث والسحب. ميّز بوضوح بين ما كان موجوداً وما عدلته، وأي حدود متبقية دون ادعاءات أداء
أو real-time أو تزامن غير منفذة.

### Built-in definition/message ownership

Import `Ramsha.Permissions.Shared` for `PermissionManagementPermissions` and
`Ramsha.Organization.Shared` for `OrganizationPermissions`. Definition providers belong to
the corresponding Contracts modules; no Application reference is required for definitions.
Shared owns the resource pairs, permission-name constants and bilingual message catalogs.
Domain/application errors carry owning-resource metadata and are translated at response
rendering, preserving machine codes and statuses. See
[built-in module localization](builtin-module-localization.md#actual-domainapplication-error-localization)
for host overrides, request validation and Identity field errors.
