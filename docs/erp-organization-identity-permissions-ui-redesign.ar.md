# برومبت إعادة تصميم واجهات Organization وIdentity وPermissions

انسخ النص من القسم التالي إلى Agent العامل على مستودع ERP. هذا وصف تنفيذي مبني على Controllers وعقود Ramsha الحالية، وليس طلب إنشاء شاشات شكلية ببيانات وهمية.

---

أنت مسؤول عن إعادة تصميم وتنفيذ تجربة إدارة الهوية والتنظيم والصلاحيات في ERP، بصورة احترافية وأنيقة ومتناسقة مع بقية المنتج.

## 1. الهدف وحدود العمل

أعد تنظيم الواجهات حول مهام المسؤول، وليس حول أسماء الجداول أو تفاصيل Permission Providers:

- إنشاء الحساب وإدارته.
- تحديد أين يستطيع المستخدم العمل.
- تحديد دوره داخل الشركة أو الفرع.
- تحديد ما يستطيع الدور فعله في ذلك النطاق.
- مراجعة التغييرات ونتائجها دون تضليل.

حزم/مصدر Ramsha متاحة محليًا. لا تجعل المهمة مراجعة طريقة نشر الحزم؛ ركّز على التنفيذ. افحص بنية ERP والـ clients والـ Contracts المتاحة لفهم امتداداته وأسلوب serialization، ولا تفترض أن DTOs التطبيق المشتقة مطابقة حرفيًا للأساسية.

حافظ على الخدمات والعقود الخلفية الحالية. لا تضف جداول أو migrations، ولا تحذف بيانات أو أدوارًا أو منحًا، ولا تنسخ Controllers Ramsha إلى ERP. لا تغيّر نموذج الأمان لتسهيل الواجهة. إذا احتجت endpoint غير موجود، وثّق الحاجة ولا تعرض وظيفة وهمية أو تنفّذها بتجاوز التفويض.

هذا البرومبت يغطي جميع عمليات HTTP المعلنة في Controllers الموديولات الثلاثة في المصدر الحالي. تسجيل الدخول والخروج والتسجيل واستعادة كلمة المرور تخص Account وخارج هذا الجرد. الأقسام Department وحقول ERP الإضافية تُراجع في مشروع ERP نفسه وتُحافظ عليها؛ ليست endpoints مدمجة في Organization المذكورة هنا.

## 2. المسؤوليات والنموذج الذهني

### Identity — الحساب وتعريف الدور

يمتلك حساب المستخدم وبياناته وأمانه، وتعريفات الأدوار المشتركة، وإسناد الأدوار العامة عبر Identity UserRole.

- Role مثل «محاسب» تعريف مشترك، وليس نسخة مستقلة لكل شركة.
- Identity UserRole دور عام، وليس تعيينًا داخل شركة أو فرع.
- قفل الحساب إجراء عام يؤثر على الحساب، وليس إلغاء وصول لشركة واحدة.
- `IsDefault` يجعل الدور يُضاف للمستخدمين الجدد عبر تدفق الإنشاء المعتاد؛ ليس علامة لدور خاص بالشركة ولا مزامنة رجعية لكل الحسابات.
- `IsSystem` يمنع إعادة تسمية الدور وحذفه في الخلفية. لا يمكن تعديله من DTOs العامة.
- `IsSystem` لا يعني تجميد منح الصلاحيات؛ تلك لها تفويض مستقل.

### Organization — أين يعمل المستخدم وما دوره هناك؟

يمتلك الشركات ومجموعاتها والفروع، والوصول التنظيمي العام والصريح، والوصول للفروع، وتعيينات الأدوار على مستوى الشركة أو الفرع.

الوصول وإسناد الدور شيئان منفصلان. لا تفترض أن أحدهما ينشئ الآخر، إلا في طلب إضافة عضو الذي ينسّقهما صراحةً في الخادم.

مصادر البيانات الحالية: UserCompanyAccess وUserBranchAccess وRoleCompanyAssignment وRoleBranchAssignment. خدمات CompanyMembership تجمعها وتديرها؛ لا يوجد جدول عضوية ثانٍ.

### Permissions — ماذا يُسمح له أن يفعل؟

يمتلك منح الصلاحيات للمستخدم أو الدور، عامةً أو داخل نطاق شركة/فرع، ومحررها وتقييم صلاحيات المستخدم الحالي وسجل تدقيقها.

| Provider داخلي | المعنى | التسمية المقترحة للمستخدم |
| --- | --- | --- |
| U | منحة عامة للمستخدم | صلاحيات عامة للمستخدم |
| R | منحة عامة للدور | صلاحيات الدور العامة |
| UC | منحة للمستخدم داخل شركة | منح إضافية داخل الشركة |
| UCB | منحة للمستخدم في فرع | منح إضافية داخل الفرع |
| RC | منحة للدور داخل شركة | صلاحيات دور العمل في الشركة |
| RCB | منحة للدور داخل فرع | صلاحيات دور العمل في الفرع |

لا تعرض هذه الرموز أو ProviderKey للمستخدم في المسار اليومي.

قواعد غير قابلة للتغيير:
1. R يعتمد على الأدوار العامة؛ RC/RCB يعتمدان على تعيينات Organization المستقلة. لا يوجد fallback تلقائي بينهما.
2. الدور العام لا يكفي وحده لتفعيل منح RC/RCB، والتعيين النطاقي لا يحتاج إضافة Identity UserRole عام أولًا.
3. المنح النطاقية لا تقيّد ولا تلغي المنح العامة.
4. إزالة منحة مباشرة ليست Deny؛ قد تستمر الصلاحية من مصدر آخر.
5. تفرّع شجرة الصلاحيات لا يعني توريث منح الأب إلى الأبناء.
6. الوصول التنظيمي العام ليس صلاحية إدارة Permissions العامة، وليس تلقائيًا كل صلاحيات Organization.
7. اختيار الشركة في الواجهة لا يحوّل تعديل دور عام إلى تعديل محلي داخل الشركة.

