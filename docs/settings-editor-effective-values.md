# Settings Editor والقيمة الفعّالة ومصدرها

## إضافات متوافقة

```csharp
context.ConfigureSetting("Ui:Theme", setting => setting
    .ShowInSettingsEditor() // الافتراضي true
    .Editor("theme"));     // الافتراضي null: المحرر الحالي
```

يمكن استخدام نفس الدوال عند تعريف الإعداد لأول مرة. لا حاجة لإعادة تعريفه
أو تغيير نوعه من string، ولا توجد جداول أو migrations جديدة.

- `ShowInSettingsEditor` للعرض فقط. لا يؤثر في `ExposeToClient` أو `Providers`
  أو صلاحيات read/write/reset.
- `false` يستبعد الإعداد من `GetEditorAsync` ومجموعاته وأعدادها، ولا يمنع
  واجهة متخصصة من قراءة التعريف أو تعديل الإعداد إذا أجاز الباك ذلك.
- APIs التعريفات والمجموعات العامة تحتفظ بسلوكها السابق وتعيد metadata الظهور.
- `Editor` مفتاح رمزي في registry العميل، وليس مكوناً أو كوداً ينفذه السيرفر.
  الإطار لا يحتوي على محررات theme/shortcuts الخاصة بالـERP.
- المحرر غير المعروف: واجهة للقراءة فقط ورسالة بأن المحرر غير متاح؛ **لا تحوله
  تلقائياً إلى حقل JSON/string قابل للتعديل**. reset يمكن عرضه حسب `CanReset`.
  `CanEdit` هو تفويض السيرفر، وليس دليلاً على توفر مكون التحرير في العميل.
- لا تخفِ مجموعة Ui:Preferences كلها؛ سجل محرراتها في العميل ليتم تحريرها
  على مستويات G/Company/Branch/U التي تسمح بها السياسة.

تتوفر نصوص UI عامة بالعربية والإنجليزية لعدم توفر المحرر، والقيمة الفعّالة،
والمصدر غير المعروف، والتحذير بأن override يستبدل الكائن كاملاً.

## API الهدف الإداري

```http
GET /api/settings/Ui:Theme/effective?providerName=G
GET /api/settings/Ui:Theme/effective?providerName=Company&providerKey={companyGuid}
GET /api/settings/Ui:Theme/effective?providerName=Branch&providerKey={companyGuid}:{branchGuid}
GET /api/settings/Ui:Theme/effective?providerName=U&contextProviderName=Branch&contextProviderKey={companyGuid}:{branchGuid}
GET /api/settings/Ui:Theme/effective?providerName=U&contextProviderName=G
```

أو مباشرة عبر `ISettingsService.GetEffectiveAsync` مع `SettingEffectiveContext`.
نفس التفويض يجري في الاستدعاء المباشر، وليس في HTTP فقط.

| الهدف | سلسلة المصادر |
|---|---|
| G | G → C → M |
| Company | Company → G → C → M |
| Branch | Branch → Company التابعة له → G → C → M |
| U مع Branch | U → Branch → Company → G → C → M |
| U مع Company | U → Company → G → C → M |
| U مع G | U → G → C → M |

`C` هو Configuration و`M` هو default التعريف. يطبق الحل قائمة `Providers`
كما في runtime، ويحترم ترتيب C/M المسجل. لا يغير ترتيب runtime الحالي.
مع إضافة Organization.Settings يكون ترتيب runtime الافتراضي:
`U → Branch → Company → G → C → M`.

**سياق U مطلوب صراحة حتى عند وجود override.** اختيار G يعني عدم استخدام منظمة.
لا نقرأ شركة المسؤول النشطة أو فرعه لتخمين السياق. الأهداف غير U لا تقبل سياقاً
إضافياً. يرفض الباك السياقات غير المدعومة أو غير المصرح بها قبل قراءة القيم.

مع Organization.Settings، يبقى U شخصياً وغير سري وUserEditable حتى للمدير العام.
يجب أن تكون الشركة/الفرع في السياق نشطين، وأن يتبع الفرع الشركة، وأن يملك المتصل
وصولاً تنظيمياً للسياق. قراءة القيمة الموروثة الشخصية لا تتطلب صلاحية إدارة
إعدادات الشركة؛ الوصول للسياق وحق قراءة الإعداد الشخصي مطلوبان.

### الاستجابة

- `ProviderName/ProviderKey`: الهدف المطلوب بعد التطبيع.
- `Found`: هل وجدت قيمة مؤهلة، وقد يكون default مصدراً موجوداً حتى بقيمة null.
- `EffectiveValue`: أول قيمة مؤهلة كاملة، لا دمج لحقول JSON.
- `Source`: اسم المصدر ومفتاحه إن كان معروفاً ومسموحاً بإظهاره.
- `HasOverride/OverrideValue`: القيمة المباشرة للهدف فقط.
- `CanEdit/CanReset`: قرارات الباك الحالية، بما فيها mutation guards.
- `IsSecret`: السرية. للقيم السرية لا يجري فك التشفير أو حل الوراثة؛ تبقى
  `Found/EffectiveValue/OverrideValue/Source` بقيمة null. وجود override يبقى متاحاً
  للهدف المصرح به كما في محرر الإعدادات السابق.

