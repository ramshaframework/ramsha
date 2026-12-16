# برومبت تنفيذي لوكيل ERP: اعتماد موديولات رمشة وتنظيف التكرار وتحديث الواجهة

انسخ النص التالي للـagent العامل على مستودع ERP، وأرفق معه ملف `Organization-Identity-Permissions-Code.pdf`.

---

أنت تعمل داخل مستودع **ERP**، وليس مستودع Ramsha framework. المطلوب تنفيذ refactor حقيقي للباك إند والواجهة، لا مجرد توصيات.

## 1. المرجع وحدود المهمة

المرفق `Organization-Identity-Permissions-Code.pdf` تصدير لكود ERP: 212 صفحة، 154 ملفًا؛ Organization سبعة مشاريع/86 ملفًا، Identity مشروعان/27 ملفًا، Permissions مشروعان/41 ملفًا. استعمله لفهم الوضع السابق، ثم افحص المستودع الفعلي قبل التعديل؛ قد توجد تغييرات أحدث أو integrations خارج الملفات المرفقة. التصدير لا يشمل كود الواجهة ولا كامل موديولي Translations وSettingsManagement، لذلك افحصها في ERP ولا تختلق تفاصيلها.

عقود رمشة المستهدفة في هذا الوصف مطابقة لفرع `arena/24a82074-ramsha` عند `249ef703cd559275da2b103e0fa3525faf68412a`، PR framework رقم 3. تأكد أن references/packages الفعلية في ERP تحتوي هذه التغييرات قبل استخدام الأنواع الجديدة؛ لا تفترض أن نسخة منشورة قديمة تتضمنها. إن لم تتوفر النسخة، وضّح العائق بدل إعادة نسخ خدمات رمشة داخل ERP.

**تعليمات إلزامية:**
- Organization داخل ERP يكون **مشروعين فقط**: `AppOrganization` و`AppOrganization.Contracts`، بنفس نمط Identity ذي الطبقتين. كلاس تفعيل كل مشروع: `AppOrganizationModule` و`AppOrganizationContractsModule`، وليس اسم كلاس يحتوي نقطة.
- موديول التطبيق يعتمد على `Ramsha.Organization` ويضيف **Department وخدمات ERP الحقيقية فقط**. لا تعِد تنفيذ الشركات والفروع والعضويات والأدوار والنطاقات والميدلوير.
- استخدم `AppOrganizationDbContext` بدل سياق Organization المحلي القديم، مع استبدال عقد `IOrganizationDbContext`.
- نظف موديول Permissions في ERP من الكود الذي أصبح داخل رمشة، وكذلك تبعياته القديمة في Identity وOrganization.
- عدّل الـUI والعملاء والـroutes والـDTOs والـguards والـresources لتتوافق مع العقود الجديدة.
- **احذف ملفات EF migrations الحالية، ملفات `.Designer.cs` التابعة لها وModelSnapshot، للموديولات Identity وOrganization وPermissions فقط. لا تولّد migrations جديدة ولا empty/baseline migrations، ولا تطبق migrations ولا تحذف/تعيد إنشاء قاعدة البيانات. المالك سيكتب migrations بنفسه.** ابحث أيضًا في مسارات المشاريع القديمة بعد نقلها. لا تحذف migrations موديولات أخرى. لا تضع أوامر migration تلقائية في startup/CI.
- حذف ملفات migrations ليس موافقة على فقد بيانات قاعدة قائمة. وثق تغييرات schema/data المطلوبة للمالك، دون تنفيذ SQL تحويل أو حذف بيانات.
- لا تعدّل framework لتعيد توافقًا مع ERP القديم، ولا تضف aliases أو نسخ endpoints قديمة بلا طلب.

## 2. البنية المستهدفة وملكية الكود

### Organization

```text
src/Modules/Organization/src/
  AppOrganization.Contracts/
    AppOrganizationContractsModule.cs
    Departments/ (DTOs + IDepartmentService + IDepartmentLookupService)
    Integrations/IDepartmentEmployeesProvider.cs
    Permissions/ (تعريفات Department فقط)
    Resources/ (AppOrganizationResource / AppOrganizationUiResource + ar/en)
  AppOrganization/
    AppOrganizationModule.cs
    Data/AppOrganizationDbContext.cs
    Models/Department.cs
    Services/DepartmentService.cs
    Services/DepartmentLookupService.cs
    Controllers/DepartmentsController.cs
    EventHandlers/ (ERP onboarding فقط إن كان مستخدمًا)
```

يمكن ترتيب المجلدات بما يتسق مع المشروع، لكن لا تنشئ مشاريع Domain/Application/Api/Persistence/Shared/AspNetCore إضافية لهذا الموديول. حدّث solution/references وbuild/scripts واستهلاك الموديولات الأخرى قبل إزالة المشاريع السبعة القديمة. Contracts لا يعتمد على implementation.

- `AppOrganizationContractsModule` يعتمد على `OrganizationContractsModule`، ويضيف عقود الأقسام وتعريفات صلاحياتها وموارد ERP. الاستفادة من Shared المدمج تكون عبر مراجع فعلية/transitive مناسبة، لا مشروع ERP ثالث.
- `AppOrganizationModule` يعتمد على Contracts الخاص به، و`OrganizationModule`، وموديول persistence المشترك للتطبيق حسب النمط الموجود.
- مع Identity المدمج ذي Guid IDs، فعّل أيضًا `OrganizationIdentityModule` في التركيب المناسب؛ هذا يضيف hook تنظيف إسنادات الأدوار عند حذف دور، وليس تفعيل Identity كله. أبقِ `AppIdentityModule` مسؤولًا عن تفعيل Identity واستبدال أنواعه وسياقه.
- تأكد من اكتشاف DepartmentsController وموارد JSON بالطريقة الحالية للتطبيق. لا تستبعد controllers رمشة ثم تعيد نسخها.
- المكوّن المحايد `ICurrentOrganization` وواجهات الملكية/النطاق تستخدم namespace `Ramsha.Common.Domain`، وبعض العقود موجودة في assembly `Ramsha.Core`. لا تحتفظ بنسخ ERP لها لمجرد تطابق الأسماء.

### AppOrganizationDbContext — مهم: ثمانية DbSets مدمجة، وليس سبعة

نفّذ `IOrganizationDbContext` على سياق التطبيق، مستخدمًا `DbContextBase<AppOrganizationDbContext>` الحالي إن كان متوافقًا، أو `RamshaEFDbContext<AppOrganizationDbContext>`، لا تشترط الوراثة من concrete `OrganizationDbContext`.

```csharp
[ConnectionString("Organization")]
public sealed class AppOrganizationDbContext(DbContextOptions<AppOrganizationDbContext> options)
    : DbContextBase<AppOrganizationDbContext>(options), IOrganizationDbContext
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<CompanyGroup> CompanyGroups => Set<CompanyGroup>();
    public DbSet<GlobalOrganizationAccess> GlobalOrganizationAccesses => Set<GlobalOrganizationAccess>();
    public DbSet<UserCompanyAccess> UserCompanyAccesses => Set<UserCompanyAccess>();
    public DbSet<UserBranchAccess> UserBranchAccesses => Set<UserBranchAccess>();
    public DbSet<RoleCompanyAssignment> RoleCompanyAssignments => Set<RoleCompanyAssignment>();
    public DbSet<RoleBranchAssignment> RoleBranchAssignments => Set<RoleBranchAssignment>();
    public DbSet<Department> Departments => Set<Department>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ConfigureOrganization();
        // Map Department: keep required lengths, indexes, parent relation, existing ERP schema.
        // Apply intentional app table/schema customizations after ConfigureOrganization.
        // Include all new types BEFORE base model-filter/convention processing.
        base.OnModelCreating(builder);
    }
}
```

`Company` و`Branch` وبقية الأنواع الثمانية تأتي من `Ramsha.Organization.Domain`، وعقد السياق/ConfigureOrganization من Persistence. لا تترك أنواعًا محلية بالاسم نفسه تجعل DbSet يستخدم entity الخطأ.

سجّل replacement **مرة واحدة** بعد تفعيل اعتماد رمشة، وبنفس helper الذي يستخدمه AppIdentityDbContext إن توفر:

```csharp
context.Services.ConfigureCommonPersistenceModule<AppOrganizationDbContext>(
    /* actual ERP schema */,
    dbContextBuilder: builder => builder.ReplaceDbContext<IOrganizationDbContext>());
```

أو إن لم يستخدم المشروع helper:

