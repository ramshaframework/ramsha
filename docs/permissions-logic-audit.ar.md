# مراجعة منطق الصلاحيات

> هذه مراجعة سابقة لتنفيذ branch overrides. تم لاحقًا تعديل علاقة RC/RCB وUC/UCB؛ المرجع الأحدث لهذا السلوك هو `permission-branch-overrides.md`. بقية الملاحظات لم تُحل تلقائيًا بهذا التغيير.

## نطاق المراجعة وحدودها

- المراجعة على شجرة العمل الحالية لمستودع Ramsha، لا على مستودع ERP ولا على نسخة منشورة.
- فُحص احتساب المنح U/R/UC/UCB/RC/RCB، والتفويض الإداري، وتعيينات Organization، وكاش الطلب، وتكامل JWT وIdentity، وعينات الاختبارات ذات الصلة.
- توجد تعديلات كثيرة سابقة في شجرة العمل؛ لم تُعدّل ملفات التنفيذ أو تُحذف أو تُسترجع خلال هذه المراجعة.
- تعذر تشغيل الاختبارات: `dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --no-restore --filter 'FullyQualifiedName~Permission|FullyQualifiedName~ScopedRole|FullyQualifiedName~CompanyMembership'` انتهى بكود 127 لأن `dotnet` غير مثبت.
- رُصدت 129 عبارة Fact/Theory في 21 ملف اختبار مختار متعلق بالصلاحيات والإسنادات والعضويات. هذا جرد ثابت وليس عدد اختبارات ناجحة أو عدد حالات بعد توسيع Theory.
- النتائج أدناه مراجعة مصدر وليست إثبات استغلال بطلب HTTP أو شهادة سلامة شاملة.

## الحكم المختصر

لا يمكن اعتماد عبارة «كل منطق الصلاحيات يعمل تمامًا» حاليًا. توجد حمايات جيدة، لكن هناك فجوات في الجلسات العامة وعقود فاحص الصلاحيات، إضافة إلى اختلاف مؤكد بين تدفق الواجهة المقترح سابقًا وبين دلالة RC/RCB الفعلية.

## النتائج مرتبة بالأولوية

### 1. مرتفعة: إزالة الدور العام لا تسحب صلاحياته من JWT قائم تلقائيًا

المواضع:
- `src/framework/security/Ramsha.Authorization/Permissions/ClaimsRolePermissionKeyProvider.cs:10`
- `src/framework/security/Ramsha.Authorization/Permissions/RolePermissionValueResolver.cs`
- `src/modules/identity/Ramsha.Identity.Application/Users/RamshaIdentityUserService.cs:209`
- `src/modules/identity/Ramsha.Identity.Domain/Users/RamshaIdentityUserManager.cs`، الدالة SetRolesAsync.
- `src/modules/account/Ramsha.Account.Auth.JwtAuth/AccountJwtAuthModule.cs:76-89`

المسار الافتراضي لـ R يقرأ أسماء الأدوار من claims المصادقة، وليس من عضويات Identity الحية. إزالة الدور/استبدال الأدوار في الخدمات المفحوصة لا تصدر تحديث SecurityStamp صريحًا. تحقق JWT يفحص SecurityStamp، لكنه لا يعيد بناء claims الأدوار.

سيناريو التحقق المطلوب: إصدار token لمستخدم يحمل دورًا عامًا ومنحة R، ثم إزالة الدور من قاعدة البيانات، وإعادة استدعاء endpoint محمي بنفس token مع إبقاء منحة الدور. مسار الكود يسمح باستمرار منحة R من claim القديم ما دام token صالحًا ولم يتغير stamp لسبب آخر.

الأثر: لا ينبغي أن تعرض الواجهة إزالة الدور العام وكأنها سحب فوري مؤكد للصلاحيات من الجلسات القائمة.

التوصية: تحديد سياسة سحب واضحة؛ إبطال الجلسات عند تغييرات العضويات العامة أو توفير مصدر أدوار حي قابل للكاش مع إبطال مضبوط. يلزم اختبار JWT تكاملي قبل اعتماد الإصلاح. تخصيص المضيف لمصدر الأدوار أو إبطال الجلسات قد يغيّر النتيجة.

