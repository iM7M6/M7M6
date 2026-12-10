<p align="center">
  <img src="logo.png" alt="RAM Monitor Widget Logo" width="88" />
</p>

<h1 align="center">RAM Monitor Widget for Windows 10 & 11</h1>

<p align="center">
  <b>Ultra-Lightweight Click-Through Desktop HUD & In-Game FPS-Style Hardware Overlay (RAM • CPU/GPU Temps • Disk)</b><br/>
  <sub>أخف ودجت شفاف لويندوز 10 و11 لمراقبة الرام وحرارة المعالج والكرت ومساحة الأقراص — يدعم العربية والإنجليزية</sub>
</p>

<p align="center">
  <a href="https://github.com/iM7M6/M7M6/releases/latest"><img src="https://img.shields.io/github/v/release/iM7M6/M7M6?style=for-the-badge&logo=windows&label=Download%20Latest&color=00A4EF" alt="Download Latest Release" /></a>
  <a href="https://github.com/iM7M6/M7M6/releases"><img src="https://img.shields.io/github/downloads/iM7M6/M7M6/total?style=for-the-badge&color=2ea44f&label=Downloads" alt="Total Downloads" /></a>
  <img src="https://img.shields.io/badge/RAM_Usage-%3C_5_MB-00c853?style=for-the-badge" alt="Under 5MB RAM" />
  <img src="https://img.shields.io/badge/Windows-10_%7C_11-0078D6?style=for-the-badge&logo=windows11&logoColor=white" alt="Windows 10 & 11" />
  <img src="https://img.shields.io/badge/Lang-EN_%7C_%D8%B9%D8%B1%D8%A8%D9%8A-ffb300?style=for-the-badge" alt="English and Arabic" />
</p>

<p align="center">
  <a href="https://github.com/iM7M6/M7M6/releases/latest"><b>⬇️ Direct Download (v2.6) — تحميل مباشر لأحدث إصدار</b></a> •
  <a href="#-new-in-v26--horizontal-bar-game-mode">🎮 Game Bar Mode</a> •
  <a href="#-features">✨ Features</a> •
  <a href="#-نبذة-عن-الأداة-بالعربية">🇸🇦 الشرح بالعربية</a>
</p>

An ultra-lightweight, transparent, **100% click-through** desktop widget and in-game hardware overlay for Windows 10/11 (a zero-bloat alternative to Rainmeter & bulky hardware monitors). Displays real-time **RAM Usage (% & GB)** and the **Top Memory-Consuming Applications** (Top 3 or Top 8), with optional **CPU/GPU Temperatures**, optional **All-Drives Disk / SSD Space (Free & %)**, **Custom App Watch / Pinning**, intuitive **Vector Icons**, and instant **English / Arabic (`EN / عربي`)** switching.

Built in pure C# / WPF using native Win32, Shell & NVML APIs — **< 5 MB RAM footprint**, **~0% CPU usage**, and **zero external dependencies**.

<p align="center">
  <img src="preview_demo.gif" alt="Live RAM Monitor Widget Demo" width="380" />
</p>

| Floating Transparent HUD | Never Blocks Windows Behind It | Settings (Arabic) | Settings (English) |
| :---: | :---: | :---: | :---: |
| ![Floating HUD](preview_widget.png) | ![Click-Through Proof](preview_clickthrough.png) | ![Settings AR](preview_settings.png) | ![Settings EN](preview_settings_en.png) |

| Top 8 Expanded View | Watch App Picker | Quick `Alt` Shortcut |
| :---: | :---: | :---: |
| ![Top 8 View](preview_top8.png) | ![Watch App Picker](preview_watch.png) | ![Alt to Move](preview_tutorial.png) |

---

## 🎮 New in v2.6 — Horizontal Bar (Game Mode)

<p align="center">
  <img src="preview_bar.png" alt="Horizontal Bar Mode" width="480" />
</p>