```csharp
context.Services.AddRamshaDbContext<AppOrganizationDbContext>(options =>
{
    options.AddDefaultRepositories(includeAllEntities: true);
    options.ReplaceDbContext<IOrganizationDbContext>();
});
```

لا تستخدم المثالين معًا. تأكد أن repositories المدمجة وDepartment تستخدم replacement الصحيح، لا سياقًا قديمًا آخر. لا تنقل Organization DbSets إلى AppIdentityDbContext أو AppDbContext العام. احتفظ بالسياقات الثلاثة المستقلة `AppIdentityDbContext` و`AppOrganizationDbContext` و`AppPermissionsDbContext`. حافظ على أسماء الجداول/schema حيث يلزم؛ سجل أي اختلاف للمالك المسؤول عن migrations.

### Department: احتفظ بسلوك ERP، لا تضفه إلى framework

الـPDF يعرّف Department كـ`AggregateRoot<Guid>, ICompanyOwned, IEntityCreation`، **ملكيته للشركة فقط**. لا تضف `IBranchOwned` أو BranchId من عندك.

احتفظ بالآتي وأصلح أي نقص واضح في تطبيقه:
- Id, CompanyId, Code, DisplayName, Description, ParentDepartmentId/ParentDepartment, ManagerId, IsActive وحقول الإنشاء الحالية.
- كود normalized بـTrim/ToUpperInvariant، uniqueness داخل الشركة، وأطوال/فهارس/mapping مناسبة.
- الأب من الشركة نفسها، ليس القسم نفسه ولا descendant له؛ تجنب الدورات. لا تسمح بتغيير CompanyId لتجاوز العزل.
- منع الحذف عند وجود أبناء أو موظفين؛ احتفظ بـ`IDepartmentEmployeesProvider` للتكامل مع HR، ولا تجعل Organization يعتمد على implementation الخاص بـHR.
- `IDepartmentLookupService` وDTOs المختصرة تبقى في Contracts وخدمتها في AppOrganization. Lookup يأخذ companyId لكنه لا يكتسب صلاحية بمجرد معرفة الرقم؛ احترم النطاق/تفويض المستدعي حتى في non-HTTP calls.
- أضف تعريفات Department فقط مثل `organization:departments` و`:create`, `:update`, `:delete`، بconstants تطبيقية مثل `AppOrganizationPermissions.Departments` لا نسخة ظل من `OrganizationPermissions` المدمجة. حافظ على الأسماء المخزنة الموجودة إذا كانت مطابقة، وراجع provider allowlists وفق العمل المطلوب.
- ضع `[OrganizationContext(OrganizationContextRequirement.Company)]` وتفويض العملية المناسب على endpoints. لا تعتمد على attribute على service إن لم يكن framework يطبق interception فعليًا؛ اختبر direct calls وضع checks تنفيذية حيث يلزم.
- افحص الـUoW: Update/SetActive/Delete يجب أن تُحفظ فعليًا وبمعاملة مناسبة؛ لا تكتفِ بتعديل tracked entity بلا Save/Complete.
- احتفظ بإعداد القسم الافتراضي أو handlers خاصة بـERP إن كانت مطلوبة بعد إنشاء شركة، لكن استهلك `CompanyCreatedIntegrationEvent(Guid CompanyId)` و`BranchCreatedIntegrationEvent(Guid CompanyId, Guid BranchId)` من Contracts رمشة بدل نسخ الأحداث والخدمات. لا تُعد سلوك seeding دائم يعيد صلاحيات مسحوبة.
- احذف demo entities/controllers والخدمات المساعدة التجريبية إذا لم يكن لها استخدام تطبيقي؛ افحص مراجعها أولًا، ولا تدمجها كجزء من API الإنتاج.

## 3. تنظيف Permissions داخل ERP: القديم → البديل

في الـPDF `AppPermissionsModule` كان يسجل تقريبًا النظام كله محليًا: revision store، request store/preloader، cache، UC/UCB، scoped role-key provider، ErpPermissionManagementAuthorizer، audited service، effective/target/audit/seeder. **أصبح هذا داخل رمشة**؛ أبقِ app composition/context/resources وpermissions/rules الخاصة بالتطبيق فقط.

| الكود السابق في ERP | المطلوب الآن |
|---|---|
| `PermissionWorkspaceController` | احذفه؛ استخدم `/api/permissions` و`/api/permissionAuditLogs` المدمجين، لا wrapper مكرر |
| `ErpPermissionManagementAuthorizer` وDTOs القدرات المحلية | استخدم `IPermissionManagementAuthorizer` لحراسة العملية/الهدف؛ `IPermissionManagementAccess` لقراءات المنفذ والقدرات والنطاق؛ `IScopedRoleAssignmentAuthorizer` لكتابة إسنادات الأدوار |
| `EffectivePermissionsService` و`PermissionTargetResolverService` | implementations رمشة وعقودها في `Ramsha.Permissions.Contracts` |
| `PermissionAuditService` و`IPermissionAuditService` | فصل العقود: `IPermissionAuditWriter` للكتابة الموثوقة و`IPermissionAuditQueryService` للقراءات الإدارية المفلترة |
| `AuditedPermissionsService` | decorator مسجل داخل رمشة؛ لا تسجل نسخة ثانية |
| `PermissionAuditLog` المحلي وmapping الخاص به | entity من `Ramsha.Permissions.Domain`، ضمن ConfigurePermissions الموحد |
| `PermissionRevisionStore`, `RequestScopedPermissionStore`, `ScopedPermissionEvaluationCache` والـpreloader المحلي | احذف implementations/registrations المكررة، واستعمل عقود revision/cache/preload في Contracts حيث يحتاجها تكامل حقيقي |
| `UserCompanyPermissionValueResolver`, `UserCompanyBranchPermissionValueResolver` | من optional `Ramsha.Organization.Permissions` |
| `ScopedRolePermissionKeyProvider` الذي يستبدل المصدر العالمي | أزله؛ R عالمي مستقل، وRC/RCB resolvers مستقلان للنطاقات |
| `DefaultAdminPermissionSeeder` | `IDefaultAdminPermissionSeeder` المدمج، نداء تثبيت موثوق صريح فقط |
| `IPermissionIdentityDirectory` و`AppIdentityPermissionDirectory` | استخدم framework `IUserFinder<Guid>` و`IRoleFinder<Guid>`؛ Identity يزود adapters تراعي prepared type replacements |
| `ScopedPermissionKey`, `PermissionProviderNames`, DTOs والعقود المنسوخة | احذف النسخ واستورد Shared/Contracts في رمشة |
| `IRolePermissionGrantMaintenance` و`RolePermissionGrantMaintenance` | أزيلت هذه الآلية؛ لا يوجد بديل automatic rename/delete للمنح، انظر سياسة الأدوار أدناه |
| `IAppPermissionsDbContext` إن لم يضف شيئًا حقيقيًا | غير لازم؛ استخدم `IPermissionsDbContext` مباشرة |
| `ErpIdentityPermissions.Permissions.*` والتعريفات الإدارية المكررة | استخدم `PermissionManagementPermissions.*` أو root configurable، واحتفظ بصلاحيات ERP غير المدمجة فقط |

لا تمسح مشروع Permissions بالكامل إذا كان يملك composition/context/resources أو قواعد ERP خاصة. لا تستبدل سياسة رمشة الآمنة بمجرد `IsAuthenticated` أو role name/claim إداري قديم. لا تترك controllers المحلية القديمة طريقًا جانبيًا يتجاوز التفويض الجديد.

### التركيب

- `AppPermissionsModule` يعتمد على `PermissionsModule`، وContracts التطبيق إن احتاجه، وshared persistence الخاص بالتطبيق.
- مع ERP الذي يستخدم Organization فعّل `OrganizationPermissionsModule` من `Ramsha.Organization.Permissions`، وفعّل Organization root وIdentity وOrganizationIdentity صراحة من الموديولات المالكة.
- `OrganizationPermissionsModule` وحده Contracts/integration فقط: لا يفعّل application/persistence/APIs/middleware أو Identity تلقائيًا.
- مثال builder للتركيب الكامل، **لا تضفه مرة ثانية إن كنت تستخدم DependsOn**:
  `r.AddIdentity().AddOrganizationIdentity().AddPermissions().AddOrganizationPermissions()`.