### 2. مرتفعة: القفل لا يُفرض على منح U/R بنفس صرامة المنح النطاقية

المواضع:
- `src/framework/security/Ramsha.Authorization/Permissions/PermissionChecker.cs:16-49`
- `src/framework/security/Ramsha.Authorization/Permissions/UserPermissionProviderResolver.cs:10-19`
- `src/framework/security/Ramsha.Authorization/Permissions/RolePermissionValueResolver.cs`
- `src/modules/identity/Ramsha.Identity.Application/Users/RamshaIdentityUserService.cs:313`
- `src/modules/account/Ramsha.Account.Auth.JwtAuth/AccountJwtAuthModule.cs:76-89`
- للمقارنة: `src/modules/permissions/Ramsha.Permissions.Application/EffectivePermissions/EffectivePermissionsService.cs:42-45`

تعيين LockoutEnd لا يبطل token صراحةً في المسار المفحوص. فاحص الصلاحيات وU/R لا يسألون عن حالة القفل، والتحقق من SecurityStamp في JWT ليس تحققًا من LockoutEnd. بالمقابل، الخدمة الفعالة والمنح النطاقية وإدارة Permissions تفحص حالة المستخدم.

سيناريو التحقق المطلوب: مستخدم لديه token صالح ومنحة U أو R، يُقفل حسابه لاحقًا، ثم يستدعي بنفس token endpoint عاديًا يعتمد على PermissionAuthorizationHandler. قد يستمر السماح، بينما effective/إدارة الصلاحيات ترفض المستخدم نفسه.

التوصية: إذا كان القفل الإداري يعني إيقاف الجلسات القائمة، يجب فرض ذلك عند التحقق من الجلسة أو عبر حارس نشاط موحد مناسب لحدود الموديولات. إن كان المقصود منع تسجيل الدخول الجديد فقط، فيجب التصريح بذلك بدل اعتبار القفل تعطيلًا فوريًا للحساب. لا يُفترض أن كل endpoint قابل للتجاوز؛ النتيجة تعتمد على حماياته الإضافية وتخصيص المضيف.

### 3. متوسطة: فاحص الصلاحيات المباشر لا يرفض principal غير المصادق عليه بصورة مستقلة

المواضع:
- `src/framework/security/Ramsha.Authorization/Permissions/PermissionChecker.cs:18-20`
- `src/framework/security/Ramsha.Authorization/Permissions/UserPermissionProviderResolver.cs:12-18`
- الحماية الخارجية الموجودة: `src/framework/security/Ramsha.Authorization/PermissionAuthorizationHandler.cs`

الفاحص يكتفي بوجود NameIdentifier، وU يقرأ معرف المستخدم دون فحص IsAuthenticated. لذلك يمكن لاستدعاء الخدمة مباشرة بــ ClaimsIdentity بلا authenticationType، لكنها تحتوي معرف مستخدم ذي منحة U، أن يحصل على true.

هذا ليس دليلًا على تجاوز HTTP عام؛ الـ handler الافتراضي يفحص المصادقة. لكنه يجعل عقد IPermissionChecker غير آمن للاستخدام المستقل في خدمات أو handlers مخصصة.

التوصية: فحص principal المصادق عليه داخل الفاحص، مع سياسة متسقة لاختيار الهوية عند تعدد identities، وإضافة اختبار يرفض principal مجهولًا يحمل NameIdentifier.

### 4. متوسطة: عدم اتساق دعم sub بين effective والفاحص المركزي

المواضع:
- `src/modules/permissions/Ramsha.Permissions.Application/EffectivePermissions/EffectivePermissionsService.cs:42` واستخدام PrincipalUserIdHelper.
- `src/modules/organization/Ramsha.Organization.Permissions/ScopedRolePermissionValueResolvers.cs` يقبل NameIdentifier أو sub.
- `src/framework/security/Ramsha.Authorization/Permissions/PermissionChecker.cs:18-20` يقبل NameIdentifier فقط.
- `src/framework/security/Ramsha.Authorization/Permissions/UserPermissionProviderResolver.cs` يستخدم FindUserId ذي claim القياسي.