A slim one-line HUD that sits in the top-left corner, styled like in-game FPS overlays: **RAM % | Used/Total GB | CPU °C | GPU °C**.
- **Auto-fade & soft blur** when idle (4 s), instantly sharp again when you press **`Alt`**.
- Color shifts to amber/red on high RAM or temperatures.
- Enable from **`Alt` → `⚙` → Horizontal Bar**. Bar and classic widget each remember their own position.
- Even lighter: process & disk scanning is paused in bar mode.

---

## 🪟 Zero Obstruction — Never Blocks What's Behind It

Unlike bulky system monitors, **RAM Monitor Widget** uses native Win32 layered transparency (`WS_EX_TRANSPARENT`):
- **See right through it**: No opaque box or border — your wallpaper, browser tabs, game UI, and window titlebar buttons (`✕  □  —`) remain completely visible underneath.
- **Click right through it**: Every mouse click, scroll, and hover passes straight through the floating text directly to the window or button behind it, as if the widget isn't even there.
- **Instant `Alt` Unlock**: Simply tap **`Alt`** whenever you want to drag the widget, expand the list, pin apps, or toggle options in Settings (`⚙`) — it automatically locks back into click-through mode when you're done.

---

## ✨ Features

- **100% Floating Transparent & Click-Through (`WS_EX_TRANSPARENT`)**: Floats cleanly over your desktop and apps without blocking visibility or mouse clicks behind it.
- **Tap `Alt` to Move & Customize**: Press the **`Alt`** key once to reveal the minimalist header bar, drag the widget anywhere, expand to Top 8 (`▼`), pick watched apps, or open settings (`⚙`).
- **Modular Optional Metrics (Clean & Compact)**:
  - **CPU & GPU Temps (`درجات الحرارة`)**: Show or hide real-time temperatures queried directly via `nvml.dll` P/Invoke and CPU thermal sensors (zero sensor polling when hidden).
  - **All-Drives Disk / SSD Space (`مساحة الأقراص`)**: Optional toggle that automatically detects all fixed local drives (`C:`, `D:`, etc.) and displays free space + color-coded used percentage (`<80%` cyan, `80–89%` amber, `≥90%` coral red).
- **Bilingual (`English` / `العربية`) + Visual Vector Icons**: Auto-detects your Windows UI language on first launch, with a one-click **`🌐 EN / عربي`** switcher and crisp vector icons + pill switches.
- **True Top 3 / Top 8 Memory Consumers**: Filters out Session-0 Windows services and hidden system background brokers, groups multi-process apps (Chrome, Edge, Steam, Spotify, SignalRGB, Epic Games, Battle.net), and extracts crisp native icons—even for Store/MSIX packages and elevated apps.
- **Custom App Watch (Optional Pinning)**: Press `Alt` and click the **Eye icon** to pin up to 3 running apps to the HUD — or click **`↺ Reset`** to view the pure Top 3 automatically.
- **Persistent Settings & Startup**: Saves window coordinates, language, watched apps, temperature/disk toggles, Top 3/8 state, and background mode in `%LOCALAPPDATA%\RAMMonitorWidget\settings.ini`, with one-click **Run at Startup**.

---

## 🚀 Quick Start