- PermissionsApplicationModule أصبح موديول Application واحدًا؛ لا WorkspaceModule ولا AddWorkspace ولا Enabled flags أو Required/service-locator gates.
- `AppPermissionsDbContext` ينفّذ `IPermissionsDbContext`: DbSet<Permission> Permissions وDbSet<PermissionAuditLog> PermissionAuditLogs. نداء واحد `ConfigurePermissions()` وreplacement واحد لـ`IPermissionsDbContext`. لا PermissionWorkspaceDbContext ولا ConfigurePermissionWorkspace ولا سياق audit منفصل.
- لا تعِد تهيئة مصادر runtime أو decorators المسجلة تلقائيًا.
- global U/R resolution وeffective يعملان دون Organization أيضًا؛ لا تضف شرطًا UI/service يقول إن Permissions كله لا يعمل بدونه. لكن أي نطاق شركة/فرع مطلوب صراحة وغير متاح يُرفض؛ لا downgrade إلى global.

### Installation hook والأسرار الظاهرة في التصدير

الـPDF يحتوي IdentityInitHookContributor يعيد إنشاء/تأكيد admin وbootstrap claim وكل grants وglobal organization access عند التهيئة. لا تنقله كما هو: افصل تثبيتًا صريحًا وموثوقًا عن التشغيل المعتاد؛ لا تعِد منح صلاحيات سحبها المدير بعد كل restart. API `IDefaultAdminPermissionSeeder.SeedAsync(existingUserId, exactRoleName)` يضيف eligible U/R grants الناقصة ويرجع `{userPermissionsAdded,rolePermissionsAdded}`، لا ينشئ مستخدمًا/دورًا ولا يستدعى تلقائيًا. هذا trusted server API وليس endpoint متاحًا لعميل غير موثوق.

ظهر أيضًا signing key وكلمة مرور bootstrap ثابتان ضمن كود الـPDF. لا تنسخهما في التعديلات أو logs أو وثيقة التسليم؛ انقل إعدادات الأسرار إلى قناة configuration/secret storage الحالية، وأبلغ المالك بوجوب تدوير أي قيمة استُعملت فعليًا. لا تضف أسرارًا بديلة إلى Git ولا تكسر الحسابات/التوكنات دون توضيح خطة الإعداد.

## 4. Identity والأدوار — تغييرات واجبة على الباك إند والـUI

1. **IsBase لم يعد العقد الصحيح.** Role DTO يعيد `id,name,isDefault,isSystem`. Create يقبل `name,isDefault`. Update يقبل `name,isDefault?`. غياب IsDefault في Update لا يغير قيمته. لا تعرض/ترسل IsSystem كحقل قابل للتحرير في هذه الـDTOs.
2. `IsDefault`: إسناد تلقائي للمستخدمين الجدد حسب إعدادات السيرفر؛ لا يمنح صلاحيات بذاته. `IsSystem`: حماية من rename/delete. الاثنان مستقلان؛ لا تساوِ أحدهما بالآخر ولا تستنتج privileges من flags.
3. لا تترك `AppIdentityRoleService` القديم في الـPDF ينسخ CRUD/DTOs ويحدّث IsBase أو يعمل grant maintenance. استخدم خدمة رمشة وتوسعتها فقط إن كان لديك ERP business rule حقيقي، بعد إزالة السلوك القديم وتوافق التوقيعات؛ GetList لا يحتاج id.
4. إسنادات المستخدم إلى الأدوار بالنطاق أصبحت ملك Organization، لا Identity: استبدل `ScopedUserRoleAssignment` وservice/maintenance/controller/DTOs المحلية بـ`RoleCompanyAssignment` و`RoleBranchAssignment` وخدمة `IOrganizationRoleAssignmentService` من رمشة.
5. احذف ScopedUserRoleAssignments DbSet/mapping من AppIdentityDbContext. اترك جداول Identity العالمية وJWT الحالية وتوسعات التطبيق الحقيقية. مراجع أنواع Identity المخصصة تبقى ضمن prepared type replacements الحالية.
6. Identity global user-role لا تتغير: `/api/users/{id}/roles` تدير الأدوار العالمية. لا تستخدمها لإسناد محاسب لشركة واحدة فقط.
7. `CreateUser` مع Roles غير فارغة يتطلب `identity:users:create` **و** `identity:users:manageRoles` قبل أي mutation. الإنشاء العادي ما زال يطبق default roles المحددة من السيرفر. Update user DTO العادي لا يغيّر roles/password/email/username؛ استعمل endpoints المخصصة.
8. حدث `IdentityUserCreatedDomainEvent` أصبح على نجاح CreateAsync فقط. UpdateAsync ما زالت متاحة بالوراثة؛ لا تضف override يطلق حدث إنشاء عند update/delete cleanup.
9. APIs إدارة Identity ليست Account self-service. لا تستبدل تغيير كلمة مرور المستخدم الحالي في Account بعملية إدارية تتطلب grants بلا سبب.
10. حذف الدور عبر OrganizationIdentity ينظف جدولَي الإسنادات النطاقية ضمن معاملة الحذف؛ لا تكرر هذا بـFK/maintenance قديم من سياق ERP. حافظ على atomicity الفعلية؛ UoW واحد لا يجعل قاعدتي بيانات مستقلتين معاملة واحدة.

### المعنى الجديد لمصادر الصلاحيات الستة

| Provider | هوية grant | الاستهلاك |
|---|---|---|
| U | UserId بصيغة GUID canonical | منحة مباشرة عالمية للمستخدم |
| R | **اسم الدور المخزن بالضبط**، لا RoleId ولا NormalizedName | أدوار Identity العالمية/مصدر global role keys |
| UC | مفتاح user/company | منحة مباشرة في الشركة وفروعها المسموحة |
| UCB | مفتاح user/company/branch | منحة مباشرة في الفرع المحدد |
| RC | مفتاح exact role name/company | فقط عبر RoleCompanyAssignment حي ومصرح |
| RCB | مفتاح exact role name/company/branch | فقط عبر RoleBranchAssignment حي في الفرع المحدد |

- RoleId في assignment/target selector معرف ثابت؛ providerKey الخاص بـR يبقى RoleName بحالته الأصلية.
- RC/RCB **لا يستهلكان R** ولا fallback بينهما. Branch assignment لا يتطلب company-role assignment ولا ينشئه. company-role assignment لا يمنح RCB لفرع بلا branch-role assignment.
- الإسناد ليس grant ولا عضوية منظمة. صلاحيات الدور/المستخدم لا تفتح شركة غير متاحة، وglobal organization access يتجاوز membership فقط لا business permission أو active-state/delegation.
- أرسل IDs إلى `targets/resolve` وخذ providerKey من السيرفر. لا يبني الـfrontend مفاتيح UC/UCB/RC/RCB ولا طول roleName؛ RC/RCB يستخدمان length-prefixed .NET UTF-16 name encoding.
- `Providers=[]` في تعريف الصلاحية يعني كل المصادر المسجلة؛ `[R]` يعني R العالمي فقط، و`[U]` يستبعد الأدوار كلها. لا تنسَ allowlists عند توسيع صلاحيات ERP لتقبل النطاقات.
- لا inheritance في grants من parent إلى child. حذف grant ليس explicit deny؛ قد تبقى الصلاحية من مصدر آخر.

**تغيير مهم عن الـPDF:** رمشة لا تعيد تسمية أو حذف منح R/RC/RCB تلقائيًا عند rename/delete للدور؛ تبقى تحت الاسم القديم. لا تُبقِ automatic ERP grant maintenance لمجرد أنه كان موجودًا. وضح أثر ذلك في UI/التسليم، واطلب مراجعة/revoke/regrant موثوقة عند الحاجة. إعادة استخدام اسم دور قديم قد تعيد تفعيل منح باقية؛ لا توحِ للمستخدم أن حذف الدور نظّفها. أي workflow جديد لتنظيف/نقل المنح يحتاج تفويضًا واضحًا وتحققًا من التعارض والمعاملات، وليس جزءًا خفيًا من هذا refactor.

## 5. صلاحيات الموديولات المدمجة — لا تعرّفها مرتين

Constants والـresources في `Ramsha.<Module>.Shared`، وdefinition providers في `Ramsha.<Module>.Contracts` ومسجلة عبر Contracts بدون تفعيل API/persistence. لا تنقلها إلى ERP أو تعِد تسجيل providers أو تمنحها تلقائيًا بمجرد تفعيل الموديول.

### Identity — U/R عالميان فقط للإدارة
- قراءة المستخدمين وأدوارهم: `identity:users`.
- العمليات: `identity:users:create`, `:update`, `:delete`, `:manageRoles`, `:changePassword`, `:setPassword`, `:setEmail`, `:setUserName`, `:manageLockout`.
- الأدوار: `identity:roles` و`:create`, `:update`, `:delete`.
- unlock يستخدم manageLockout. تسميات constants في `IdentityPermissions`، والتعريفات `IdentityPermissionDefinitionProvider`.

