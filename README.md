<p align="center"><img src="docs/readme-logo.png" width="300" alt="Hunter Block Free"></p>

<h3 align="center">اقطع النت عن أي برنامج بضغطة واحدة — ومعاه Sandboxie للعزل الكامل<br>Block any program from the internet in one click — with Sandboxie isolation built in</h3>

<p align="center">
<b>مجاني · من غير إعلانات · من غير تتبع · عربي و English</b><br>
Free · No ads · No telemetry · Windows 10 / 11
</p>

<p align="center">
<a href="https://hunterblockapp.github.io"><b>⬇️ تحميل · Download</b></a> &nbsp;•&nbsp;
<a href="https://hunterblockapp.github.io/#contact">✉️ تواصل · Contact</a>
</p>

<p align="center">
<img src="https://img.shields.io/badge/Windows-10%20%7C%2011-1684ff">
<img src="https://img.shields.io/badge/.NET%20Framework-4.8-4fb3ff">
<img src="https://img.shields.io/badge/price-free-10b981">
<img src="https://img.shields.io/badge/license-GPLv3-blue">
</p>

<p align="center"><img src="docs/shot-blocked.webp" width="820"></p>

## ليه Hunter Block؟ · Why?

- 🔥 **Windows Firewall**: البرنامج اللي تختاره مايقدرش يوصل للنت خالص، والحظر بيفضل شغال حتى لو قفلت البرنامج أو عملت ريستارت.
- 📦 **Sandboxie جوه ملف التثبيت**: بيتثبت معاه أوتوماتيك، فتقدر تشغّل أي برنامج في صندوق معزول من غير نت، ومايقدرش يعدّل ملفاتك ولا الريجستري.
- 🏢 **حظر شركة كاملة**: بضغطة واحدة تقطع النت عن كل برامج شركة معينة وخدماتها اللي شغالة في الخلفية، زي الترخيص والتحديثات وتسجيل الدخول.
- 🖨️ **الطباعة وحفظ PDF شغالين** من البرامج المعزولة، والنت مقفول.

**Block telemetry, auto-updates and phone-home traffic** from any Windows program — using real Windows Firewall rules, plus a bundled **Sandboxie** for full offline isolation.

## المميزات · Features

| | |
|---|---|
| **حظر البرامج اللي انت تختارها بس** — من قايمة البرامج المتثبتة أو فولدر كامل، وبيستخدم Windows Firewall | **Blocks only what you choose** — from installed apps or a whole folder, via Windows Firewall |
| **عزل تلقائي** — البرنامج يفتح جوه Sandboxie من غير نت كل مرة | **Auto-isolation** — the program always starts inside Sandboxie, offline |
| **طباعة وحفظ PDF** من البرامج المعزولة والنت مقفول | **Printing & Print-to-PDF** from isolated programs, internet stays blocked |
| **سجل نشاط** — كل محاولة اتصال اتمنعت، وتصدير CSV | **Activity log** — every blocked attempt, CSV export |
| **إضافات اختيارية** (مقفولة لحد ما تفعّلها): حظر DNS، حظر البرامج الفرعية | **Optional extras** (off until you enable them): DNS sinkhole, child-process blocking |
| **اختبار حقيقي مدمج** وتشخيص للعزل | **Built-in real test** and isolation diagnostics |
| تحديثات من جوه البرنامج بضغطة، بعد التأكد من بصمة الملف (SHA-256) | In-app updates, verified by SHA-256 |
| عربي و English | Arabic & English |

## التحميل · Download

**https://hunterblockapp.github.io** — ملف التثبيت بيثبّت .NET Framework 4.8 لو مش موجود، و Sandboxie Classic (GPLv3) للعزل لو مش متثبت.

The installer adds .NET Framework 4.8 if missing, and Sandboxie Classic (GPLv3) for isolation if not already installed.

## البناء من السورس · Build from source

Every push is built on GitHub Actions (`.github/workflows/build.yml`). Locally:

```bash
cd src && dotnet build -c Release          # → src/bin/Release/net48/HunterBlock.exe
cd ../installer && makensis setup.nsi      # → dist/HunterBlockFree-Setup-<version>.exe
```

## هيكل المشروع · Layout

```
src/              C# WinForms app (.NET Framework 4.8)
installer/        NSIS installer script
installer/vendor/ Sandboxie Classic 5.74.2 (official release, GPLv3, unmodified)
docs/             Old website copy
logos/            Logo sources
```

## سياسة التوقيع الرقمي · Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org) *(planned — until then, releases are unsigned)*.

- Committers and reviewers: [mohamed2066](https://github.com/mohamed2066)
- Approvers: [mohamed2066](https://github.com/mohamed2066)

Only binaries built by this repository's GitHub Actions workflow from this source code are signed.

## الخصوصية · Privacy policy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

The only network request it makes on its own is the update check: it downloads `https://hunterblockapp.github.io/version.json` (at most once a day; can be turned off in Settings). Nothing about you or your PC is sent. Downloading and installing an update happens only when you click.

البرنامج مش بيبعت أي بيانات عنك. الطلب الوحيد اللي بيعمله لوحده هو إنه يسأل الموقع عن رقم آخر إصدار (مرة في اليوم بالكتير، وتقدر تقفله من الإعدادات).

## الرخصة · License

Hunter Block Free is licensed under the **GNU General Public License v3.0** — see [LICENSE](LICENSE).
Bundled Sandboxie Classic is © its authors, GPLv3 — see `installer/vendor/`.

---

<sub>Keywords: windows firewall gui, block program internet access, application firewall, outbound firewall, block telemetry, stop auto update, offline mode, sandboxie, sandbox, privacy tool, network blocker, برنامج منع النت عن البرامج, حظر الانترنت, جدار ناري, ساندبوكس</sub>