## 3. هيكل التنقل وتجربة الاستخدام

### مستوى النظام
- المستخدمون والحسابات.
- تعريفات الأدوار المشتركة وأدوار النظام العامة.
- الشركات ومجموعاتها.
- إدارة الصلاحيات المتقدمة وسجل التدقيق، لمن يملك التفويض.

### داخل الشركة المختارة
- نظرة عامة للشركة وبياناتها.
- الفروع.
- فريق العمل.
- أدوار العمل: صلاحيات الدور داخل النطاق وأعضاؤه، مع بيان أن تعريف الدور مشترك.
- الأقسام أو امتدادات ERP الموجودة دون إعادة اختراعها.

### صفحة المستخدم
- الملف الأساسي.
- الشركات والوصول وأدوار العمل.
- الأمان.
- الأدوار العامة في قسم واضح/متقدم، لا يُخلط مع أدوار العمل.

### مبادئ بصرية
- هوية بصرية موحدة، مساحات مدروسة، typography واضح، وألوان محايدة مع accent محدود.
- لا تضف charts أو بطاقات أرقام وهمية لمجرد ملء الشاشة.
- الشركة والنطاق ظاهران في العناوين وملخصات الحفظ.
- استخدم الجداول للقراءة وdrawer أو صفحة تفاصيل للعمليات المركبة.
- ضع حالات التحميل والفراغ والأخطاء ورفض التفويض ضمن التصميم، لا كإضافات أخيرة.
- RTL وعربية وإنجليزية، responsive، دعم لوحة المفاتيح وfocus وتسميات الحقول.
- لا تستخدم اللون وحده للحالة، ولا تعرض GUID بدل الاسم إلا عند غياب البيانات وفي تفاصيل ثانوية.
- حافظ على هوية المشروع الحالية؛ لا تدخل مكتبة مكونات أو نظام تصميم جديدًا دون حاجة.

## 4. اتفاقيات HTTP والبيانات

المسارات أدناه نسبية إلى أصل خادم API؛ احتفظ بـ base URL/proxy المستخدمين في المشروع.

- استخدم URL encoding لقيم roleName وpermissionName وproviderKey وغيرها عبر أدوات HTTP، ولا تركّب query strings يدويًا.
- `Q` يعني query parameters، و`B` يعني JSON body. حقول المسار مذكورة داخل `{}`.
- شكل JSON بأسماء camelCase هنا يفترض الإعداد المعتاد؛ اتبع إعداد التطبيق الفعلي.
- نجاح RamshaResult ذي القيمة يُعرض عادة كالقيمة نفسها، لا `{ value, succeeded }` ثابتًا لكل endpoint. بعض Controllers تعيد DTO مباشرة. لا تفترض envelope موحدًا؛ استخدم الـ clients وعمليات الـ unwrapping الصحيحة.
- CompanyMemberPageDto له pagination داخل الجسم. قوائم Identity والشركات والمجموعات الأساسية ليست paginated في العقود الحالية.
- لا توحِ بأن pagination أو البحث من الخادم متاحان لقائمة لا يدعمهما عقدها. client-side pagination يمكن استخدامها لقائمة محملة كاملة مع وصف صحيح؛ لا تخترع totalCount أو search endpoint.
- لا تعد المستخدم برسالة نجاح عند 401/403 أو نتيجة شبكة غير مؤكدة. اعرض أخطاء التحقق المحلية والخادمية قرب الحقول.
- لا تسجل كلمات المرور أو تحملها في query strings أو caches.

# القسم الأول: Identity

## 5. جميع endpoints المستخدمين — 15 عملية

المسار الأساسي الافتراضي: `/api/users`، بالـ routing convention وControllerName في Ramsha. لا تستخدم `/api/identity/users` دون وجود override فعلي في ERP.

في عمود الصلاحية أدناه، `users` تعني `identity:users`.

| HTTP | المسار | المدخل | الناتج/الغرض | الصلاحية |
| --- | --- | --- | --- | --- |
| GET | `/api/users` | — | قائمة TDto للمستخدمين | users |
| GET | `/api/users/{id}` | — | TDto للمستخدم | users |
| POST | `/api/users` | B: CreateUser | معرف المستخدم الجديد كنص | users:create |
| PUT | `/api/users/{id}` | B: UpdateUser | تحديث حقول DTO المدعومة | users:update |
| DELETE | `/api/users/{id}` | — | حذف حساب على مستوى النظام | users:delete |
| GET | `/api/users/{id}/roles` | — | قائمة أسماء الأدوار العامة | users |
| POST | `/api/users/{id}/roles/{roleName}` | — | إضافة دور عام بالاسم | users:manageRoles |
| DELETE | `/api/users/{id}/roles/{roleName}` | — | إزالة دور عام بالاسم | users:manageRoles |
| PUT | `/api/users/{id}/roles` | B: مصفوفة أسماء أدوار `string[]` | استبدال الأدوار العامة | users:manageRoles |
| POST | `/api/users/{id}/password/change` | B: `{oldPassword,newPassword}` | تغيير كلمة المرور مع القديمة | users:changePassword |
| POST | `/api/users/{id}/password/set` | B: `{password}` | تعيين كلمة مرور دون طلب القديمة | users:setPassword |
| POST | `/api/users/{id}/email/set` | B: `{email}` | تعيين البريد | users:setEmail |
| POST | `/api/users/{id}/username/set` | B: `{userName}` | تعيين اسم المستخدم | users:setUserName |
| POST | `/api/users/{id}/lockout` | B: `{end}` كتاريخ/ null وفق العقد | ضبط القفل | users:manageLockout |
| POST | `/api/users/{id}/unlock` | — | فك القفل | users:manageLockout |