### Organization — definitions الإدارية الافتراضية U-only
- `organization:companies` و`:create`, `:createBranch`, `:deleteBranch`, `:setMainBranch`, `:assignGroup`.
- `organization:companyGroups` و`:create`, `:delete`.
- `organization:access`, `organization:access:manage`, `organization:access:manageGlobal`.
- `organization:roleAssignments`, `organization:roleAssignments:manage`.
- constants في `OrganizationPermissions`. خدمات الإدارة تتحقق أيضًا عند direct calls. optional integration يضيف delegation/target-aware role-assignment gates؛ gate عام وحده لا يجيز target mutation.
- current-user company/branch discovery مصادق عليه فقط مع تصفية العضويات، لا يتطلب صلاحية إدارة.

### Permissions
- default root: `permissions`، ثم `permissions:manage`, `permissions:manageGlobal`, `permissions:manageRoleAssignments`.
- المصدر الوحيد لتفويض الإدارة `PermissionManagementAuthorizer` عبر العقود المنفصلة؛ لا management claim policy قديمة.
- catalog/read-target/audit تحتاج قدرة إدارة قراءة، وتعديل المنح يحتاج صلاحية وتفويض الهدف والنطاق والتغييرات ومنع self-escalation.
- own effective endpoints تحتاج authentication فقط، لا تمنح المستخدم إدارة grants.
- يمكن ضبط `PermissionManagementOptions.PermissionName` إذا احتجت الاحتفاظ بالجذر القديم `identity:permissions`؛ لا تغيّر الأسماء المخزنة تلقائيًا. عرّف القرار مرة وطبقه على UI والقواعد معًا. لا تعد كل rename يحتاج copying grants دون خطة المالك.
- `GlobalOnlyPermissions` قائمة قدرات ERP المحجوزة عن التفويض النطاقي؛ أضف جميع الأسماء الحساسة صراحة وفق التطبيق. configured manageGlobal محجوز دائمًا. لا يوجد Enabled/OrganizationScopes flag.

### Translations — U/R عالميان فقط للإدارة
- `translations:texts` لقراءة resources/list/editor؛ `translations:texts:update` للحفظ؛ `translations:texts:restore` لحذف override.
- `translations:languages` للقراءة؛ `:create`, `:delete`, `:activate`, `:deactivate`, `:setDefault` للعمليات.
- استخدم `TranslationsPermissions`، لا claims إدارية قديمة.

### Settings management — U/R عالميان للإدارة، مع own-U self-service
- `settings` للقراءات/catalog/editor/options/discovery، `settings:update` للكتابة، `settings:reset` للحذف/reset بما فيه JSON null.
- `SettingsManagementPermissions`، والتفويض target-aware داخل `ISettingManagementAuthorizer` لكل service boundary، **لا تضع blanket admin policy على SettingsController** فتمنع own-U غير السري UserEditable.
- discovery ليس إذن إدارة أي target، وcanEdit/canReset hints للواجهة والتفويض يعاد على الخادم.

أزل استخدام `PermissionManagementPolicies`, `TranslationsAuthorizationPolicies`, `SettingsAuthorizationPolicies`, `IdentityApiPolicies` والـclaims البديلة القديمة. parent/read لا يعطي create/update/delete. راجع nav/route/button checks بالأسماء الحقيقية. لا تعمل auto-grant للجميع لتجاوز 403.

## 6. موارد الترجمة: وراثة CLR + registration صحيح، بلا مشروع ثالث

كل ERP module يملك زوجًا منفصلًا من server وUI resources، ويرث زوج رمشة الخاص به:

| ERP resource | Base resource في Shared رمشة |
|---|---|
| AppIdentityResource | RamshaIdentityResource |
| AppIdentityUiResource | RamshaIdentityUiResource |
| AppOrganizationResource | RamshaOrganizationResource |
| AppOrganizationUiResource | RamshaOrganizationUiResource |
| AppPermissionsResource | RamshaPermissionsResource |
| AppPermissionsUiResource | RamshaPermissionsUiResource |
| AppTranslationsResource | RamshaTranslationsResource |
| AppTranslationsUiResource | RamshaTranslationsUiResource |
| AppSettingsManagementResource | RamshaSettingsManagementResource |
| AppSettingsManagementUiResource | RamshaSettingsManagementUiResource |

مثال صريح لما أريده، وكرره للأزواج الخمسة:

```csharp
[ResourceName("AppIdentity")]
public class AppIdentityResource : RamshaIdentityResource;

[ResourceName("AppIdentityUi")]
public class AppIdentityUiResource : RamshaIdentityUiResource;
```

- ضع `[ResourceName]` مستقلًا على كل child حتى لا يرث logical name للأب.
- سجل موارد التطبيق في الموديول المالك بالطبقة المناسبة؛ مع بنية المشروعين ضعها في Contracts إذا كانت providers/DTOs تحتاج markers، واجعل JSON EmbeddedResource هناك مع module registration. لا تُنشئ Shared project ثالثًا، ولا تضع implementation services في Contracts.
- اعتمد على SharedModule المدمج المناسب لتسجيل parent resources، ولا تسجله مرة ثانية بنفس اسم التطبيق.
- بالإضافة لوراثة CLR، سجل fallback صراحة عبر آلية Ramsha localization المدعومة (مثل Extend) لعدم الالتباس، وتأكد من اختبار precedence:

```csharp
context.Services.Configure<RamshaLocalizationOptions>(options =>
{
    options.Resources.Add<AppIdentityResource>()
        .Extend<RamshaIdentityResource>()
        .SetEmbeddedJson<AppIdentityResource>("ACTUAL_MANIFEST_PREFIX.Resources.Identity");
    options.Resources.Add<AppIdentityUiResource>()
        .Extend<RamshaIdentityUiResource>()
        .ExposeToClient()
        .SetEmbeddedJson<AppIdentityUiResource>("ACTUAL_MANIFEST_PREFIX.Resources.IdentityUi");
});
```

`ACTUAL_MANIFEST_PREFIX` placeholder شرح فقط؛ استبدله بالـmanifest الفعلي في ERP، وتأكد من EmbeddedResource/LogicalName ولا تلصق المثال كما هو.

- App values تتقدم على inherited values، لكن child **ليس global replacement** للأب. framework-owned permission definitions تظل تشير إلى Ramsha…UiResource؛ إذا أردت override لعناوينها عبر child استخدم explicit definition customization المناسب، ولا تعد بأنها ستتغير تلقائيًا.
- server resource للرسائل والتحقق والأخطاء، UI resource فقط المعرّض للعميل. `.ExposeToClient()` لا تُورث تلقائيًا للchild؛ سجلها عليه، وكل ancestors في سلسلة العميل يجب أن تكون client-safe. لا expose server لإصلاح missing labels.
- عدّل frontend resource names وallowlists الصريحة الخاصة بـ`/api/localization` و`/api/configuration`، ولا تغيّر canonical routes. لا تنقل keys المدمجة إلى AppResource عام، واحتفظ بنصوص ERP-only في مالكها.
- markers القديمة `IdentitySettingsResource/IdentitySettings`, وOrganizationResource كـframework permission-label resource، وPermissionWorkspaceResource/PermissionsUi لم تعد أسماء built-in الصحيحة. اختَر child names أعلاه وحدّث استهلاكها، ولا تعِد aliases إلى رمشة.
- احتفظ بالعربية/الإنجليزية وRTL، وبـplaceholders دون تلف. لا تحول code/permission name إلى label مترجم للتخزين أو routing.
- DB translation editing يستطيع override للموارد المختارة عبر Translations إذا فعّله التطبيق؛ static client delivery لا يُجبر على DB store. وثق أي logical-name change لبيانات الترجمات القائمة؛ لا تعِد تسمية ERP translation rows عشوائيًا.
- الأخطاء المدمجة تحمل localization metadata server-only وتترجم عند response boundary مع ثبات Code وHTTP status. لا تعِد ترجمة message في business transaction أو تعرض exception/database details. استخدم App…Resource لرسائل Department/ERP وlocalized validation attributes الموجودة عند الحاجة.

## 7. دليل HTTP الحالي — المصدر العملي لتحديث العملاء

### قواعد النقل المشتركة

المسارات هنا تفترض convention/prefix الافتراضي `api/`؛ افحص أي prefix حقيقي لدى host، ولا تغيّر معنى route لتوافق الـPDF القديم.