عند استخدام principal مصادق عليه يحمل sub فقط، مثل بعض إعدادات تعطيل inbound claim mapping، يمكن للخدمة الفعالة التعرف على المستخدم والتحقق من وصوله، لكن الفاحص يرفض جميع الصلاحيات قبل تشغيل resolvers.

التوصية: توحيد استخراج معرف المستخدم مع الحفاظ على دعم المعرفات غير Guid في نواة Authorization العامة. يلزم اختبار مستقل لـ sub-only وتكامل مع إعداد JWT المستخدم فعلًا.

### 5. متوسطة: منح الدور مربوطة بالاسم وتبقى بعد إعادة التسمية والحذف

المواضع:
- `src/modules/permissions/Ramsha.Permissions.Shared/ScopedPermissionKey.cs:127` ومفاتيح R.
- `tests/Ramsha.Tests/PermissionRoleLifecycleTests.cs:193`، الاختبار الذي يتعمد إبقاء R/RC/RCB بعد تغيير الاسم وحذف الدور.

هذا سلوك حالي مقصود في الاختبارات، لا فشل اختبار مثبت. لكنه مخاطرة دورة حياة: إعادة تسمية الدور تفصل اسمه الجديد عن منح الاسم القديم، وإنشاء دور جديد بالاسم القديم قد يعيد تفعيل المنح المحفوظة عند وجود العضويات/التعيينات المناسبة. في R توجد أيضًا مشكلة claims الاسم القديم في الجلسات القائمة.

التوصية: اعتماد سياسة صريحة ومتوافقة رجعيًا قبل أي تعديل: ثبات الاسم التقني مع اسم عرض مستقل، أو ترحيل/تنظيف ذري آمن، أو منع إعادة استخدام الأسماء المؤرشفة. لا تُرحّل أو تحذف المنح تلقائيًا دون قرار واختبارات.

### 6. متوسطة: overload معلن لكنه غير منفذ

الموضع:
- `src/framework/security/Ramsha.Authorization/Permissions/PermissionChecker.cs:11-13`

الدالة `IsAssignedAsync(string name)` موجودة في IPermissionChecker لكنها ترمي NotImplementedException. البحث في src لم يظهر استدعاء إنتاجيًا لها غير تعريفها حاليًا، ولذلك ليست دليلًا على تعطل المسار الحالي ذي principal، لكنها فخ تكامل لأي مستهلك يستخدم العقد المعلن.

التوصية: تنفيذها عبر principal accessor مناسب أو توضيح عدم دعمها/إهمالها بأسلوب متوافق رجعيًا. لا تحذف API قديمة اعتباطيًا.

## تصحيح مهم للشرح واقتراح الواجهة السابق

المواضع:
- `src/modules/permissions/Ramsha.Permissions.Application/Caching/ScopedPermissionEvaluationCache.cs:121-131`
- `src/modules/organization/Ramsha.Organization.Permissions/ScopedRolePermissionValueResolvers.cs:30-32`
- `src/modules/organization/Ramsha.Organization.Domain/OrganizationRoleAssignmentReader.cs`
- `tests/Ramsha.Tests/PermissionRoleLifecycleTests.cs:164` وما يليها.

المنطق الحالي يفصل مصادر الإسناد:

| الإسناد الموجود | المنح التي يستهلكها في هذا المسار |
|---|---|
| Identity UserRole عام | R |
| RoleCompanyAssignment | RC |
| RoleBranchAssignment | RCB |

في طلب فرع، RC يبحث عن تعيينات الشركة فقط عبر GetCompanyRolesForBranchAsync، ولا يجمع معها تعيينات الفرع. RCB يبحث عن تعيينات الفرع فقط.

بالتالي:
- تعيين دور شركة مع وصول مناسب يمكنه استهلاك RC في الفروع المتاحة.
- تعيين دور فرع فقط لا يحصل على RC تلقائيًا.
- تعيين دور شركة وحده لا يحصل على RCB تلقائيًا.
- RC وRCB ليسا وراثة تلقائية بسبب تطابق اسم الدور.