DTOs الأساسية، وقد يشتق ERP منها:

```text
CreateUser: { username, password, email?, phoneNumber?, roles?: string[] }
UpdateUser: { phoneNumber }  // البريد والاسم لهما عمليتان مستقلتان
UserDto: { id:string, userName, email?, emailConfirmed, phoneNumber?,
           phoneNumberConfirmed, lockoutEnabled, lockoutEnd?, accessFailedCount }
```

- تضمين Roles صريحة عند إنشاء المستخدم يتطلب أيضًا `identity:users:manageRoles` بجانب صلاحية الإنشاء. لا تخفِ الأدوار في payload لتجاوز الفصل.
- Read DTO لا يحتوي password ولا IsActive عامًا. لا تخترع endpoint لتفعيل الحساب اعتمادًا على هذه العقود؛ فرّق بين القفل وكون ميزة القفل مفعّلة.
- نموذج القفل يختار تاريخًا واضحًا ويرسل UTC. لا تخترع معنى «قفل دائم» من null قبل مراجعة سلوك خدمة التطبيق.
- تعيين كلمة المرور إجراء حساس بتأكيد مناسب وإظهار/إخفاء ومدير كلمات مرور، وليس عرضًا لكلمة المرور الحالية.
- حذف الحساب ليس إزالة عضو من شركة. اجعله في إدارة النظام فقط مع شرح الأثر.

## 6. جميع endpoints تعريفات الأدوار — 5 عمليات

المسار الافتراضي: `/api/roles`. في عمود الصلاحية `roles` تعني `identity:roles`.

| HTTP | المسار | المدخل | الناتج/الغرض | الصلاحية |
| --- | --- | --- | --- | --- |
| GET | `/api/roles` | — | قائمة RoleDto كاملة | roles |
| GET | `/api/roles/{id}` | — | RoleDto | roles |
| POST | `/api/roles` | B: `{name,isDefault}` | معرف الدور الجديد كنص | roles:create |
| PUT | `/api/roles/{id}` | B: `{name,isDefault?:bool}` | تعديل تعريف الدور المشترك | roles:update |
| DELETE | `/api/roles/{id}` | — | حذف تعريف الدور | roles:delete |

```text
RoleDto: { id:string, name, isDefault, isSystem }
```

- لا تُرسل isSystem ضمن create/update؛ لا يوجد حقل عام لتعديله.
- امنع إعادة تسمية/حذف الدور النظامي في الواجهة، مع بقاء حماية الخادم.
- بعض تحديثات IsDefault مسموحة حتى للدور النظامي؛ لا تجمّد كل الصفحة اعتمادًا على isSystem.
- أسماء الأدوار تدخل في مفاتيح منح R/RC/RCB. لا تفترض أن إعادة التسمية ترحّل المنح أو الكاش تلقائيًا. إذا لزم workflow لترحيلها، وثّقه ولا تنفّذ revoke/regrant خفيًا من المتصفح.
- لا تسمِّ حذف التعريف المشترك «إزالة الدور من الشركة». إزالة تعيين مستخدم عملية مختلفة.

# القسم الثاني: Organization

## 7. جميع endpoints الشركات والفروع — 14 عملية

الاختصار `C` في الصلاحيات يعني `organization:companies`.

| HTTP | المسار | المدخل | الناتج/الغرض | الصلاحية |
| --- | --- | --- | --- | --- |
| GET | `/api/organization/companies` | — | CompanyDto[] | C |
| GET | `/api/organization/companies/{id}` | — | CompanyDetailDto | C |
| POST | `/api/organization/companies` | B: CreateCompany | CompanyDto | C:create |
| PUT | `/api/organization/companies/{id}` | B: `{code,displayName}` | CompanyDto | C:update |
| PUT | `/api/organization/companies/{id}/status` | B: `{isActive}` | CompanyDto | C:setActive |
| PUT | `/api/organization/companies/{companyId}/group` | Q: groupId | إسناد مجموعة | C:assignGroup |
| DELETE | `/api/organization/companies/{companyId}/group` | — | إزالة رابط المجموعة فقط | C:assignGroup |
| GET | `/api/organization/companies/{companyId}/branches` | — | BranchDto[] | C |
| GET | `/api/organization/companies/{companyId}/branches/{branchId}` | — | BranchDto | C |
| POST | `/api/organization/companies/{companyId}/branches` | B: CreateBranch | BranchDto | C:createBranch |
| PUT | `/api/organization/companies/{companyId}/branches/{branchId}` | B: `{code,displayName,type}` | BranchDto | C:updateBranch |
| PUT | `/api/organization/companies/{companyId}/branches/{branchId}/status` | B: `{isActive}` | BranchDto | C:setBranchActive |
| PUT | `/api/organization/companies/{companyId}/main-branch` | Q: branchId | اختيار الفرع الرئيسي لنوعه | C:setMainBranch |
| DELETE | `/api/organization/companies/{companyId}/branches/{branchId}` | — | حذف الفرع | C:deleteBranch |

```text
CompanyDto: { id, code, displayName, isActive, groupId? }
CompanyDetailDto: { id, code, displayName, isActive, group?:CompanyGroupDto, branches:BranchDto[] }
CreateCompany: { code, displayName, groupId?, branches?:CreateBranch[] }
CreateBranch: { code, displayName, type:0, isMain:false }
BranchDto: { id, companyId, code, displayName, type, isMain, isActive }
BranchType: Standard=0, Administrative=1, Warehouse=2, Sales=3
```

