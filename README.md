<p align="center"><img src="docs/readme-logo.png" width="300" alt="Hunter Block Free"></p>

<h3 align="center">امنع أي برنامج من الإنترنت بضغطة واحدة · Block any program from the internet in one click</h3>

<p align="center">
<img src="https://img.shields.io/badge/Windows-10%20%7C%2011-1684ff">
<img src="https://img.shields.io/badge/.NET%20Framework-4.8-4fb3ff">
<img src="https://img.shields.io/badge/price-free-10b981">
</p>

<p align="center"><img src="docs/shot-blocked.webp" width="820"></p>

## المميزات · Features

| | |
|---|---|
| **حظر أي برنامج** — من قايمة البرامج المتثبتة أو فولدر كامل | **Block any program** — from installed apps or a whole folder |
| **حماية قصوى** — حارس بيشتغل من البوت كـ SYSTEM | **Maximum protection** — boot-time SYSTEM guard |
| **منع تسريب DNS** — الدومينات بتتحول لـ 0.0.0.0 | **No DNS leaks** — requested domains are sinkholed |
| **البرامج الفرعية** — أي برنامج يفتحه البرنامج المحظور بيتحظر | **Child processes** — anything a blocked app launches is blocked |
| **سجل نشاط** — كل محاولة اتصال اتمنعت، وتصدير CSV | **Activity log** — every blocked attempt, CSV export |
| **تشغيل معزول** — Sandboxie / Windows Sandbox | **Isolated run** — Sandboxie / Windows Sandbox |
| **اختبار حقيقي مدمج** من 10 خطوات | **Built-in 10-step real test** |
| عربي و English · للأدمن بس | Arabic & English · admin only |

## التحميل · Download

حمّل ملف التثبيت من صفحة **[Releases](../../releases/latest)**. ملف التثبيت بيثبّت .NET Framework 4.8 تلقائيًا لو مش موجود.

> ويندوز ممكن يظهر تحذير SmartScreen لأن البرنامج لسه مش موقّع رقميًا: اضغط **More info ← Run anyway**.

## البناء من السورس · Build from source

```bash
cd src && dotnet build -c Release          # → src/bin/Release/net48/HunterBlock.exe
cd ../installer && makensis setup.nsi      # → dist/HunterBlockFree-Setup-2.1.0.exe
```

## هيكل المشروع · Layout

```
src/        C# WinForms app (.NET Framework 4.8)
installer/  NSIS installer script
docs/       Website (GitHub Pages)
logos/      Logo sources
```

## الخصوصية · Privacy
مفيش إعلانات ولا تتبع ولا أي بيانات بتطلع من جهازك. · No ads, no telemetry.

© 2026 Hunter Block Free — All rights reserved.