false و0 والسلسلة الفارغة قيم موجودة. reset يحذف override ويعيد الوراثة.
القيمة Ui:Theme أو Ui:Shortcuts هي **كائن كامل**: تخصيص المستخدم لا يحتفظ تلقائياً
بحقول كائن الشركة. يجب على العميل عرض هذا التحذير بوضوح.

### سياسة كشف المصدر

حق قراءة الهدف يشمل افتراضياً قراءة قيمته الموروثة غير السرية ومصدرها، ولا يمنح
حق تعديل المصدر أو استعراض باقي إعداداته. يمر الطلب على `ISettingManagementAuthorizer`
بمورد الهدف و`EffectiveContext`، ثم يجري فحص إضافي مع `EffectiveSource` قبل كشف
المصدر. يستطيع authorizer مخصص رفض كشف المصدر بـ403؛ تبقى القيمة المصرح بها
ويصبح `Source = null`. رفض قراءة الهدف نفسه يفشل الطلب.

لا تستخدم `IsVisibleToClients` كتفويض لهذه API، ولا تضف المصدر تلقائياً إلى
Configuration endpoint. الاستجابة تخضع لسياسة no-store الحالية للـSettings API.

## القراءة التفصيلية الموثوقة في runtime

```csharp
var result = await detailedResolver.ResolveDetailsAsync<string>("Ui:Theme");
// result.Found, result.Value, result.Source?.ProviderName, result.Source?.ProviderKey
```

`ISettingDetailedResolver` خدمة داخلية موثوقة مثل `ISettingResolver`؛ ليست endpoint
عامة ولا تفوض طلبات المتصفح، وقد تقرأ قيماً سرية مثل مسار runtime السابق.
`ISettingResolver` الحالي وعقوده لم تتغير.

الـresolvers المخصصة لا تُكسر. `ISettingValueSource` قدرة اختيارية لمفتاح مصدر
runtime، و`ISettingManagerValueSource` المقابل لقراءات الإدارة. دون دعم صريح
يبقى المفتاح null؛ لا نخترعه من الهدف المطلوب أو من المستخدم/المنظمة النشطة.
مشتقات resolvers الأساسية المخصصة تحتاج opt-in للمفتاح بدلاً من وراثة ادعاء
أنها تستخدم التخزين الأساسي نفسه.

`ISettingEffectiveScopeProvider` نقطة التكامل الاختيارية لسلسلة أهداف جديدة.
Organization.Settings يسجل تكامله تلقائياً. يجب أن يتحقق التكامل من صلاحية
السياق ونشاطه، وأن يرجع سلسلة scopes صريحة؛ لا يحق له استنتاج السياق من ambient.
الأهداف غير المعروفة لهذه القدرة تفشل بدلاً من تخمين سلسلة لها.

## التحقق من القيم المركبة

استخدم `ISettingValueValidator` الموجود في ERP؛ لا توجد آلية validator موازية.
افحص اسم الإعداد، ثم حلل محتوى string كـJSON وتحقق من البنية والقيم والحدود.
تسجيل مثال:

```csharp
services.AddScoped<ISettingValueValidator, UiPreferencesValidator>();
```

التحقق يعمل عبر الخدمة والمدير والمخزن المدعومين، لجميع الـproviders. قد ينفذ
أكثر من مرة للطلب نفسه: يجب أن يكون حتمياً ودون آثار جانبية. reset ليس قيمة JSON
جديدة. الكتابة المباشرة إلى repository/SQL تتجاوز هذه الحدود، فلا تستخدمها
كمسار تطبيق عادي. لا نفرض كون إعداد الشركة إلزامياً أو السماح بتجاوزه دائماً؛
هذه سياسة مستقلة تعتمد على التفويض وتعريف الإعداد، وليست metadata عرض.

## التحقق والاختبارات

أضيفت اختبارات metadata وConfigureSetting، وruntime provenance، وG/U، وسلاسل
Company/Branch/U الحقيقية، والعزل عن ambient، ورفض السياقات غير المصرح بها،
والسرية وسياسة كشف المصدر، والتحقق عبر مستويات الكتابة الأربعة، وتمرير HTTP
للسياق والإلغاء.

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --filter 'FullyQualifiedName~SettingsTests|FullyQualifiedName~SettingDefinitionConfigurationTests|FullyQualifiedName~OrganizationSettingsTests'
```

لا يتوفر .NET SDK في بيئة التحرير الحالية؛ فحص صياغة C# وJSON وgit diff لا يغني
عن بناء المشاريع وتشغيل الاختبارات في بيئة .NET 10.