- code من 1 إلى 50 حرفًا ويُقص ويحوّل uppercase في الخادم؛ displayName من 1 إلى 250 حرفًا بعد القص.
- code الشركة فريد، وcode الفرع فريد داخل الشركة.
- يجب إرسال type في تعديل الفرع وisActive في طلبات الحالة صراحةً.
- لا يوجد نقل فرع لشركة أخرى من خلال Update.
- هناك فرع رئيسي بحسب النوع، لا تفترض رئيسيًا واحدًا لجميع الأنواع.
- لا يُعطّل أو يُحذف الفرع الرئيسي ولا يُغيّر نوعه قبل اختيار بديل مناسب.
- تعطيل الشركة لا يحذف فروعها أو العضويات أو البيانات، وتعطيل الفرع ليس حذفه.
- إنشاء الشركة عملية إدارة عامة، وليست عملية تتطلب اختيار شركة موجودة أولًا.
- لا يوجد endpoint لحذف الشركة. لا تضف زرًا ينادي مسارًا مخترعًا.

## 8. جميع endpoints مجموعات الشركات — 6 عمليات

`G` تعني `organization:companyGroups`.

| HTTP | المسار | المدخل | الناتج/الغرض | الصلاحية |
| --- | --- | --- | --- | --- |
| GET | `/api/organization/companyGroups` | — | CompanyGroupDto[] | G |
| GET | `/api/organization/companyGroups/{id}` | — | CompanyGroupDto | G |
| POST | `/api/organization/companyGroups` | B: `{code,displayName}` | CompanyGroupDto | G:create |
| PUT | `/api/organization/companyGroups/{id}` | B: `{code,displayName}` | CompanyGroupDto | G:update |
| PUT | `/api/organization/companyGroups/{id}/status` | B: `{isActive}` | CompanyGroupDto | G:setActive |
| DELETE | `/api/organization/companyGroups/{id}` | — | حذف مجموعة غير مستخدمة | G:delete |

```text
CompanyGroupDto: { id, code, displayName, isActive }
```

لا تخلط مجموعات الشركات مع أدوار المستخدمين أو فرق العمل. تعطيل المجموعة لا يعني تعطيل الشركات التابعة لها أو سحب صلاحياتها تلقائيًا.

## 9. جميع endpoints الوصول المباشر وbootstrap — 6 عمليات

`A` تعني `organization:access`.

| HTTP | المسار | المدخل | الغرض | الصلاحية |
| --- | --- | --- | --- | --- |
| PUT | `/api/organization/organizationAccess/global` | Q: targetUserId | منح وصول تنظيمي عام | A:manageGlobal |
| DELETE | `/api/organization/organizationAccess/global` | Q: targetUserId | سحب الوصول التنظيمي العام | A:manageGlobal |
| PUT | `/api/organization/organizationAccess/companies/{companyId}` | Q: targetUserId؛ B: SetAccess | ضبط/استبدال الوصول الصريح | A:manage |
| DELETE | `/api/organization/organizationAccess/companies/{companyId}` | Q: targetUserId | إزالة الوصول الصريح | A:manage |
| GET | `/api/organization/myOrganizationAccess/companies` | — | شركات المستخدم الحالي المتاحة | تسجيل دخول |
| GET | `/api/organization/myOrganizationAccess/companies/{companyId}/branches` | — | فروعه المتاحة | تسجيل دخول |

```text
SetAccess: { branchAccessMode, branchIds?:Guid[] }
BranchAccessMode: SelectedBranches=1, AllBranches=2
MyCompany: { id, code, displayName, isActive }
MyBranch: { id, companyId, code, displayName, isActive }
```

- استخدم bootstrap المستخدم الحالي لمنتقي الشركة/الفرع، لا تجعل تشغيل التطبيق متوقفًا على صلاحيات إدارة الشركات.
- الوصول العام لا يمنح جميع Permissions ولا يملأ companyId الحالي تلقائيًا.
- AllBranches لا يرسل branchIds محددة.
- PUT القديم يضبط القائمة، وليس عملية اتحاد إضافية آمنة تلقائيًا. فضّل تدفق Membership الجديد للتجربة اليومية والمعاينة قبل الاستبدال.

## 10. جميع endpoints تعيينات أدوار Organization — 4 عمليات

`T` تعني `organization:roleAssignments`.

| HTTP | المسار | المدخل | الناتج/الغرض | الصلاحية |
| --- | --- | --- | --- | --- |
| GET | `/api/organization/role-assignments` | Q: userId,companyId,branchId? | OrganizationRoleAssignmentDto[] | T |
| POST | `/api/organization/role-assignments` | B: CreateAssignment | OrganizationRoleAssignmentDto | T:manage |
| PUT | `/api/organization/role-assignments/{id}` | B: `{isActive,expiresAtUtc}` | OrganizationRoleAssignmentDto | T:manage |
| DELETE | `/api/organization/role-assignments/{id}` | — | إزالة التعيين فقط | T:manage |

```text
CreateAssignment: { userId, roleId, companyId, branchId?, expiresAtUtc? }
OrganizationRoleAssignmentDto:
{ id,userId,roleId,companyId,branchId?,isActive,expiresAtUtc? }
```

- غياب branchId من GET يرجع تعيينات الشركة فقط، لا جميع تعيينات الفروع.
- Update لا يغير هوية المستخدم أو الدور أو الشركة أو الفرع.
- استخدمه لإدارة دور فقط، لا لإلغاء عضوية الشركة.
- عند تفعيل OrganizationPermissions تكون هناك سياسات إدارة مفوضة وفحوص هدف إضافية داخل الخدمة؛ الـ policy الظاهرة ليست وحدها كل التفويض.

## 11. جميع endpoints العضوية وأدوار العمل الجديدة — 10 عمليات

الأساس هنا `/api/organization/companies/{companyId}`.