لذلك الاقتراح السابق: «أدِر الصلاحيات كلها عبر RC، وعند اختيار فروع معينة أنشئ تعيينات فروع» لا يعمل كما وُصف مع المصدر الحالي. هذا اختلاف دلالة/منتج مؤكد، وليس بذاته ثغرة تجاوز.

يوجد أيضًا تحقق في OrganizationRoleAssignmentService.ValidateTarget يطلب AllBranches عند إنشاء تعيين شركة، لذلك لا يكفي تحويل تعيينات الفروع إلى تعيين شركة لمستخدم SelectedBranches. الاحتفاظ بتعيين شركة بعد تقليل الوصول حالة مختلفة عن السماح بإنشائه ابتداءً.

أي تبسيط يجب أن يختار صراحةً بين الحفاظ على الفصل الحالي وعرضه بصورة مفهومة، أو تعديل دلالات الاستهلاك/الإسناد والتفويض واختبارها معًا. توسيع RC ليشمل تعيينات الفروع تغيير أمني، وليس تعديل UI بسيطًا.

## حمايات موجودة في المصدر

هذه نتائج قراءة، وليست ادعاء نجاح اختبارات تشغيلية:

- تعيينات Organization تُصفّى بحسب IsActive وExpiresAtUtc.
- الوصول يفحص نشاط الشركة والفرع وملكية الفرع للشركة.
- المنح النطاقية تفحص نشاط المستخدم ووصوله قبل منح Allow.
- المفاتيح المركبة تتحقق من الصيغة القانونية، وأسماء الأدوار المركبة مشفرة بطول يمنع التباس الفواصل.
- التفويض الإداري يستهدف المورد ونطاقه، ولا يعتمد فقط على headers الجلسة.
- توجد حماية من المنح الذاتية وتفعيل/إنشاء تعيين دور للنفس.
- المدير المفوض يمر بسقف تفويض للمنح ولإسناد الأدوار في المسارات المفحوصة.
- تحديث المنح يتحقق من القائمة قبل الكتابة، ويستخدم UoW معاملاتيًا مستقلًا، ولا يعدل الأسماء غير المرسلة.
- الخدمة الفعالة تقرأ صلاحيات المستخدم الحالي فقط، وتفحص الوصول المطلوب.
- كاش تقييم المنح scoped، وتوجد آليات إبطال بعد تغييرات المنح والتنظيم.

## اختبارات مطلوبة قبل الاعتماد

1. سحب الدور العام مع إعادة استخدام token قديم.
2. قفل الحساب مع token قائم ومنح U وR، ومقارنة effective بــ endpoint محمي فعليًا.
3. رفض principal غير مصادق عليه يحمل معرفًا ذا منحة U.
4. دعم/رفض موحد لـ sub-only وفق العقد المتفق عليه.
5. مصفوفة تعيينات الشركة/الفرع مقابل RC/RCB مع تغير الوصول والتعطيل والانتهاء.
6. تغيير اسم الدور، حذفه وإعادة إنشاء الاسم، والجلسات القديمة.
7. منع التصعيد الذاتي وسقف التفويض، بما في ذلك تغيير المنح/الإسنادات بالتزامن.
8. الفشل أثناء الحفظ والـ commit، والتراجع وإبطال الكاش في عمليات متتالية داخل نفس الطلب.
9. تشغيل اختبارات Permissions وOrganization وIdentity الحالية ثم كامل الحزمة، وعلى موفر قاعدة البيانات الفعلي إضافة إلى SQLite إن كان مستخدمًا في الاختبارات.

## ترتيب العمل المقترح

1. تحديد وإصلاح سياسة سحب الجلسات/الأدوار العامة والقفل.
2. توحيد عقد الفاحص واستخراج هوية المستخدم.
3. حسم دلالة RC مع تعيينات الفروع قبل متابعة واجهة التبسيط.
4. حسم دورة حياة أسماء الأدوار والمنح القديمة دون كسر التوافق.
5. تنفيذ اختبارات انحدار وتشغيلها؛ بعدها فقط إصدار حكم جاهزية.

لم تُنفذ إصلاحات ضمن هذه المراجعة، ولم يُعلن نجاح build أو اختبارات.
