<div dir="rtl">

# ApkShell

[English](README.md) | **العربية**

[![release](https://img.shields.io/badge/release-5.4.0-blue)](https://github.com/hamzamg/apkshell/releases/latest)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4)](docs/README.md)
[![.NET Framework](https://img.shields.io/badge/.NET_Framework-4.8-512BD4)](docs/legacy/building.md)
[![license](https://img.shields.io/badge/license-MIT-green)](LICENSE)
[![website](https://img.shields.io/badge/website-hamzamg.github.io-2f7fe0)](https://hamzamg.github.io/apkshell/)

ApkShell امتداد لواجهة Windows (shell extension) يتعامل مع حزم تطبيقات الهاتف وحزم Windows.
يعرض File Explorer أيقونة التطبيق الحقيقية، وتلميحاً بمعلومات الحزمة، ومعاينة، وقائمة سياق.
يقرأ حزم Android (`.apk` و`.aab` والحزم المقسّمة)، وiOS (`.ipa`)، وWindows (`.appx` و`.appxbundle`)، وHarmonyOS (`.hap`).
الـ DLL الذي يعمل داخل Explorer لا يتصل بالشبكة أبداً.
وتضيف النسخة الحديثة تطبيقاً لسطح المكتب وأداة سطر أوامر.

موقع المشروع: <https://hamzamg.github.io/apkshell/ar.html> (بدلاً من الموقع القديم apkshellext.com).

## النسخ

| النسخة | تعمل على | تُوزَّع بصيغة | الحالة |
|--------|----------|---------------|--------|
| **4.x (القديمة)** | Windows 10 و11، .NET Framework 4.8 | أرشيف 7z مع `install.bat` | قديمة، [إصداراتها في nkh0472/apkshellext](https://github.com/nkh0472/apkshellext/releases) |
| **5.x (الحديثة)** | Windows 11 x64 أو ARM64 (build 22000 فأحدث)، .NET 10 | MSIX: DLL للواجهة مبني بـ NativeAOT، وتطبيق WinUI 3، وأداة `apkshellext` | [الإصدار الحالي (5.4.0)](https://github.com/hamzamg/apkshell/releases/latest) |

تشترك النسختان في محللات الحزم الموجودة في `ApkShell/`.

## أنواع الملفات المدعومة

| الامتداد | الأيقونة | التلميح | الصورة المصغّرة | لوحة المعاينة (5.0) | قائمة السياق |
|----------|:-------:|:-------:|:---------------:|:-------------------:|:------------:|
| `.apk` | ✔ | ✔ | ✔ | ✔ | ✔ |
| `.apks` `.apkm` `.xapk` (حزم مقسّمة) | ✔ | ✔ | — | ✔ | ✔ |
| `.aab` | ✔ | — | — | ✔ | في 5.0 فقط |
| `.ipa` | ✔ | ✔ | ✔ | ✔ | ✔ |
| `.appx` `.appxbundle` | ✔ | ✔ | ✔ | ✔ | ✔ |
| `.hap` (HarmonyOS، في 5.x فقط) | ✔ | ✔ | ✔ | ✔ | ✔ |

صيغة `.xap` غير مدعومة.
في النسخة 5.0 تحتاج أيقونة كل ملف والتلميح إلى خيار في التطبيق؛ انظر [التثبيت](#التثبيت).

## الميزات

| المجال | ماذا يفعل |
|--------|-----------|
| **الأيقونات** | أيقونة التطبيق الحقيقية بكل أحجام Explorer. الأيقونات التكيّفية في Android تُقص من المركز بنسبة 1.5x كما يفعل Android. ويمكن للنسخة 5.0 أن تضيف لها قناعاً (دائرة، أو مربع بزوايا مستديرة، أو squircle). |
| **الصور المصغّرة** | معاينة ملفات `.apk` في عرض المجلد. وترسم النسخة 5.0 أيضاً ملفات `.ipa` و`.appx` و`.hap`. |
| **أعمدة المستكشف (5.x)** | اسم التطبيق (Title)، ومعرّف الحزمة (Subject)، والإصدار (File version)، والناشر (Company) كأعمدة قابلة للترتيب. فعّلها من إعدادات التطبيق، ويطلب Windows موافقة المدير. |
| **التلميح** | الإصدار، واسم الحزمة، والحجم، وأدنى SDK والمستهدف، وأداة التغليف (packer). ويمكن تعديل نمطه. |
| **لوحة المعاينة (5.0)** | الأيقونة والاسم ومعلومات الحزمة في لوحة المعاينة. وتنعكس الواجهة للغات التي تُكتب من اليمين إلى اليسار. |
| **قائمة السياق** | إعادة التسمية بنمط، ونسخ المعلومات، وصفحات المتاجر (Google Play وAmazon وAPKMirror وApp Store وMicrosoft Store)، والبحث عن البصمة في VirusTotal. وفي 4.x يمكن أيضاً التصدير إلى CSV واستخراج XML من القائمة. |
| **قائمة Windows 11** | تضيف النسختان 4.x و5.0 مدخلاً في أعلى قائمة Windows 11. وتبقى القائمة الكلاسيكية تحت *Show more options*. |
| **تطبيق سطح المكتب (5.0)** | فاحص الحزم مع قائمة الصلاحيات (الخطرة منها مميزة)، ومقارنة حزمتين جنباً إلى جنب، وأجهزة ADB مع التثبيت بالسحب والإفلات على جهاز تختاره وقائمة تطبيقاته بأيقوناتها، والمشاركة على الشبكة المحلية برمز QR، والإعدادات، والتشخيص، وتحديثات تُثبَّت من التطبيق. بالإنجليزية والعربية والفرنسية. |
| **سطر الأوامر (5.0)** | الأوامر `apkshellext info` (مع `--permissions`) و`compare` و`icon` و`csv` و`xml` و`rename` و`adb` و`share` و`repair`. انظر [docs/cli.md](docs/cli.md). |
| **تحليل محصَّن** | لكل قراءة حد للحجم ولنسبة الضغط. وتُختبر المحللات بالـ fuzzing. وتُفك أيقونات WebP بمكتبة libwebp 1.6.0. |
| **اللغات** | نصوص الواجهة في 4.x متوفرة بـ 19 لغة. |

## لقطات الشاشة

أيقونات الحزم في File Explorer (APK وAPPX وIPA):

![أيقونات الحزم في File Explorer](docs/images/explorer-icons.png)

| الفاحص (بالإنجليزية) | الفاحص (بالعربية) | الأجهزة |
|:--:|:--:|:--:|
| ![فاحص التطبيق بالإنجليزية](docs/images/app-inspector-en.png) | ![فاحص التطبيق بالعربية](docs/images/app-inspector-ar.png) | ![صفحة أجهزة ADB](docs/images/app-devices.png) |

| المشاركة | الإعدادات | التشخيص |
|:--:|:--:|:--:|
| ![المشاركة على الشبكة المحلية برمز QR](docs/images/app-share.png) | ![صفحة الإعدادات](docs/images/app-settings.png) | ![صفحة التشخيص](docs/images/app-diagnostics.png) |

## البنية

تتكون النسخة الحديثة من أربعة مشاريع، وكلها تبني المحللات المشتركة من `ApkShell/`.
التفاصيل في [docs/architecture.md](docs/architecture.md).

</div>

```mermaid
flowchart LR
    Src["ApkShell/<br/>parsers, imaging, vendored libraries<br/>also the 4.x net48 DLL"]
    Core["ApkShell.Core<br/>net10 library"]
    Native["ApkShell.Native<br/>NativeAOT shell DLL"]
    Cli["ApkShell.Cli<br/>apkshellext.exe"]
    App["ApkShell.App<br/>WinUI 3 app, MSIX"]
    Tests["tests/<br/>NUnit, AOT parity, fuzzing, harness"]
    Src -- "linked sources" --> Core
    Core --> Native
    Core --> Cli
    Core --> App
    Native -- "DLL packaged with" --> App
    Tests -. "test" .-> Core
    Tests -. "test" .-> Cli
    Tests -. "load" .-> Native
```

<div dir="rtl">

كيف يحصل Explorer على الأيقونة من الـ DLL الحديث:

</div>

```mermaid
flowchart TD
    Reg["Registration<br/>MSIX manifest, or the app's per-user option in HKCU"]
    Clsid["Explorer looks up the handler CLSID for the file extension"]
    Load["COM loads ApkShell.Native.dll<br/>and calls DllGetClassObject"]
    Handler["IconHandler or ThumbnailHandler<br/>no CLR is loaded"]
    Cache{"Icon in cache?"}
    Reader["PackageReaderFactory picks the reader<br/>APK, AAB, split bundle, IPA, APPX"]
    Chain["Icon source chain<br/>manifest reference, archive image, vector drawable"]
    Bitmap["Resize, optional overlay<br/>HICON or HBITMAP to Explorer"]
    Generic["Generic platform icon"]
    Reg --> Clsid --> Load --> Handler --> Cache
    Cache -- "yes" --> Bitmap
    Cache -- "no" --> Reader --> Chain
    Chain -- "bitmap" --> Bitmap
    Chain -- "nothing readable" --> Generic
```

<div dir="rtl">

## التثبيت

**النسخة 5.0 (الحديثة):** نزّل `ApkShell-5.4.0-x64.zip` من [آخر إصدار](https://github.com/hamzamg/apkshell/releases/latest) وفك ضغطه.
الحزمة غير موقّعة بعد: فعّل Developer Mode، ثم شغّل `.\install.ps1 -WithShellHandlers` في ذلك المجلد.
ولتجربة نسخة مبنية محلياً بدلاً من ذلك، شغّل `.\eng\build-package.ps1` و`.\eng\dev-install.ps1 -WithShellHandlers`.
في التطبيق، افتح Settings وفعّل الخيار **Icons and tooltips in every Explorer view** لتظهر الأيقونات في كل العروض ويظهر التلميح.
التفاصيل في [docs/installing.md](docs/installing.md).

**النسخة 4.x (القديمة):** فك أرشيف الإصدار في مجلد دائم، مثل `C:\Program Files\ApkShell\`.
شغّل `install.bat` بصلاحيات المدير، أو `install_user.bat` دون صلاحيات المدير.
يحدّث `update.bat` النسخة في مكانها، ويزيلها `uninstall.bat`.
التفاصيل في [docs/installing.md](docs/installing.md#4x-edition).

## البناء

تحتاج النسخة 5.0 إلى .NET 10 SDK، وVisual Studio مع حزمة *Desktop development with C++*، وWindows SDK 10.0.26100.

</div>

```powershell
dotnet build ApkShell.sln -c Release -p:Platform=x64
.\eng\build-package.ps1
```

<div dir="rtl">

التفاصيل في [docs/building.md](docs/building.md). ودليل بناء 4.x هو [docs/legacy/building.md](docs/legacy/building.md).

## الوثائق

الوثائق التالية بالإنجليزية.

| الوثيقة | المحتوى |
|---------|---------|
| [docs/README.md](docs/README.md) | فهرس كل الوثائق |
| [docs/architecture.md](docs/architecture.md) | المشاريع، ونموذج الاستضافة، ومعالجات COM، والتسجيل |
| [docs/building.md](docs/building.md) | بناء النسخة الحديثة |
| [docs/installing.md](docs/installing.md) | تثبيت النسختين وإزالتهما وإصلاحهما |
| [docs/cli.md](docs/cli.md) | كل أوامر `apkshellext` وخياراتها |
| [docs/testing.md](docs/testing.md) | مشاريع الاختبار، والـ fuzzing، والـ harness، وWindows Sandbox |
| [سياسة الخصوصية](https://hamzamg.github.io/apkshell/privacy-ar.html)، [شروط الخدمة](https://hamzamg.github.io/apkshell/terms-ar.html) | موجودتان أيضاً في التطبيق ضمن صفحة **حول** |
| [docs/decisions/README.md](docs/decisions/README.md) | سجل القرارات المعمارية |
| [docs/legacy/](docs/legacy/building.md) | دليل بناء النسخة 4.x وبنيتها |
| [CHANGELOG.md](CHANGELOG.md) | سجل الإصدارات |
| [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) | مكونات الأطراف الثالثة وتراخيصها |
| [CONTRIBUTING.md](CONTRIBUTING.md) | قواعد اللغة والتعليقات |
| [SECURITY.md](SECURITY.md) | كيف تبلّغ عن ثغرة |

## تاريخ المشروع

| الفترة | المشرف | المساهمة |
|--------|--------|----------|
| 2009 – | [kkguo](https://github.com/kkguo) | المؤلف الأصلي لـ ApkShell |
| – 2023 | [1595901624](https://github.com/1595901624) | صيانة الإصدارات 3.x، وإنشاء الفرع `ApkShellext2_hy` (دعم .aab وغيره) |
| 2026 – | [nkh0472](https://github.com/nkh0472) | مشرف 4.x: تحديث الاعتماديات (libwebp 1.6.0)، وإصلاح أيقونات Windows 11، والتسميات المترجمة، والحزم المقسّمة، وتحصين قراءة الأرشيفات |
| 2026 – | [hamzamg](https://github.com/hamzamg) | مشرف النسخة الحديثة 5.x: مكتبة الواجهة NativeAOT على .NET 10، وتطبيق WinUI 3، وسطر الأوامر، وحزمة MSIX، والوثائق و[موقع المشروع](https://hamzamg.github.io/apkshell/) |

## الترخيص

[MIT](LICENSE). Copyright (c) 2015 Jingang Guo, KK; Copyright (c) 2023 1595901624; Copyright (c) 2026 nkh0472.
تحتفظ مكونات الأطراف الثالثة بتراخيصها؛ انظر [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

</div>