| HTTP | المسار النسبي | المدخل | الناتج | فحص الخدمة |
| --- | --- | --- | --- | --- |
| GET | `/members` | Q: CompanyMemberQuery | CompanyMemberPageDto | A وT |
| GET | `/members/{userId}` | — | CompanyMemberDto | A وT |
| GET | `/members/candidates` | Q: search?,take=25 | CompanyMemberUserDto[] | A:manage |
| GET | `/members/branches` | — | CompanyMemberBranchDto[] | A |
| POST | `/members` | B: AddCompanyMemberInput | نجاح دون قيمة لازمة | A:manage وتفويض الأدوار المطلوبة |
| POST | `/members/{userId}/access/preview` | B: SetAccess | CompanyMemberAccessPreviewDto | A:manage وT |
| PUT | `/members/{userId}/access` | B: UpdateCompanyMemberAccessInput | نجاح | A:manage |
| DELETE | `/members/{userId}` | — | إزالة الوصول الصريح فقط | A:manage |
| GET | `/roles` | Q: search?,take=25 | CompanyRoleOptionDto[] | T |
| GET | `/roles/{roleId}/members` | Q: branchId?,pageNumber=1,pageSize=25 | CompanyMemberPageDto | A وT |

كل DTOs التالية في Organization.Contracts، ولا تستخدم UserInfo/RoleInfo من Domain في API clients:

```text
CompanyMemberQuery:
{ pageNumber:1, pageSize:25, userId?, roleId?, branchId?,
  includeUsersWithoutMembership:false }

CompanyMemberUserDto: { id, userName?, email?, isLockedOut }
CompanyRoleOptionDto: { id, name?, isDefault, isSystem }
CompanyMemberBranchDto: { id, code, displayName, isActive }
CompanyMemberRoleDto: { assignment:OrganizationRoleAssignmentDto, roleName? }
CompanyMemberDto:
{ companyId,userId,user?:CompanyMemberUserDto,hasExplicitMembership,
  hasGlobalAccess,branchAccessMode?,branches:CompanyMemberBranchDto[],roles:CompanyMemberRoleDto[] }
CompanyMemberPageDto: { totalCount,pageNumber,pageSize,items:CompanyMemberDto[] }

AddCompanyMemberInput:
{ userId,branchAccessMode,branchIds?:Guid[],
  roles?:[{roleId,branchId?,expiresAtUtc?}] }

CompanyMemberAccessPreviewDto:
{ accessVersion,hasGlobalAccess,reducesExplicitAccess,
  potentiallyAffectedRoleAssignmentIds:Guid[] }
UpdateCompanyMemberAccessInput:
{ branchAccessMode,branchIds,expectedAccessVersion }
```

### تجربة فريق العمل

- صفحة حقيقية من الخادم، pageSize من 1 إلى 100، وترتيب ثابت حسب UserId.
- لا يوجد search نصي شامل لجدول الفريق؛ استخدم منتقي المستخدمين ثم userId. منتقيا المستخدمين والأدوار bounded search بـ take من 1 إلى 100، وليس كتالوجًا كاملًا.
- الفريق الافتراضي عضويات صريحة. لا تُدرج أصحاب الوصول العام في كل شركة.
- عرض بيانات null ممكن؛ لا تخترع أسماء.
- AllBranches يمثل بالوضع، وليس بعدد عناصر branches.
- الدور في التفاصيل قد يكون معطلًا أو منتهيًا أو محفوظًا دون وصول. لا تصفه تلقائيًا بأنه فعال.

### تجربة إضافة العضو

نموذج مختصر: المستخدم ← أين سيعمل؟ ← دوره ونطاق الدور ← خيارات انتهاء متقدمة ← مراجعة الملخص.

- أرسل POST واحدًا إلى `/members`، لا تنفذ وصولًا وأدوارًا من المتصفح كسلسلة طلبات بديلة.
- الإضافة تجمع الفروع مع الموجود وتحافظ على AllBranches، ولا تستبدل الأدوار الحالية.
- لكل تعيين فرع عنصر مستقل. لا تستخدم تعيين شركة كاختصار لعدة فروع.
- تعيين شركة يحتاج عادة AllBranches؛ وصول تنظيمي عام موجود يُحترم أيضًا. لا تتجاوز قواعد الخادم.
- التعيين المطابق النشط وغير المنتهي يبقى كما هو، بما في ذلك تاريخ انتهائه. المعطل/المنتهي يحتاج تحديثًا صريحًا وقد يرجع 409.
- لا تنشئ Identity UserRole أو Permission grants تلقائيًا.
- حد الطلب 100 تعيين مطلوب و1000 معرف فرع؛ امنع تكرار الدور/النطاق.
- بعد النجاح أعد القراءة، ولا تكرر الكتابات القديمة.
- المعاملة المشتركة المدعومة يديرها الخادم. لا تعد بذريّة قواعد بيانات مستقلة أو بضمان idempotency key غير موجود.

### تجربة تعديل الوصول

1. اقرأ التفاصيل الحالية.
2. POST preview بنفس SetAccess المقترح.
3. اعرض التقليص المحتمل والتعيينات المحتمل تأثر استخدامها وتحذير الوصول العام.
4. بعد التأكيد أرسل PUT مع expectedAccessVersion من المعاينة.
5. أي تغيير في النموذج يلغي المعاينة السابقة.
6. عند 409 أعد القراءة والمعاينة، لا تحفظ صامتًا.

المعاينة لا تحذف أدوارًا ولا تحسب الصلاحيات الفعالة. accessVersion ليست database rowversion أو قفلًا عامًا لكل الكتّاب.

### أعضاء الدور والتعيينات المحتفظ بها