- JSON المعروض camelCase، GUIDs نصية، التواريخ ISO-8601. `path` داخل URL، `query` بعد `?`، والبقية body JSON كما هو موضح.
- **ليس هناك envelope موحد من نوع `{data:...}` تفرضه هذه العقود.** RamshaActionResult يفك قيمة success ويرجع DTO/list/string مباشرة؛ القوائم المرقمة ترجع array وبيانات الترقيم في header `PagedInfo`. `PaginationParams`: `pageSize=10&pageNumber=1` افتراضيًا.
- mutation بلا قيمة قد ترجع success-result object أو empty response بحسب action؛ لا تتوقع entity أو `201 Location` إن لم ينص endpoint على ذلك. اختبر client مع response الفعلي/OpenAPI.
- أخطاء RamshaActionResult عادة `{code,message,errors?,context?}`؛ model validation/auth وميدلوير النطاق وبعض filters قد تختلف. Settings لديه exception filter وformat `{message:...}` للحالات التي يعالجها. لا تفرض parser واحدًا يتجاهل 400 ProblemDetails.
- authentication مطلوب للإدارة وeffective/my-access. 401 غير مصادق، 403 ممنوع، 400 payload/scope invalid، 404 unknown target/definition حيث يستخدمه العقد. لا تحول 403 إلى empty-success ولا إلى Allow.
- ردود الإدارة no-store. audit target والنطاق يُستمدان من request target لا session headers.

### A. Organization: الشركات والمجموعات

كلها global management APIs؛ لا تحتاج session organization selection، ولا تمنحك headers تفويضًا على الشركة المحددة.

| Method / endpoint | المدخل | المخرج/الغرض |
|---|---|---|
| GET `/api/organization/companies` | لا شيء | `CompanyDto[]` قائمة الشركات؛ companies read |
| GET `/api/organization/companies/{id}` | id path | `CompanyDetailDto` بالتفاصيل والمجموعة والفروع |
| POST `/api/organization/companies` | body `CreateCompanyInput` | `CompanyDto` للشركة المنشأة |
| POST `/api/organization/companies/{companyId}/branches` | companyId path + `CreateBranchInput` body | `BranchDto` للفرع المنشأ |
| PUT `/api/organization/companies/{companyId}/main-branch?branchId=...` | IDs: path/query، بلا body مطلوب | نجاح بلا DTO؛ تعيين الرئيسي |
| DELETE `/api/organization/companies/{companyId}/branches/{branchId}` | IDs path | نجاح بلا DTO؛ حذف الفرع وفق invariants |
| PUT `/api/organization/companies/{companyId}/group?groupId=...` | IDs: path/query | نجاح بلا DTO؛ إسناد مجموعة؛ groupId غير nullable في العقد الحالي |
| GET `/api/organization/companyGroups` | — | `CompanyGroupDto[]` |
| POST `/api/organization/companyGroups` | body `{code,displayName}` | `CompanyGroupDto` |
| DELETE `/api/organization/companyGroups/{id}` | id path | نجاح بلا DTO |

العقود:
```text
CompanyDto: id, code, displayName, isActive, groupId?
CompanyGroupDto: id, code, displayName, isActive
BranchDto: id, companyId, code, displayName, type, isMain, isActive
CompanyDetailDto: id, code, displayName, isActive, group?, branches[]
CreateCompanyInput: code, displayName, groupId?=null, branches?:CreateBranchInput[]
CreateBranchInput: code, displayName, type=0, isMain=false
BranchType: Standard=0, Administrative=1, Warehouse=2, Sales=3
```
code مطلوب بحد 50، displayName مطلوب بحد 250 في المدخلات المدمجة. لا تفترض endpoints لتحديث/حذف شركة أو activation عام أو تعديل فرع غير المذكورة؛ لا تعرض أزرارًا توهم أن API موجود.

### B. Organization: العضويات واختيار النطاق

| Method / endpoint | المدخل | المخرج/الاستخدام |
|---|---|---|
| PUT `/api/organization/organizationAccess/global?targetUserId=...` | targetUserId query | نجاح؛ منح global organization access، يتطلب manageGlobal |
| DELETE لنفس المسار | targetUserId query | نجاح؛ سحب global access |
| PUT `/api/organization/organizationAccess/companies/{companyId}?targetUserId=...` | IDs path/query + `{branchAccessMode,branchIds}` body | نجاح؛ ضبط عضوية الشركة والفروع |
| DELETE لنفس مسار company membership | IDs path/query | نجاح؛ سحب عضوية الشركة |
| GET `/api/organization/myOrganizationAccess/companies` | بدون targetUserId | `OrganizationScopeCompanyInfo[]` للشخص الحالي فقط |
| GET `/api/organization/myOrganizationAccess/companies/{companyId}/branches` | companyId path | `OrganizationScopeBranchInfo[]` للفروع المتاحة للشخص الحالي |

`branchAccessMode`: SelectedBranches=1 مع branchIds المختارة، AllBranches=2 مع قائمة فارغة. Company info: id,code,displayName,isActive؛ Branch info تضيف companyId. هذه ليست APIs عامة لفحص عضوية أي مستخدم؛ لا تستعمل my-access لإدارة مستخدم آخر.

Business endpoints الموسومة تستخدم headers:
```http
X-Company-Id: <company-guid>
X-Branch-Id: <branch-guid>
```
Branch يستلزم Company. السياق يتحقق من active state، انتماء الفرع، وعضوية المستدعي. قيمة malformed/مكررة/فارغة ترفض. unmarked/None/AllowAnonymous لا تحول headers إلى scope موثوق. Department Company endpoint يستعمل company selection؛ branchless company scope يتطلب AllBranches أو global organization access، بينما selected-branch user يرسل الشركة والفرع المسموحين، ولا يسقط branch header ليقرأ كل الفروع. ownership filters/checks ليست بديلًا عن business permission.

### C. Organization: إسنادات الأدوار النطاقية (بدل Identity endpoint القديم)

| Method / endpoint | المدخل | المخرج/الاستخدام |
|---|---|---|
| GET `/api/organization/role-assignments?userId=...&companyId=...&branchId=...` | userId/companyId مطلوبان، branchId اختياري | `OrganizationRoleAssignmentDto[]` للنطاق الدقيق فقط |
| POST `/api/organization/role-assignments` | body `{userId,roleId,companyId,branchId?,expiresAtUtc?}` | `OrganizationRoleAssignmentDto`؛ null branch ينشئ company assignment وغير null ينشئ branch assignment |
| PUT `/api/organization/role-assignments/{id}` | body `{isActive,expiresAtUtc}` | DTO بعد تحديث التفعيل/الانتهاء، لا تغيير role/user/company/branch |
| DELETE `/api/organization/role-assignments/{id}` | id path | نجاح بلا DTO |

DTO: `id,userId,roleId,companyId,branchId?,isActive,expiresAtUtc?`. GET بلا branch لا يرجع كل assignments الفروع ولا فلترًا اختياريًا لكل الشركات. لنقل scope استخدم workflow revoke/create مصرح، لا PATCH سري للهوية. selector options/branches تأتي من Permissions targets أدناه. احذف calls إلى `identity/role-assignments` القديم بالـPDF ولا تضف alias له.

### D. Department: API تطبيقية تحتفظ بها داخل ERP

حافظ على route الحالية `/api/organization/departments` أو حدّث العملاء إذا كان host convention الحالي مختلفًا؛ هذه endpoints ERP وليست endpoints مدمجة برمشة.

| Method / endpoint | المدخل | المخرج/الغرض |
|---|---|---|
| GET `/api/organization/departments?isActive=...` | bool? query | `DepartmentDto[]` للشركة المحددة |
| GET `/api/organization/departments/{id}` | id path | DepartmentDto مع الاسم الأب/المدير وعدد الموظفين حسب التكامل |
| POST `/api/organization/departments` | `{code,displayName,description?,parentDepartmentId?,managerId?}` | DepartmentDto؛ company من السياق لا body |
| PUT `/api/organization/departments/{id}` | `{displayName,description?,parentDepartmentId?,managerId?}` | DepartmentDto؛ code/company ليسا قابلين للتغيير بهذا العقد |
| PUT `/api/organization/departments/{id}/status` | **JSON boolean مباشرة** `true` أو `false` | DepartmentDto بعد التفعيل/التعطيل |
| DELETE `/api/organization/departments/{id}` | id path | نجاح؛ يرفض وجود أطفال/موظفين |

DepartmentDto: `id,companyId,code,displayName,description?,parentDepartmentId?,parentDepartmentName?,managerId?,managerName?,isActive,employeesCount`.

### E. Permissions: إدارة المنح والتعريفات

جميعها مصادق عليها ومحروسة بـReadCatalog/ReadAssignments/UpdateAssignments حسب العملية، وفحص الخدمة قائم أيضًا.