1. **[Download `RAMMonitorWidget_v2.6.zip` from the Latest Release](https://github.com/iM7M6/M7M6/releases/latest)** (or run `build.bat` to compile from source in 1 second using Windows' built-in .NET compiler).
2. Double-click **`RAMMonitorWidget.exe`** to launch.
3. **Press `Alt`** on your keyboard anytime to drag the widget or use the top controls:
   - **Eye Icon (`Watch Apps`)**: Pin any running application to the HUD, or click **`↺ Reset`** for pure Top 3.
   - **`▼ / ▲`**: Switch between Compact (**Top 3**) and Expanded (**Top 8**) views.
   - **`⚙` (`Settings`)**: Toggle **Show Top 8 Apps**, **CPU & GPU Temps**, **Show Disk Space**, **Transparent HUD**, **Run at Startup**, or switch language (**`🌐 EN / عربي`**).

---

## 🛠️ Building from Source (No Visual Studio Required)

Windows includes the C# compiler (`csc.exe`) out of the box. Simply double-click **`build.bat`** or run:

```cmd
build.bat
```

---

## 🇸🇦 نبذة عن الأداة (بالعربية)

أداة سطح مكتب خفيفة جداً لويندوز 10 و11 تعرض **نسبة وحجم استهلاك الرام** و**أعلى البرامج استهلاكاً للرام مع أيقوناتها الأصلية**، مع خيارات قابلة للإظهار والإخفاء تشمل **درجات الحرارة (المعالج والكرت)** و**مساحة جميع الأقراص والنسبة المئوية**، بشكل عائم وشفاف بالكامل.

### 🪟 لا تحجب ما خلفها أبداً (شفافية + تمرير الضغطات Click-Through):
- **رؤية واضحة بالكامل**: تطفو الأرقام مباشرةً فوق سطح المكتب أو البرامج والألعاب دون أي إطار يحجب الأزرار أو النوافذ خلفها (كما هو موضح في صورة المعاينة أعلاه).
- **تمرير كامل لضغطات الماوس**: تمر جميع ضغطات الماوس والتمرير مباشرةً لأي نافذة أو زر خلف الأداة وكأنها غير موجودة تماماً.
- **ضغطة `Alt` للتحريك والإعدادات**: اضغط **`Alt`** ضغطة واحدة لفتح التحريك أو الإعدادات (`⚙`)، ثم تعود الأداة تلقائياً لوضع عدم الحجب فور انتهائك.

### 🎮 جديد الإصدار 2.6 — الشريط الأفقي (وضع الألعاب):
شريط أفقي مختصر في أعلى يسار الشاشة بنفس أسلوب شريط الـ FPS: **نسبة الرام | الجيجا | حرارة المعالج | حرارة الكرت**، يصير شفاف وضبابي تلقائياً عند الخمول ويرجع واضح بضغطة `Alt`. التفعيل من `Alt` ← `⚙` ← شريط أفقي.

### أبرز المميزات:
- **خيارات مرنة تحافظ على النظافة والمساحة**: يمكنك إظهار أو إخفاء **درجات الحرارة** و**مساحة الأقراص** (يدعم تلقائياً جميع الأقراص `C:` و`D:` إلخ مع المساحة المتاحة والنسبة المئوية الملونة)، وعند إخفاء أي خيار يتقلص حجم الواجهة تلقائياً ويتوقف فحص ذلك الحساس تماماً.
- **دعم اللغتين (العربية والإنجليزية) مع رموز توضيحية**: تبديل فوري عبر زر **`🌐 EN / عربي`** مع رموز بصرية واضحة.
- **ميزة المتابعة المخصصة (أيقونة العين)**: تثبيت متابعة برامج محددة على الشاشة أو عرض أعلى 3 / 8 برامج تلقائياً.
- **استهلاك موارد شبه معدوم**: أقل من 5 ميجابايت من الرام و~0% من المعالج بدون أي مكتبات خارجية.
- **[⬇️ اضغط هنا لتحميل أحدث إصدار مباشرة (Releases)](https://github.com/iM7M6/M7M6/releases/latest)**.

---

## ⭐ Support the Project / ادعم المشروع

If **RAM Monitor Widget** helped clean up your desktop or gaming setup, please click **⭐ Star** at the top-right of this repository — it helps others discover the tool on GitHub!

إذا أعجبتك الأداة، لا تنسَ الضغط على زر **⭐ Star** أعلى المستودع لدعم المشروع ومساعدة غيرك في الوصول إليه!

---

## 📄 License

Released under the [MIT License](LICENSE).