- endpoint أعضاء الدور يشمل أصحاب التعيينات حتى دون عضوية صريحة، بما فيها المعطلة والمنتهية.
- غياب branchId يعني تعيين شركة فقط؛ وجوده يعني ذلك الفرع فقط.
- اعرض شارة «تعيين محفوظ — لا توجد عضوية صريحة» عند hasExplicitMembership=false.
- لا تقل «لا يملك أي وصول»؛ قد يملك hasGlobalAccess.
- قراءة أعضاء الفريق يمكنها طلب نفس التوسعة بـ roleId وincludeUsersWithoutMembership=true؛ العلم غير صالح دون roleId.
- إذا كان filter فرع فقط دون دور، يختار الوصول الصريح لذلك الفرع أو AllBranches. مع دور، يختار تعيين الدور في النطاق ولو تغير وصول الفرع لاحقًا.

### الإزالة

DELETE العضوية لا يحذف الحساب أو الدور أو المنح أو الوصول العام. استعادة الوصول قد تجعل الأدوار المحفوظة قابلة للاستخدام مجددًا. اعرض هذا قبل التأكيد. إزالة دور وحده تستخدم DELETE role-assignments.

# القسم الثالث: Permissions

## 12. جميع endpoints المنح والمحرر والكتالوج — 8 عمليات

الأساس `/api/permissions`. هنا التفويض target-aware عبر PermissionManagementAuthorize والخدمة، وليس اسم policy ثابتًا فقط.

| HTTP | المسار | المدخل | الناتج/الغرض | عملية التفويض |
| --- | --- | --- | --- | --- |
| GET | `/api/permissions` | Q: providerName,providerKey | PermissionInfo[] | ReadAssignments |
| GET | `/api/permissions/{permissionName}` | Q: providerName,providerKey | PermissionInfo | ReadAssignments |
| POST | `/api/permissions/{permissionName}` | Q: providerName,providerKey | إضافة منحة مباشرة | UpdateAssignments |
| DELETE | `/api/permissions/{permissionName}` | Q: providerName,providerKey | إزالة المنحة المباشرة | UpdateAssignments |
| PUT | `/api/permissions` | B: UpdatePermissionsRequest | تحديث الأسماء المرسلة فقط | UpdateAssignments |
| GET | `/api/permissions/providers` | — | PermissionProviderDto[] | ReadCatalog |
| GET | `/api/permissions/definitions` | — | PermissionDefinitionDto[] | ReadCatalog |
| GET | `/api/permissions/editor` | Q: providerName,providerKey | PermissionEditorDto | ReadAssignments |

```text
PermissionInfo: { name,isAssigned }
PermissionProviderDto: { name,permissionCount }
PermissionDefinitionDto:
{ name,groupName,description?,providers:string[],displayName?,groupDisplayName?,groupDescription? }
UpdatePermissionsRequest:
{ providerName,providerKey,permissions:[{name,isEnabled}] }
PermissionEditorDto: { providerName,providerKey,groups:PermissionEditorGroupDto[] }
PermissionEditorGroupDto: { name,displayName?,description?,permissions:PermissionEditorItemDto[] }
PermissionEditorItemDto: { name,displayName?,description?,isGranted,isAllowed,children:PermissionEditorItemDto[] }
```

### سلوك محرر احترافي

- لا تسأل المستخدم عن ProviderKey. صِغ المهمة «صلاحيات دور محاسب داخل شركة الأفق».
- isGranted منحة مباشرة، وليس الصلاحية الفعالة لمستخدم.
- isAllowed يحدد أهلية تفعيل المنحة لهذا provider، وليس ضمان قدرة المنفّذ على منحها؛ تفويض الخادم يبقى لازمًا.
- إذا isAllowed=false وisGranted=true، اسمح بمحاولة إزالة المنحة القديمة وفق التفويض، ولا تحبس checkbox في وضع لا يسمح بإزالتها.
- isEnabled=false يزيل المنحة فقط، وليس حظرًا يتغلب على مصادر السماح الأخرى.
- الأسماء غير المرسلة إلى PUT لا تتغير. أرسل التغييرات المطلوبة فقط؛ حد القائمة 1 إلى 1000 عنصر.
- لا تمنح الأبناء تلقائيًا بسبب اختيار الأب. يمكن إجراء تجميعي واضح يختار عناصر محددة مسموحة، لكن لا تخترع توريثًا.
- شجرة منظمة ومجموعات مترجمة، بحث، وصف، وعدّاد تغييرات ومراجعة قبل الحفظ.
- بعد فشل الحفظ لا تفقد التغييرات ولا تعرض نجاحًا كاذبًا.
- أبقِ دعم endpoints الفردية القديمة حيث يحتاجها التطبيق، ولا تحذفها من الخلفية.

## 13. جميع endpoints حل الأهداف — 3 عمليات

| HTTP | المسار | المدخل | الناتج | التفويض |
| --- | --- | --- | --- | --- |
| GET | `/api/permissions/targets/options` | Q: search? | PermissionTargetOptionsDto | ReadCatalog |
| GET | `/api/permissions/targets/companies/{companyId}/branches` | — | PermissionTargetBranchOptionDto[] | ReadCatalog |
| POST | `/api/permissions/targets/resolve` | B: ResolvePermissionTargetRequest | ResolvedPermissionTargetDto | ReadCatalog ثم فحوص الهدف |

```text
ResolvePermissionTargetRequest:
{ providerName,userId?,roleId?,roleName?,companyId?,branchId? }
PermissionTargetOptionsDto:
{ users,roles,companies,manageableProviders:string[],hasGlobalPermissionManagement }
UserOption: { id,userName,email?,isLockedOut }
RoleOption: { id,name,isDefault,isSystem }
CompanyOption: { id,code,displayName,canManageAllBranches }
BranchOption: { id,companyId,code,displayName }
ResolvedPermissionTargetDto:
{ providerName,providerKey,displayName,secondaryLabel?,userId?,roleId?,roleName?,
  isDefaultRole?,isSystemRole?,isTargetLockedOut?,hasTargetScopeMembership?,
  companyId?,companyCode?,companyName?,branchId?,branchCode?,branchName?,
  isAllBranches,isGlobalScope,isSharedRole,canRead,canUpdate }
```