| Method / endpoint | المدخل | المخرج/الاستخدام |
|---|---|---|
| GET `/api/permissions/providers` | — | `[{name,permissionCount}]`؛ عدد التعريفات المؤهلة للمصدر لا grants الهدف |
| GET `/api/permissions/definitions` | — | تعريفات مسطحة `name,groupName,description,providers,displayName,groupDisplayName,groupDescription` |
| GET `/api/permissions/editor?providerName=...&providerKey=...` | query target | `PermissionEditorDto`؛ المصدر المفضل للمحرر الشجري |
| GET `/api/permissions?providerName=...&providerKey=...` | query target | `PermissionInfo[]` بالشكل `{name,isAssigned}` للمنح المباشرة |
| GET `/api/permissions/{permissionName}?providerName=...&providerKey=...` | permissionName path + query target | PermissionInfo واحدة، لا effective preview |
| POST لنفس مسار permissionName | الاسم path وproviderName/providerKey **query**، لا body مطلوب | نجاح؛ منح فردي |
| DELETE لنفس المسار | نفس المدخلات | نجاح؛ سحب grant المباشر |
| PUT `/api/permissions` | body موضح أدناه | نجاح؛ تعديل تغييرات هدف واحد ذريًا |

```json
{
  "providerName": "UC",
  "providerKey": "<use value returned by targets/resolve>",
  "permissions": [
    { "name": "sales:orders:create", "isEnabled": true },
    { "name": "sales:orders:delete", "isEnabled": false }
  ]
}
```

أسماء sales هنا توضيحية فقط وليست built-in. `isEnabled` مطلوب صراحة. 1–1000 تغيير، بلا أسماء مكررة أو blank/null items، وكل التعريفات/الأهلية تُتحقق قبل الكتابة. false يسحب المباشر ولا يلغي grant دور آخر. الأسماء غير المرسلة لا تتغير. كل طلب معاملة مستقلة؛ لا تقدم تجزئة 2000 عنصر إلى طلبين كعملية ذرية واحدة.

```text
PermissionEditorDto: providerName, providerKey, groups[]
Group: name, displayName?, description?, permissions[]
Item: name, displayName?, description?, isGranted, isAllowed, children[]
```

isGranted=grant مباشر فقط، isAllowed=أهلية المصدر؛ غير المسموح يمكن سحب grant قديم منه ولا يمكن إضافة grant جديد. tree من علاقات Children الصريحة لا من تقسيم `:`. أسماء routes المحجوزة مثل providers/editor/definitions/effective/targets ليست أسماء مناسبة للـsingle-permission route. احتفظ بالـCRUD الخمس المدمجة؛ المطلوب تحديث الاستهلاك لا حذفها.

### F. Permissions: selectors وحل الهدف

| Method / endpoint | المدخل | المخرج |
|---|---|---|
| GET `/api/permissions/targets/options?search=...` | search اختياري | `PermissionTargetOptionsDto` مفلتر بقدرات المدير |
| GET `/api/permissions/targets/companies/{companyId}/branches` | companyId path | `PermissionTargetBranchOptionDto[]` للفروع القابلة للعرض المصرح |
| POST `/api/permissions/targets/resolve` | `{providerName,userId?,roleId?,roleName?,companyId?,branchId?}` | `ResolvedPermissionTargetDto` وproviderKey canonical |

اختر userId لـU/UC/UCB، وroleId المفضل أو exact roleName لـR/RC/RCB، مع companyId للمصادر النطاقية وbranchId لـUCB/RCB. لا ترسل كل الحقول عشوائيًا أو تثق باسم جلبته من URL.

```text
PermissionTargetOptionsDto:
 users[{id,userName,email?,isLockedOut}],
 roles[{id,name,isDefault,isSystem}],
 companies[{id,code,displayName,canManageAllBranches}],
 manageableProviders[], hasGlobalPermissionManagement
PermissionTargetBranchOptionDto: id,companyId,code,displayName
ResolvedPermissionTargetDto:
 providerName,providerKey,displayName,secondaryLabel?,userId?,roleId?,roleName?,
 isDefaultRole?,isSystemRole?,isTargetLockedOut?,hasTargetScopeMembership?,
 companyId?,companyCode?,companyName?,branchId?,branchCode?,branchName?,
 isAllBranches,isGlobalScope,isSharedRole,canRead,canUpdate
```

الخيارات ليست إذنًا دائمًا؛ السيرفر يعيد التحقق عند resolve/read/write. canUpdate/read hints لا بديل authorization. علّم UI بتحرير grants دور مشترك أنه يؤثر في كل المستهلكين الموافقين لذلك provider/scope، لا المستخدم المعروض فقط.

### G. Permissions: snapshot المستخدم الحالي للواجهة

| Method / endpoint | المدخل | المخرج/الغرض |
|---|---|---|
| GET `/api/permissions/effective?companyId=...&branchId=...` | scope query اختياري + headers fallback | EffectivePermissionsSnapshotDto للمستخدم الحالي فقط |
| POST `/api/permissions/effective` | body `{companyId?,branchId?,permissions?:string[]}` + headers fallback | snapshot، ويمكن طلب مجموعة أسماء محددة |

لا userId/roleId للتجسس على مستخدم آخر. لا تتطلب إدارة Permissions. explicit company في query/body لا يرث branch قديمًا من header ما لم يحدد branch صراحة؛ عند غياب company الصريحة يمكن استعمال headers fallback. malformed headers ترفض حتى لو body يحدد scope. لا يستطيع client تمرير null كطريقة مضمونة لمسح headers inherited؛ للـglobal أرسل الطلب بلا scope headers/IDs.

Snapshot:
```text
userId,companyId?,branchId?,scopeMode,revision,generatedAtUtc,
evaluatedPermissions[],grantedPermissions[],effectiveRoles[],
canManagePermissions,manageableProviders[],declaredPermissions[]
```

grantedPermissions مرجع عرض الواجهة، لا grants إدارية ولا authority بديلة للخادم. لا تستخدم editor الخاص بهدف آخر لتغيير nav الخاص بالمدير. لا تجعل `/api/configuration` يفترض هذا snapshot ضمنيًا؛ استخدم endpoint المدمج ولا تنسخ خدمة جديدة. قيم scopeMode الحالية `global`, `company`, `branch`.

### H. Permission audit — controller منفصل

`GET /api/permissionAuditLogs?providerName=...&targetUserId=...&targetRoleId=...&companyId=...&branchId=...&take=50`

كل الفلاتر اختيارية؛ النتيجة `PermissionAuditLogDto[]`، وليست paged envelope أو totalCount. النطاق المسموح يُطبق قبل limit. لا يوجد alias لمسار audit القديم المتداخل مع workspace/permissions.

DTO: `id,timestampUtc,actorUserId?,actorUserName?,operation,providerName?,providerKey?,targetUserId?,targetRoleId?,targetRoleName?,companyId?,branchId?,changesJson?,succeeded,errorCode?,errorMessage?`.

محاولات permission writes التي يرفضها endpoint gate تُسجل أيضًا؛ نجاح gate لا يولد success audit مكررًا. هذا لا يعني أن كل 401/model-binding error قبل action filter يُسجل تلقائيًا. اعرض النتيجة والعملية والنطاق الصحيحين ولا تعتبر كل audit سجل تغيير ناجح. لا تعرض معلومات أهداف ممنوعة عبر تنزيل غير مصفّى.

### I. Identity users — routes الافتراضية

| Method / endpoint | المدخل | المخرج/الصلاحية |
|---|---|---|
| GET `/api/users` | — | UserDto[]؛ identity:users |
| GET `/api/users/{id}` | id | UserDto؛ identity:users |
| POST `/api/users` | `{username,password,email?,phoneNumber?,roles?:string[]}` | string id؛ create وmanageRoles إن roles غير فارغة |
| PUT `/api/users/{id}` | `{phoneNumber}` في DTO الأساسي | نجاح؛ update |
| DELETE `/api/users/{id}` | id | نجاح؛ delete |
| GET `/api/users/{id}/roles` | id | string[] أسماء الأدوار العالمية؛ users read |
| POST `/api/users/{id}/roles/{roleName}` | id واسم الدور path | نجاح؛ manageRoles |
| DELETE لنفس المسار | نفس المدخلات | نجاح؛ manageRoles |
| PUT `/api/users/{id}/roles` | JSON string[] مباشرة | نجاح؛ replace global roles؛ manageRoles |
| POST `/api/users/{id}/password/change` | `{oldPassword,newPassword}` | نجاح؛ changePassword |
| POST `/api/users/{id}/password/set` | `{password}` | نجاح؛ setPassword |
| POST `/api/users/{id}/email/set` | `{email}` | نجاح؛ setEmail |
| POST `/api/users/{id}/username/set` | `{userName}` | نجاح؛ setUserName |
| POST `/api/users/{id}/lockout` | `{end: ISO-date-or-null}` | نجاح؛ manageLockout |
| POST `/api/users/{id}/unlock` | بلا body لازم | نجاح؛ manageLockout |

