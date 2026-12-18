# استخدام مصدر Ramsha مباشرةً داخل ERP

هذا المجلد يحتوي قوالب تنسخها إلى **جذر مستودع ERP**. وجودها هنا لا يغيّر إعداد بناء Ramsha.

## الملفات

| الملف | ما تفعله به في ERP | هل يدخل Git الخاص بـ ERP؟ |
| --- | --- | --- |
| `Directory.Build.targets` | انسخه إن لم يوجد ملف بالاسم نفسه، وإلا ادمج عنصر `Import` فقط في الملف الموجود | نعم |
| `Ramsha.Local.targets` | انسخه وعدّل مسار Ramsha المحلي عند الحاجة | لا؛ يحتوي إعداد جهاز المطوّر |
| `.gitignore.example` | أضف القواعد الموجودة فيه إلى `.gitignore` الموجود؛ لا تستبدله | قواعد التجاهل نفسها نعم |

هذه الملفات محفوظة كقوالب في مستودع Ramsha. أما نسخة `Ramsha.Local.targets` في ERP فيجب تجاهلها محليًا.

## 1. ترتيب المستودعين

الترتيب الافتراضي:

```text
Development/
├── ramsha/
│   └── src/
└── erp/
    ├── ERP.slnx
    ├── Directory.Build.targets
    ├── Ramsha.Local.targets
    ├── .gitignore
    └── src/
```

لا تنسخ مصدر Ramsha إلى ERP، ولا تضفه كـ submodule، ولا تحتاج إضافة مشاريعه إلى `.slnx`.

## 2. استيراد الإعداد المحلي

إذا كان `Directory.Build.targets` غير موجود في جذر ERP، انسخ القالب المرفق.

إذا كان موجودًا، احتفظ بمحتواه وأضف داخله، قبل إغلاق `Project`:

```xml
<Import
  Project="$(MSBuildThisFileDirectory)Ramsha.Local.targets"
  Condition="Exists('$(MSBuildThisFileDirectory)Ramsha.Local.targets')" />
```

الاستيراد اختياري: من لا يمتلك الملف المحلي يواصل استخدام الحزم بصورة طبيعية.

**تنبيه:** إن كانت مجلدات فرعية تحتوي `Directory.Build.targets` خاصة بها، فإن MSBuild يستخدم الأقرب إلى المشروع. يجب أن تستورد تلك الملفات إعداد الأب ضمن سلسلة إعداداتها حتى يصلها إعداد الجذر؛ لا تجمع ملفات الأدلة العليا تلقائيًا.

## 3. الملف المحلي

انسخ `Ramsha.Local.targets` إلى جذر ERP. الملف يضم ربط الحزم بمشاريع Ramsha الـ76 الحالية تحت `src/`.

التفعيل الافتراضي:

```xml
<UseLocalRamsha Condition="'$(UseLocalRamsha)' == ''">true</UseLocalRamsha>
```

المسار الافتراضي هو `../ramsha` بالنسبة إلى الملف المنسوخ. إذا اختلف ترتيب جهازك، غيّر تعريف المسار في نسختك المحلية، مثلًا:

```xml
<RamshaSourceRoot Condition="'$(RamshaSourceRoot)' == ''">C:/Development/ramsha</RamshaSourceRoot>
```

أو على Linux:

```xml
<RamshaSourceRoot Condition="'$(RamshaSourceRoot)' == ''">/home/developer/ramsha</RamshaSourceRoot>
```

يمكن أيضًا تمرير `RamshaSourceRoot` كخاصية MSBuild من سطر الأوامر. لا تضع علامات اقتباس ضمن قيمة مسار XML نفسها.

## 4. التجاهل في Git

ادمج محتوى `.gitignore.example` في `.gitignore` الموجود داخل ERP:

```gitignore
/Ramsha.Local.targets
```

إذا سبق تتبع الملف المحلي في Git، فإن إضافة قاعدة تجاهل لا تلغي تتبعه. عند الرغبة بإلغاء تتبعه مع إبقاء نسختك المحلية، استخدم داخل ERP:

```sh
git rm --cached -- Ramsha.Local.targets
```

## 5. لا تغيّر مراجع كل مشروع

اترك مثلًا:

```xml
<PackageReference Include="Ramsha.Organization.Contracts" />
```

كما هو في `.csproj`، مع الاحتفاظ بإعداد الإصدار الموجود عندك سواء في المرجع أو `Directory.Packages.props`.

الملف المركزي يستبدل فقط حزم Ramsha التي يشير إليها المشروع فعلًا. لا يضيف كل مشاريع Ramsha إلى كل مشاريع ERP، ولا يغيّر الحزم الخارجية.

## 6. البناء والتبديل

من جذر ERP، مع استبدال اسم الحل الفعلي:

```sh
dotnet restore ERP.slnx
dotnet build ERP.slnx
```

للرجوع إلى الحزم لعملية بناء واحدة، مرّر الخاصية إلى Restore والبناء:

```sh
dotnet restore ERP.slnx -p:UseLocalRamsha=false
dotnet build ERP.slnx -p:UseLocalRamsha=false
```

أو غيّر القيمة الافتراضية في الملف المحلي من `true` إلى `false` ثم أعد Restore. إعادة تقييم المشاريع أو فتح الحل مجددًا قد تكون لازمة في IDE.

استخدم SDK متوافقًا مع المشاريع؛ مشاريع Ramsha الحالية تستهدف .NET 10. بعد التبديل بين الحزم والمصدر، نظّف مخرجات المشاريع المتأثرة إذا ظهرت مراجع قديمة.

## حدود الإعداد

- يجب توفر حزم الطرف الثالث التي تستخدمها مشاريع Ramsha في مصادر NuGet المتاحة لك؛ مراجع المصدر لا تلغي حاجتها.
- إعدادات `Directory.Build.props` و`Directory.Packages.props` و`nuget.config` تستمر وفق قواعد MSBuild/NuGet لكل مشروع. قد تظهر تعارضات إصدارات بين ERP وRamsha تحتاج معالجة منفصلة.
- لا تضف مرجع Package ومرجع Project يدويين لنفس مكتبة Ramsha في المشروع نفسه.
- الربط الحالي صريح. عند إضافة مكتبة Ramsha جديدة لاحقًا أضف لها `ProjectReference` مشروطًا و`PackageReference Remove` مقابلًا في الملف المركزي.
- وُجدت المسارات الـ76 وفُحصت صحة XML. لم يُختبر Restore/Build بهذا الإعداد في بيئة التنفيذ لعدم توفر .NET SDK؛ اختبره في ERP قبل تعميمه.

## Organization bridges

The permission bridge package/namespace is now `Ramsha.Organization.Permissions`
under `src/modules/organization` (replace the former inverse-order name in consumers).
`Ramsha.Organization.Settings` is the optional Company/Branch settings bridge.
Both are covered by `Ramsha.Local.targets`; keep ERP PackageReferences and change
only their package names when required. See [Organization settings](../organization-settings.md)
for module composition, target APIs and existing-key compatibility checks.