- استخدم الخادم لحل المفاتيح لكل U/R/UC/UCB/RC/RCB؛ لا تركّب الصيغ في JavaScript.
- R يعتمد اسم الدور الفعلي exact، وليس RoleId أو اسمًا محوّل الحالة من الواجهة.
- استخدم manageableProviders وcanRead/canUpdate لبناء الخيارات والقراءة فقط؛ هذه تلميحات من الخادم ولا تلغي التحقق عند الحفظ.
- تغيير المستخدم/الدور/الشركة/الفرع/نوع الهدف يُبطل الهدف المحلول ومحرره.
- قبل الحفظ أعد تأكيد الهدف، ولا تحفظ إذا تغيّر النموذج أثناء التأكيد.
- لا تفرض صلاحيات إدارة Identity/Organization إضافية لملء منتقي الصلاحيات إذا كانت Target Options توفر البيانات المفوضة بالفعل.

## 14. جميع endpoints الصلاحيات الفعالة — عمليتان

| HTTP | المسار | المدخل | الناتج | التفويض |
| --- | --- | --- | --- | --- |
| GET | `/api/permissions/effective` | Q: companyId?,branchId? | EffectivePermissionsSnapshotDto | المستخدم الحالي المصادق عليه |
| POST | `/api/permissions/effective` | B اختياري: EffectivePermissionsRequest | EffectivePermissionsSnapshotDto | المستخدم الحالي المصادق عليه |

```text
EffectivePermissionsRequest: { companyId?,branchId?,permissions?:string[] }
EffectivePermissionsSnapshotDto:
{ userId,companyId?,branchId?,scopeMode,revision,generatedAtUtc,
  evaluatedPermissions:string[],grantedPermissions:string[],effectiveRoles:string[],
  canManagePermissions,manageableProviders:string[],declaredPermissions:string[] }
```

- تستخدم للمستخدم الحالي فقط؛ لا يوجد هنا endpoint عام لتقييم مستخدم آخر.
- لا تشترط صلاحيات إدارة Permissions لتحميل صلاحيات الجلسة وتشغيل القوائم.
- قد يستخدم الطلب X-Company-Id وX-Branch-Id عند غياب نطاق صريح. مع شركة صريحة دون فرع، لا ترث فرعًا قديمًا من headers.
- headers المشوهة قد ترفض الطلب حتى مع وجود حقول أخرى؛ لا ترسل GUID فارغًا أو النص null أو عدة قيم.
- عند تبديل النطاق، ألغِ نتائج الطلب السابق وأعد تحميل الصلاحيات. اربط الكاش بالمستخدم والنطاق والـ revision حيث يلائم العقد.
- لا تعتبر كل declaredPermissions ممنوحة؛ استخدم grantedPermissions للقرار المناسب.

## 15. endpoint سجل التدقيق — عملية واحدة

| HTTP | المسار | المدخل | الناتج | التفويض |
| --- | --- | --- | --- | --- |
| GET | `/api/permissionAuditLogs` | Q: PermissionAuditLogFilter | PermissionAuditLogDto[] | ReadCatalog وفحوص رؤية السجل |

```text
PermissionAuditLogFilter:
{ providerName?,targetUserId?,targetRoleId?,companyId?,branchId?,take:50 }
PermissionAuditLogDto:
{ id,timestampUtc,actorUserId?,actorUserName?,operation,providerName?,providerKey?,
  targetUserId?,targetRoleId?,targetRoleName?,companyId?,branchId?,changesJson?,
  succeeded,errorCode?,errorMessage? }
```

- هذا مسار مستقل، لا تستخدم `/api/permissions/audit` أو alias قديمًا.
- العقد محدود بـ take، وليس pageNumber/totalCount أو cursor غير موجود.
- اعرض المنفّذ والهدف والنطاق والنتيجة والتوقيت والتغييرات عند توفرها.
- تعامل مع changesJson كبيانات غير موثوقة: عرض نصي/JSON آمن، لا HTML قابل للتنفيذ.
- لا تعرض providerKey كعنوان رئيسي ولا تفترض أن كل اسم/تفصيل متاح دائمًا.

## 16. قواعد التفويض التي يجب أن يحترمها التصميم

- PermissionManagementAuthorizer يفحص المنفّذ والهدف والنطاق والتغييرات، لا مجرد الشركة المختارة في الجلسة.
- الأسماء الافتراضية: `permissions` و`permissions:manage` و`permissions:manageGlobal` و`permissions:manageRoleAssignments`، وقد يغيّر التطبيق الجذر. استخدم بيانات القدرات والخادم بدل hard-code وحده.
- تعديل منح U وR العامة يحتاج سلطة الإدارة العامة؛ لا يكفي تفويض شركة.
- في التنفيذ الحالي تُفحص ManageGlobal كمنحة U مباشرة، وليس بمجرد اسم Role مثل Admin.
- المسؤول المفوض لا يمنح ما لا يمتلكه في النطاق، ولا الصلاحيات المحجوزة للإدارة العامة.
- توجد حماية من المنح الذاتية وإضافة صلاحيات إلى دور يحمله المنفّذ، ومن إنشاء/تفعيل تعيين دور للنفس؛ لا تتجاوزها بمسار آخر ولا تفترض أن ManageGlobal يلغي كل قواعد self-escalation.
- إسناد دور جاهز لا يُستخدم للالتفاف على سقف منح الصلاحيات.
- الوصول للنطاق وحالة الحساب والشركة والفرع جزء من التقييم بحسب العملية؛ بعض الإزالات مسموحة لتنظيف منح قديمة دون شروط الإضافة نفسها.
- إدارة عضوية الشركة تتطلب صلاحيات Access الحالية أيضًا؛ امتلاك تفويض Permissions لا يمنحها ضمنيًا.
- فشل تفويض الخادم يجب أن يظهر بوضوح حتى لو كانت أزرار الواجهة متاحة قبل التحديث.