UserDto الأساسي: `id,userName,email?,emailConfirmed,phoneNumber?,phoneNumberConfirmed,lockoutEnabled,lockoutEnd?,accessFailedCount`. الـcontrollers generic وقد تضيف DTOs تطبيقية؛ راجع التخصيصات الفعلية ولا تفقد ERP fields. لا تستنتج lockout الفعلي من lockoutEnabled وحده.

### J. Identity roles

| Method / endpoint | المدخل | المخرج/الصلاحية |
|---|---|---|
| GET `/api/roles` | — | `[{id,name,isDefault,isSystem}]`؛ identity:roles |
| GET `/api/roles/{id}` | id | RoleDto؛ read |
| POST `/api/roles` | `{name,isDefault:false}` | string id؛ create |
| PUT `/api/roles/{id}` | `{name,isDefault?:bool}` | نجاح؛ update؛ يحظر rename للنظامي |
| DELETE `/api/roles/{id}` | id | نجاح؛ delete؛ النظامي محمي |

اسم الدور مطلوب بحد 256. لا IsBase ولا كتابة IsSystem من client. disable rename/delete للنظامي مع تفسير UI، والخادم يبقى المرجع النهائي.

### K. Translations وLanguages

هذه العقود لتحديث الواجهة الموجودة، لا لتنفيذ نسخة ERP من الخدمات المدمجة.

| Method / endpoint | المدخل | المخرج/الغرض |
|---|---|---|
| GET `/api/translations/resources` | — | `[{name,stores:string[]}]`؛ الموارد المتاحة للتحرير |
| GET `/api/translations?pageSize=...&pageNumber=...` | pagination | TranslationDto[] + PagedInfo header |
| GET `/api/translations/editor` | query `resourceName,culture,pageSize,pageNumber,search?,baseCulture?,onlyEmpty=false` | عند غياب baseCulture: قائمة TranslationEntryDto؛ عند وجوده: قائمة TranslationTextDto؛ pagination metadata عبر PagedInfo |
| PUT `/api/translations/entry` | body `{resourceName,culture,key,value}` | TranslationDto؛ حفظ override؛ empty string مسموح وnull غير مسموح |
| DELETE `/api/translations/entry?resourceName=...&culture=...&key=...` | query | نجاح؛ حذف override والعودة للstatic/inherited fallback |
| PUT `/api/translations?key=...&value=...&resourceName=...&culture=...` | query، legacy save المحتفظ به | TranslationDto |
| GET `/api/languages?pageSize=...&pageNumber=...` | pagination | LanguageDto[] + PagedInfo |
| GET `/api/languages/by-culture/{culture}` | culture path | LanguageDto? وفق result |
| POST `/api/languages?culture=...&displayName=...` | culture مطلوب/displayName اختياري **query** | LanguageDto? |
| DELETE `/api/languages/by-culture/{culture}` | culture path | نجاح |
| POST `/api/languages/activate-by-culture/{culture}` | culture path | نجاح |
| POST `/api/languages/deactivate-by-culture/{culture}` | culture path | نجاح |
| PUT `/api/languages/default-by-culture/{culture}` | culture path | نجاح |

```text
TranslationDto: key,value,resourceName,culture
TranslationEntryDto: key,value?,jsonValue?,overrideValue?,hasOverride
TranslationTextDto: key,baseValue?,value?,hasOverride
LanguageDto: id(int),culture,displayName,isActive,isDefault
```

`onlyEmpty=true` يحتاج baseCulture، وإلا 400. الـeditor يميز merged value وJSON baseline وoverride الخاص بالمورد/الثقافة الدقيقة، لا يحذف مفتاح JSON عند restore. public `/api/localization` ومسار `/api/configuration` يظلان مستقلين عن صلاحية تحرير الترجمات؛ راجع query/shape الفعليين لهما في نسخة host عند تحديث bootstrap، لا تستخدم admin resources endpoint لتحميل نصوص كل زائر.

### L. Settings management

كل endpoints التالية مصادق عليها مع service-level target authorization؛ ليست كلها admin-only بسبب self-service. providerName مطلوب؛ `G` عالمي بمفتاح فارغ/محذوف، و`U` يحل المستخدم الحالي عند غياب المفتاح. لا تفترض أن مصادر Permissions الستة نفسها متاحة كـSettings providers؛ استخدم discovery الفعلي. الشركة/الفرع يحتاجان تكامل ERP مسجلًا إن كان التطبيق يستعملهما.

| Method / endpoint | المدخل | المخرج/الغرض |
|---|---|---|
| GET `/api/settings/providers` | — | `[{name}]` للمصادر الإدارية المسموحة |
| GET `/api/settings?providerName=...&providerKey=...&groupName=...&includeChildren=false` | query target/group | `SettingValueDto[]`، حافظ على semantics الحالية للقراءة |
| GET `/api/settings/editor?providerName=...&providerKey=...&groupName=...&includeChildren=false` | query | `SettingEditorDto` للـexact overrides وflags |
| GET `/api/settings/groups?providerName=...&providerKey=...` | query target | `SettingGroupDto[]` |
| GET `/api/settings/groups/{groupName}/definitions?providerName=...&providerKey=...&includeChildren=false` | path group/query target | `SettingDefinitionDto[]` مصفاة |
| GET `/api/settings/{settingName}?providerName=...&providerKey=...` | path/query | قيمة JSON typed أو null؛ لا تستعمله بدل editor لتمييز override من fallback |
| POST `/api/settings/{settingName}` | body `{providerName,providerKey?,settingValue: <typed JSON>}` | نجاح؛ settingValue=null/omitted يعني reset لا كتابة قيمة secret/null عادية |
| DELETE `/api/settings/{settingName}?providerName=...&providerKey=...` | query target | نجاح؛ reset exact override |
| GET `/api/settings/{settingName}/options?providerName=...&providerKey=...&search=...&skip=0&take=50` | query target/search/paging | `{items:SettingOptionDto[],hasMore}` |
| POST `/api/settings/{settingName}/options/lookup?providerName=...&providerKey=...` | JSON array من القيم scalar مباشرة | `SettingOptionDto[]` لفك تسميات القيم المختارة |

```text
SettingEditorDto: providerName,providerKey,groups[],settings[]
Editor item: definition,overrideValue?,hasOverride,canEdit,canReset
SettingValueDto: name,value?,groupName?,hasOverride,isSecret
Group: name,displayName?,description?,settingCount,parentName?,totalSettingCount
Definition: name,groupName?,valueType,defaultValue?,description?,isSecret,
 isVisibleToClients,isUserEditable,providers[],displayName?,options?
Options metadata: selectionMode,source,sourceKey?,allowEmpty,items[],itemsLoaded,hasMore
Option: value(JSON scalar),displayName,description?,order,isEnabled,isStale
```

groupName اختياري للمحرر؛ includeChildren=true يحتاج groupName. editor لا يعيد inherited/effective value للمدير؛ hasOverride يميز false/0/empty عن غياب override. secrets لا تُعاد حتى للمدير: override/default values تكون null، ولا تملأ password input بـnull masked وكأنها قيمة جديدة. options multi ترسل array typed، لا JSON-encoded string؛ قد توجد خيارات stale تُعرض بوضوح. لا atomic bulk-save contract؛ أظهر نجاح/فشل كل عملية بصدق.

### M. تحميل الترجمة والـbootstrap — لا تستخدم management APIs بدلها

| Method / endpoint | المدخل | المخرج/الغرض |
|---|---|---|
| GET `/api/configuration?culture=ar&includeLocalizationResources=false` | culture اختياري، includeLocalizationResources افتراضي false | bootstrap: localization metadata ولغات وثقافة حالية وموارد مصرح بها؛ true يضيف النصوص |
| GET `/api/localization?cultureName=ar&onlyDynamics=false` | **cultureName مطلوب**، onlyDynamics افتراضي false | `{currentCulture,resources}`؛ resource فيه baseResources وtexts، أو dynamic delta عند true |
| GET `/api/localization/resources?culture=ar&resourceNames=AppIdentityUi&resourceNames=AppOrganizationUi` | culture اختياري؛ resourceNames متكرر لا comma-separated | `{culture,resources:{resourceName:{key:text}}}` merged dictionaries؛ احذف الأسماء لقراءة كل المتاح |
| GET `/api/localization/resources/{culture}/{resourceName}` | culture/resourceName path | raw `{key:text}` dictionary مدموج بالوراثة والفولباك، مناسب lazy loading |