## 17. التدفقات المطلوبة من البداية للنهاية

### أ. تجهيز حساب ثم إلحاقه بالشركة
1. إنشاء الحساب في Identity، دون دور عام غير مقصود.
2. فتح «إضافة عضو» للشركة أو رابط واضح من الحساب.
3. اختيار الوصول والدور والنطاق.
4. إرسال طلب Membership واحد.
5. تحديث القائمة والتفاصيل بعد النجاح، مع توضيح إن كان الحساب أُنشئ لكن إلحاقه بالشركة لم ينجح. لا تدّعِ ذرّية بين طلب إنشاء الحساب وطلب العضوية.

### ب. جعل أحمد محاسبًا في شركة A فقط
- عضوية/وصول مناسب للشركة أو الفروع.
- Organization Role Assignment في النطاق المقصود.
- منح دور محاسب في الشركة عبر RC أو الفرع عبر RCB.
- لا تمنحه R عامًا كاختصار ثم توهم المسؤول بأنه محصور في A.

### ج. إدارة صلاحيات دور داخل شركة
- الدور ونطاق التعديل ظاهران.
- Target Resolver ثم Editor ثم مراجعة Changes ثم PUT.
- تبويب الأعضاء يستخدم endpoint الشركة/الدور، لا بحثًا في جميع المستخدمين من المتصفح.

### د. تقليل وصول عضو أو إزالة دور
- تقليل الوصول يستخدم preview ونسخة اللقطة.
- إزالة الدور تستخدم assignment id.
- إلغاء الوصول لا يحذف الحساب أو الأدوار؛ اعرض أثر الاستعادة المحتمل.

## 18. خطة التنفيذ المطلوبة

1. جرد صفحات ERP والروابط والـ clients الحالية وإسنادات Identity القديمة النطاقية.
2. اقترح information architecture قصيرة وwireframes نصية للتدفقات الأساسية، ثم نفّذ دون الاكتفاء بالاقتراح.
3. ضع API clients typed وعزلًا واضحًا بين account/role/access/assignment/grants.
4. استبدل الاستخدام القديم للتعيينات النطاقية في Identity بـ Organization، دون حذف إدارة UserRole العامة.
5. نفّذ تصميمًا موحدًا للموديولات الثلاثة والتنقل المتبادل بينها.
6. حافظ على URLs الوظيفية المهمة، أو قدّم redirects لروابط الواجهة عند تغييرها؛ لا تضف aliases API أو تغيّر عقود الخلفية بلا طلب.
7. لا تجعل كل endpoint صفحة مستقلة؛ اجمع العمليات المتعلقة بمهمة واحدة مع احترام صلاحيات كل عملية.
8. لا تلمس startup seeding أو provisioning أو Consumers المحاسبة/المخزون ضمن إعادة تصميم الواجهة.

## 19. الاختبارات ومعايير القبول

- تغطية وظيفية لكل مجموعة endpoints أعلاه؛ أي عملية مؤجلة تُوثّق بسبب واضح.
- مستخدم عادي يستطيع bootstrap وتبديل نطاقه دون صلاحيات إدارة.
- المستخدمون والأدوار العامة لا يختلطون بعضوية الشركات وتعيينات الفروع.
- الأدوار النظامية محمية، وIsDefault لا يُعرض كترقية لكل المستخدمين الحاليين.
- pagination حقيقي للفريق وأعضاء الدور، دون N+1 أو تحميل شامل لتجميعهما.
- أصحاب التعيينات المحفوظة دون عضوية ظاهرون في أعضاء الدور، لا أعضاء صريحون تلقائيًا.
- إضافة عضو بطلب واحد، ومعاينة صحيحة لتعديل الوصول ومعالجة 409.
- تغير النطاق أو الهدف يبطل البيانات/المعاينة القديمة، وطلبات متأخرة لا تكتب فوق الحالة الجديدة.
- لا فقد للتغييرات غير المحفوظة دون تنبيه.
- محرر الصلاحيات يفرّق المنح المباشرة عن الصلاحيات الفعالة، ويدعم إزالة المنح القديمة غير المؤهلة.
- 400/401/403/404/409 وفشل الشبكة وحالات الفراغ/التحميل مدعومة.
- أسرار الحساب لا تظهر في URLs أو logs أو caches.
- RTL، keyboard navigation، focus، responsive وتسميات الحقول مدعومة.
- أي failing tests يُفحص مصدرها؛ لا تُسمّى سابقة دون دليل.

## 20. التسليم

نفّذ على فرع ERP الحالي وفق تعليمات مستودعه، ولا تعمل على مستودع Ramsha بدلًا منه.

شغّل build والاختبارات وlint المتاح، وقدّم:
- الشاشات والتدفقات المكتملة فعليًا، مع لقطات إن أمكن.
- مصفوفة تغطية endpoints: ما الشاشة/الإجراء الذي يستخدم كل عملية، أو سبب إبقائها كخيار متقدم/غير مستخدم.
- الملفات والعملاء والروابط القديمة التي استُبدلت.
- نتائج التحقق الفعلية وما لم يمكن تشغيله.
- الفجوات المتبقية المحددة، دون ادعاء نجاح وظائف غير مدعومة.

النتيجة المطلوبة: تجربة ERP متماسكة، سهلة لمسؤول غير تقني، وتحافظ على حقيقة النطاق والتفويض وآثار كل إجراء؛ ليست واجهات CRUD منفصلة أو تجميلًا بصريًا يخفي تعقيدًا غير معالج.