- `/api/configuration` قد يحوي localization `{defaultCulture,languages:[{culture,displayName,direction}],currentCulture,resources}`، إضافة إلى حقول contributors الخاصة بالتطبيق. لا يعد تلقائيًا permission snapshot أو secret settings endpoint.
- bootstrap وmerged resource reads يعيدان قيمًا مدموجة؛ `/api/localization` bundle العادي قد يعيد own texts مع baseResources لاتباعها من client. لا تعامل الأشكال الثلاثة كعقد متطابق. onlyDynamics فرق عن static baseline لا قاموس كامل بديل.
- عند resourceNames صريحة يفشل الطلب كله إذا احتوت موردًا ممنوعًا/مجهولًا؛ لا partial success. بدون أسماء discovery يصفي الموارد الممنوعة. افتراضي MaxResources=64 وقابل للضبط.
- الموارد client-safe فقط، public pre-login افتراضيًا مع explicit access options؛ لا تعلّق login translation على admin permission. endpoint disabled/unsupported resource أو سياسة مخصصة قد ترفض؛ احترم الرد بدل تسريب server resources كحل.
- resourceName وdictionary keys تبقى case-sensitive، وplaceholders raw. لا تبدّل cultureName الخاص بالـbundle مع culture الخاص بالـbootstrap/merged reads.

## 8. تعديلات الواجهة المطلوبة فعليًا

1. حدّث API clients/types/queries من workspace المحلي إلى endpoints المدمجة أعلاه، واحذف duplicated adapters القديمة بعد تحديث مستهلكيها. فرّق بين success raw value وPagedInfo وبين error formats.
2. Organization screens: companies/groups/branches والمستخدم الحالي من مدمج رمشة؛ Departments ERP. حدّث branch enums وaccess modes. membership form يستخدم targetUserId query لا body غير مدعوم.
3. Roles screens: بدّل IsBase إلى default/system مستقلين، امنع إدخال IsSystem، ووضّح أثر الأدوار الافتراضية والنظامية. افصل Global Roles عن Company/Branch Assignments.
4. استخدم target options/resolve لاستخراج providerKey؛ استعمل provider selector لجميع المصادر المسجلة المسموح بها، ولا تحوّل RoleId إلى R key في client.
5. Permission editor: grouped explicit tree، parent checkbox مستقل عن أمر تحديد الأبناء، isAllowed يمنع enable لا cleanup، احفظ diff فقط، وحماية dirty state عند تبديل الهدف/المصدر/الشركة/الفرع.
6. effective permissions: state مركزي للمستخدم الحالي والنطاق الحالي؛ nav/guards/buttons تقرأه محليًا، لا request لكل زر. cache key يتضمن session/user/company/branch مع null صريح، ولا يستخدم editor-target state.
7. عند login/logout/scope switch ألغِ requests القديمة وامسح صلاحيات النطاق السابق/علّقها حتى الجواب؛ unknown/pending ليس Allow. لا تجعل response متأخرًا يكتب فوق هدف جديد، ولا تمسح edits أحدث بعد save قديم.
8. بعد تغيير grants أو memberships أو role assignments أبطل state/cache المناسبة وأعد الجلب. لا تعد بسحب real-time بين الجلسات إذا لم توجد قناة/سياسة فعلية؛ revision ليس وحده push notification. لا تُعد grant seeding عند كل startup.
9. audit screen تستخدم controller المنفصل والفلاتر الحالية وtake، مع تمييز الفشل والنجاح والscope؛ لا totalCount أو pagination متخيلة.
10. طبّق الأسماء الجديدة لصلاحيات built-in في nav/routes/actions. read لا يكفي mutation، وإخفاء الزر UX فقط. احتفظ self-service Settings/Account منفصلًا عن إدارة arbitrary user.
11. موارد App…Ui الحالية ترث Ramsha…Ui؛ تحميل الرسائل العامة لا يستدعي endpoints إدارة. UI يدعم عربي/إنجليزي وRTL وحالات loading/empty/401/403/error/retry، ولا يعرض بيانات هدف سابق عند فشل target جديد.
12. راجع dependent modules مثل HR والتقارير والإعدادات التي تستورد Organization القديم، وروابط deep-links والـtests وgenerated clients وDI؛ لا تكتفِ بتعديل صفحة واحدة.

## 9. ما يُوثق للمالك بدل عمل migrations

بعد حذف ملفات migrations الثلاثة فقط، اكتب ملاحظة تنفيذية بالاختلافات اللازمة كي ينفذها المالك لاحقًا:
- حقل/دلالة IsBase القديم إلى IsDefault/IsSystem: قرار بيانات مقصود لا تحويل آلي يعتبرهما متساويين.
- نقل ScopedUserRoleAssignment من Identity إلى Organization وتقسيمه إلى RoleCompanyAssignments وRoleBranchAssignments حسب BranchId، مع حفظ Id/UserId/RoleId/CompanyId/BranchId/IsActive/ExpiresAtUtc ومراجعة duplicates/ownership/indexes.
- المنح القديمة R التي كانت تُستهلك scoped لا تنسخ تلقائيًا إلى RC/RCB؛ يلزم قرار مقصود للأثر الأمني، مع إبقاء R العالمي الحقيقي.
- تدقيق schema/table names الخاصة بـAppOrganizationDbContext وDepartment والسياقات المستقلة.
- دمج grant/audit model في IPermissionsDbContext، دون خسارة historical audit أو إعادة كتابة تاريخه كما لو RC/RCB كانا موجودين قديمًا.
- تغيير permission root/resource logical names إن اختاره التطبيق وآثاره على stored grants/translation overrides.

لا تنفذ تلك التحويلات ولا SQL/schema updates ولا auto-database initialization؛ مهمتك الكود والواجهة والاختبارات ووثيقة التغييرات فقط.

## 10. التحقق والتسليم

- build للمشاريع/solution والواجهة وtypecheck/lint والاختبارات المناسبة دون توليد migration.
- integration test يثبت أن خدمات رمشة Organization تحل repositories عبر AppOrganizationDbContext، وأن Department يستخدم السياق نفسه وعزل الشركة.
- اختبارات Department: unique code، parent same-company، منع cycles، منع حذف أطفال/موظفين، عدم تسريب read/write عبر شركة أخرى، وحفظ update/status/delete فعليًا.
- اختبارات roles: flags المستقلة، system protection، إنشاء user مع roles يحتاج manageRoles، global UserRole مستقل عن company/branch assignment، وانتهاء/تعطيل assignment.
- اختبارات permissions: R لا يتسرب من scoped-only assignment، RC/RCB لا fallback بينهما، U/UC/UCB حسب النطاق والعضوية، fabricated/inactive/unauthorized scope يرفض، batch atomicity، direct vs effective، self-escalation/delegation، وعدم تكرار audit.
- اختبارات UI: resolve→editor→diff save→reload، تغيير scope أثناء request، denied state، new routes/resources، وفصل session snapshot عن admin target.
- تحقق أن تعريفات built-in لا تتكرر، وأن runtime resolvers/decorators لا تسجل مرتين، وأن App resources ترث parent فعليًا ويمكنها override keys الخاصة بها دون expose server text.
- تحقق من إزالة مراجع old services/controllers/IsBase/ScopedUserRoleAssignment والـmigration files للثلاثة فقط؛ لا تحذف شيئًا مطلوبًا لتكامل ERP غير مكرر.
- إن لم تتوفر DB schema المحدثة فلا تُصلح runtime failure بتوليد migration خلاف الطلب؛ وضّح أن الاختبار المتأثر يحتاج migration المالك، وميّز الاختبارات التي شغلتها عن التي لم تشغلها.

في التسليم أعطني: شجرة المشروعين النهائية، dependencies وcontext replacement، جدول ما أزيل وما استُبدل، صفحات ومسارات UI المحدثة، resource names الجديدة، قرار management root، تقرير اختبارات حقيقي، وقائمة schema/data considerations للمالك. **أكّد صراحة أنك حذفت migrations القديمة للموديولات الثلاثة ولم تولّد أو تطبق أي migrations جديدة.**

ابدأ بفحص repo/نسخة رمشة وخطة قصيرة، ثم نفّذ دون إعادة بناء الأنظمة التي أصبحت داخل framework.
