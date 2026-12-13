<div align="center">

# ⏱️ TimeHover

**فقط موس رو ببر روی ساعت؛ بقیه‌ش با تایم‌هاور**  

<p>
  <a href="https://github.com/Ham3d-s/TimeHover/releases/latest">
    <img src="https://img.shields.io/badge/Version-v2.0.0-10B981?style=for-the-badge" alt="Version" />
  </a>
  <a href="https://ham3d-s.github.io/TimeHover/">
    <img src="https://img.shields.io/badge/Live-Landing%20Page-0EA5E9?style=for-the-badge" alt="Landing Page" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Win10%20%7C%20Win11%20%7C%20Linux-6366F1?style=for-the-badge" alt="Platform" />
  <img src="https://img.shields.io/badge/Size-~700%20KB%20Portable-1E293B?style=for-the-badge" alt="Portable Size" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-BSAL--1.0-F59E0B?style=for-the-badge" alt="License BSAL-1.0" />
  </a>
</p>

<p dir="rtl">
  <a href="https://ham3d-s.github.io/TimeHover/">🌐 صفحه معرفی و پیش‌نمایش زنده</a>
  &nbsp;•&nbsp;
  <a href="https://github.com/Ham3d-s/TimeHover/releases/latest">⬇️ دانلود آخرین نسخه</a>
  &nbsp;•&nbsp;
  <a href="https://t.me/Ham3d_Note">💬 تلگرام سازنده</a>
</p>

</div>

---

<div dir="rtl">

## ‏🇮🇷 معرفی جامع (فارسی)

‏**TimeHover** یک دستیار دسکتاپ بومی، فوق‌سبک (حدود ۱۱۰ کیلوبایت، بدون نیاز به نصب و بدون هیچ‌گونه وابستگی اضافی) با طراحی شیشه‌ای **Fluent Acrylic** است. به محض اینکه نشانگر ماوس را روی ساعت تسک‌بار ویندوز ۱۰ یا ۱۱ ببرید، بدون اینکه فوکوس پنجره فعال شما گرفته شود، یک پنجره شیشه‌ای روان بالا می‌آید و مهم‌ترین اطلاعات روزمره‌تان را در یک نگاه نمایش می‌دهد.

</div>

> [!TIP]
> ‏برای دیدن پیش‌نمایش زنده و تعاملی برنامه (تست تم‌ها، هاور ساعت و شبیه‌ساز هایبرنت برق من) وارد **[لندینگ پیج رسمی TimeHover](https://ham3d-s.github.io/TimeHover/)** شوید.

<div dir="rtl">

### جدول کامل امکانات و معماری فنی

| بخش | قابلیت‌ها و جزئیات فنی |
| ---: | ---: |
| **هاور بومی ویندوز ۱۰ و ۱۱** | تشخیص دقیق ناحیه ساعت تسک‌بار (`TrayClockWClass` در ویندوز ۱۰ و ناحیه XAML ساعت در ویندوز ۱۱)، پشتیبانی چندمانیتوره و DPIهای مختلف، عدم دریافت فوکوس (`WS_EX_NOACTIVATE`) و قفل خودکار درون کادر صفحه (`WorkArea`) در تمام مقیاس‌ها (۸۵٪ تا ۱۲۵٪) |
| **تقویم سه‌گانه زنده (`time.ir`)** | همگام‌سازی ساعت رسمی ایران از هدر `Date` سرور `time.ir`، نمایش هم‌زمان تاریخ خورشیدی، هجری قمری و میلادی، نمایش مناسبت‌ها و تعطیلات رسمی روز، محاسبه دقیق آفلاین و جدول تقویم ماهانه اختیاری (به‌صورت پیش‌فرض خاموش برای حفظ مینیمال بودن) |
| **آب‌وهوا (۳ منبع) و آلودگی هوا (۵ منبع ایرانی و جهانی)** | نمایش دمای فعلی، سردترین و گرم‌ترین دمای روز و بج رنگی شاخص کیفیت هوا (**پاک، سالم، ناسالم، آلوده، بسیار آلوده، خطرناک**) با سوییچ خودکار ضدقطعی آب‌وهوا (`Open-Meteo`، `wttr.in`، `MET Norway`) و استعلام موازی آلودگی هوا از ۵ منبع (`airnow.tehran.ir`، `aqms.doe.ir`، `Open-Meteo`، `AQICN` و `CAMS Global`) و پشتیبانی از ۲۵ شهر ایران یا تشخیص خودکار موقعیت |
| **میانگین لحظه‌ای تتر (۵ صرافی)** | استعلام هم‌زمان و بدون نیاز به توکن از **نوبیتکس، والکس، تبدیل، رمزینکس و بیت‌پین**، حذف خودکار قیمت‌های پرت (بیش از ۱۵٪ اختلاف با میانه) و نمایش جزئیات تک‌تک صرافی‌ها با هاور روی کارت تتر |
| **برق من + OTP + هشدار صوتی** | اتصال مستقیم به سامانه برق من (`uiapi2.saapa.ir`) با نمایش **روز هفته + بازه ساعت + تاریخ خاموشی**، ورود پیامکی (OTP) درون‌برنامه‌ای (خودکار و دستی)، و دو نوبت هشدار صوتی و نوتیفیکیشن شیشه‌ای قابل شخصی‌سازی (پیش‌فرض: ۳ ساعت و ۳۰ دقیقه قبل از خاموشی) |
| **هایبرنت هوشمند پیش از خاموشی** | ۵ دقیقه قبل از شروع خاموشی (قابل تنظیم)، با زنگ هشدار و پنجره شمارش معکوس (قابل لغو تا ۹۰ ثانیه یا زمان دلخواه) سیستم را از طریق `powrprof.dll` وارد حالت **Hibernate** می‌کند تا برنامه‌های باز و اطلاعاتتان نسوزد (همراه با محافظ هوشمند عدم اجرا در لپ‌تاپ با شارژ بالای ۴۰٪) |
| **هوشمند تعطیلات ۲۰ روز آینده** | اسکن خودکار تعطیلات رسمی شمسی و قمری در بازه قابل تنظیم (پیش‌فرض ۲۰ روز) و پیشنهاد هوشمند تعطیلات متصل یا سفر چندروزه با ۱ تا ۲ روز مرخصی؛ در صورت نبود فرصت، کاملاً مخفی می‌ماند |
| **نجات‌دهنده هوشمند کیبورد (`v2.0`)** | جایگزینی مستقیم متن اشتباه در همان کادر مبدا (حتی بدون نیاز به انتخاب دستی متن) و نمایش در کادر TimeHover با اعلان شیشه‌ای زیبا و قابلیت شخصی‌سازی ۳ حالته در تنظیمات (جایگزینی مستقیم، نمایش در برنامه یا هر دو)، با کلید میانبر `Alt+Q` و تغییر خودکار زبان کیبورد |
| **کپسول چنددارایی بازار (`v2.0`)** | سوئیچ تمیز و تک‌کلیک روی آیکون هر ارز بین **تتر (`USDT`)، بیت‌کوین (`BTC`) و گرام تلگرام (`GRAM`)** (به‌همراه `TON/ETH/SOL` اختیاری) با ظاهر مینیمال، نمودار خطی زنده و درصد تغییر ۲۴ ساعته |
| **لنز هوشمند کلیپ‌بورد بدون کلیک (`v2.0`)** | تشخیص خودکار و گسترده انواع فرمت‌های ارزی (`$`، یورو، پوند، درهم، لیر، تتر، تومان، ریال)، تاریخ‌های شمسی/میلادی (عددی و حروفی)، ISO 8601، بیش از ۲۰ منطقه زمانی (`UTC/EST/PST/CET`) و Unix Timestamp؛ تبدیل فوری با نرخ زنده تتر و دکمه کپی تک‌کلیک (در نبود متن مرتبط کاملاً مخفی) |
| **رادار زنده اینترنت و سلامت تونل `v2rayN` (`v2.0`)** | سنجش موازی پینگ مستقیم شبکه داخلی و تونل `v2rayN` به همراه کشور خروجی IP در هدر پنجره برای تشخیص فوری وضعیت اتصال (سالم، فقط داخلی و تونل قطع، یا آفلاین) |
| **پرتال زنده از هر تکه پنجره (`Live DWM Portal`)** | برش زنده و بلادرنگ ۶۰ فریم‌برثانیه با صفر مصرف CPU (`dwmapi.dll`) از هر مستطیل دلخواه هر پنجره با شورتکات `Alt+P` یا دکمه `⧉`، همراه با حالت شبح (Click-Through + محوشدگی خودکار با ماوس) و زوم با اسکرول |
| **مرکز فرماندهی و کرم‌چاله بی‌سیم گوشی (`WebSocket 60Hz + Multi-Monitor + Smart Tunnel`)** | با اسکن یک QR بومی (بدون نیاز به نصب اپ روی گوشی): کانال دوطرفه **WebSocket کم‌تاخیر**، **ترک‌پد لمسی + کیبورد صوتی فارسی + کنترلر مدیا/اسلاید/قفل**، **پخش زنده تمام‌صفحه عمودی/افقی با انتخاب چند مانیتور (تا کیفیت 1920p Ultra HD)** و کلیک لمسی، انتقال دوطرفه فایل و کلیپ‌بورد، **پاکت خودتخریب یک‌بارخوان در RAM** و **موتور اتصال هوشمند چندمسیره** (Wi-Fi LAN، Windows Hotspot، USB Tethering، Mesh VPN مثل Tailscale/ZeroTier، و پل داخلی SOCKS5/HTTP برای تونل HTTPS از طریق Pinggy، localhost.run، Cloudflare و دستور سفارشی) |
| **آیکون تله‌متری زنده کنار ساعت (`v2.0`)** | نمایش حلقه رنگی زنده دور آیکون روزشمار تسک‌بار بر اساس شاخص کیفیت هوا (`AQI`) یا وضعیت اتصال، به همراه نقطه هشدار نزدیکی خاموشی برق و نشانگر آماده بودن متن اصلاح‌شده کیبورد |
| **شخصی‌سازی زنده و `v2rayN`** | ۷ تم رنگی (۶ تم تیره شیشه‌ای + ۱ حالت روشن شیشه‌ای)، تغییر زنده فونت، مقیاس، شفافیت، گردی گوشه و افکت Acrylic، تأیید هوشمند رفرش (`✓` سبز / `!` زرد با گزارش تک‌تک سرویس‌ها) و انتخاب مسیر شبکه (**پیش‌فرض سیستم، پروکسی `v2rayN` یا مستقیم**) به تفکیک هر ماژول |

### نصب و اجرای سریع

#### ۱. ویندوز ۱۰ و ویندوز ۱۱ (فایل تک و بدون نصب)
1. از صفحه **[آخرین ریلیز گیت‌هاب](https://github.com/Ham3d-s/TimeHover/releases/latest)** فایل `TimeHover.exe` را دانلود کنید.
2. روی آن دابل‌کلیک کنید (از `.NET Framework 4.8` داخلی ویندوز استفاده می‌کند و به هیچ پیش‌نیازی احتیاج ندارد).
3. برای اجرای همیشگی با شروع ویندوز، روی آیکون روزشمار کنار ساعت راست‌کلیک کرده و **«اجرای خودکار با ویندوز»** را تیک بزنید.


> [!NOTE]
> **نکته درباره هشدار Windows SmartScreen و امضای دیجیتال:** فایل `TimeHover.exe` کاملاً متن‌باز و بدون وابستگی است و در GitHub Actions ساخته می‌شود. تا زمانی که گواهی Code Signing اختصاصی در Secrets مخزن (`CODE_SIGN_PFX_BASE64` و `CODE_SIGN_PASSWORD`) ثبت نشده باشد، ممکن است ویندوز در اولین اجرا پیام SmartScreen نمایش دهد؛ در این حالت روی **More info** و سپس **Run anyway** کلیک کنید و برای اطمینان، هش فایل را با `SHA256SUMS.txt` موجود در صفحه ریلیز تطبیق دهید.

#### ۲. لینوکس (Ubuntu / Fedora / Arch)
فایل `TimeHover-Linux.tar.gz` را از **[Releases](https://github.com/Ham3d-s/TimeHover/releases/latest)** دانلود و استخراج کنید، سپس دستور زیر را اجرا کنید:

</div>

<div dir="ltr">

```bash
chmod +x install.sh && ./install.sh
```

</div>

> [!NOTE]
> ‏نسخه لینوکس تنها به `python3` و بسته استاندارد `python3-tk` نیاز دارد و بدون هیچ کتابخانه اضافی (`pip`) اجرا می‌شود.

<div dir="rtl">

<details>
<summary><strong>⚡ راهنمای فعال‌سازی خاموشی «برق من» (ورود پیامکی OTP یا توکن دستی)</strong></summary>
<br />

1. در پنجره TimeHover روی آیکون تنظیمات (`⚙`) بزنید و وارد تب **«برق من»** شوید.
2. **شناسه قبض ۱۳ رقمی** منزل خود را وارد کنید.
3. **روش سریع (OTP درون‌برنامه‌ای):** شماره موبایل خود را وارد کنید، روی **«ارسال کد»** بزنید و پس از دریافت پیامک، کد را وارد کرده و **«تأیید و دریافت توکن»** را بزنید.
4. **روش جایگزین (توکن دستی):** در مرورگر وارد `bargheman.com` شوید، با `F12` تب **Network** را باز کنید، صفحه خاموشی‌ها را ببینید و مقدار `Authorization` (پس از `Bearer `) را در فیلد توکن دستی کپی کنید.
5. تمام اطلاعات شما صرفاً به‌صورت محلی در مسیر `%AppData%\TimeHover\settings.conf` ذخیره می‌شود و توکن برق من با رمزنگاری بومی ویندوز (**DPAPI**) محافظت می‌گردد.

</details>

<details>
<summary><strong>🛡️ تنظیمات شبکه و سازگاری با v2rayN</strong></summary>
<br />

به‌صورت پیش‌فرض تمام سرویس‌ها روی **«پیش‌فرض سیستم»** تنظیم شده‌اند تا با قوانین مسیریابی `v2rayN` شما (مثل `IR-مستقیم، بقیه پراکسی`) سازگار باشند و در صورت خطا به‌طور خودکار مسیر جایگزین را امتحان کنند. در صورت نیاز می‌توانید در تب **«عمومی ← شبکه و پروکسی (v2rayN)»** پورت محلی (پیش‌فرض `127.0.0.1:10808`) و مسیر هر بخش (آب‌وهوا، تتر، `time.ir`، برق من) را جداگانه تعیین کنید.

</details>

<details>
<summary><strong>🏗️ ساختار فنی مخزن و ساخت دستی از سورس</strong></summary>
<br />

برای ساخت دستی روی ویندوز بدون نیاز به Visual Studio، وارد پوشه `src/` شده و روی `Build.bat` دابل‌کلیک کنید تا `TimeHover.exe` در کمتر از ۲ ثانیه با کامپایلر داخلی ویندوز (`csc.exe`) ساخته و اجرا شود.

<div dir="ltr">

```text
TimeHover/
├── src/                         # Windows 10 & 11 native source (C# / WPF .NET 4.8)
│   ├── Program.cs               # Single-instance entry point, timers & service orchestration
│   ├── CalendarPopupWindow.cs   # Fluent Glass UI, 60fps animations & 4-tab Settings panel
│   ├── TaskbarClockWatcher.cs   # Win10 (TrayClockWClass) & Win11 XAML clock hover engine
│   ├── NetworkClientFactory.cs  # Per-module System / v2rayN Proxy / Direct routing + failover
│   ├── TimeIrService.cs         # Live Iran time & occasions sync from time.ir
│   ├── UsdtPriceService.cs      # Concurrent 5-exchange USDT fetcher + outlier filter
│   ├── WeatherAqiService.cs     # 3-source failover weather (Open-Meteo / wttr.in / Yr.no) + AQI
│   ├── BargheManService.cs      # saapa.ir PlannedBlackoutsReport + in-app SMS OTP client
│   ├── OutageAlertManager.cs    # Synthesized chime, Fluent Toast & Auto-Hibernate countdown
│   ├── ClipboardLensService.cs  # Zero-click currency, date, timezone & Unix clipboard converter
│   ├── ConnectionPulseService.cs# Concurrent direct Iran & v2rayN tunnel latency + exit IP radar
│   ├── LivePortalService.cs     # 60fps GPU-composited DWM window-crop Picture-in-Picture portals
│   ├── LanWormholeService.cs    # Zero-admin 4-tab LAN Hub (Files, Remote, Mirror, Burn Vault) + native QR
│   ├── PhoneRemoteMirrorEngine.cs# Native Win32 SendInput Trackpad/Unicode Keyboard & MJPEG Screen Mirror
│   ├── KeyboardRescueService.cs # Bidirectional Farsi/English wrong-layout auto-fixer & hotkey
│   ├── MarketAssetsService.cs   # Zero-API-key multi-asset consensus (USDT/BTC/GRAM/TON/ETH/SOL)
│   ├── AppVersion.cs            # Single Source of Truth version & plain-Persian What's New
│   ├── HolidayPlannerService.cs # 20-day Iranian Solar/Lunar holiday & bridge-leave engine
│   ├── ThemePalette.cs          # 7 live themes (6 dark glass palettes + frosted light)
│   ├── AppSettings.cs           # Persistent local config (%AppData%\TimeHover\settings.conf)
│   ├── AboutCreatorBuilder.cs   # Creator profile card & BSAL-1.0 license view
│   ├── WindowBlurHelper.cs      # Win32 Acrylic blur & WS_EX_NOACTIVATE helper
│   ├── TrayIconManager.cs       # Dynamic Persian day-number tray icon & context menu
│   ├── TimeHover.ico            # Multi-size vector-rendered application icon
│   ├── creator.jpg              # Embedded creator portrait resource
│   └── Build.bat                # Zero-dependency one-click Windows compiler script
├── VERSION                      # Master semantic version synced via scripts/bump_version.py
├── scripts/bump_version.py      # Automatic repository-wide version sync & CI consistency check
├── linux/                       # Lightweight Linux edition (timehover.py + install.sh)
├── docs/                        # Interactive Landing Page (GitHub Pages / Cloudflare Pages)
└── .github/workflows/           # Automated Windows .exe & Linux .tar.gz GitHub Release CI/CD
```

</div>

</details>

</div>

> [!IMPORTANT]
> ‏**مجوز رسمی BSAL-1.0 (استفاده غیرتجاری و الزام حفظ نام سازنده):** استفاده شخصی، آموزشی، پژوهشی و بشردوستانه از این اثر کاملاً آزاد است؛ اما هرگونه استفاده تجاری، فروش، یا حذف و تغییر نام و لینک سازنده اصلی در نسخه‌های فورک‌شده اکیداً ممنوع است. متن کامل حقوقی در فایل [LICENSE](LICENSE) قرار دارد.

---

## 🇬🇧 English Overview

**TimeHover** is a whisper-light (~110 KB standalone binary), zero-dependency, **Fluent Acrylic Glass** desktop assistant for **Windows 10, Windows 11, and Linux**, built specifically for everyday Iranian workflows. Hovering over your taskbar clock smoothly glides up a non-activating frosted-glass widget—giving you live tri-calendar dates, multi-source weather & AQI, multi-exchange USDT pricing, smart long-weekend detection, and automated BargheMan power-outage protection without ever stealing window focus.

> [!TIP]
> Try the live interactive widget simulator, theme switcher, and Auto-Hibernate demo on the **[Official TimeHover Landing Page](https://ham3d-s.github.io/TimeHover/)**.

### Technical Feature Matrix

| Module | Implementation & Capabilities |
| :--- | :--- |
| **Native Win 10 & Win 11 Hover Engine** | Lightweight Win32 `GetCursorPos` + taskbar clock hit-testing (`TrayClockWClass` on Win10, XAML `TrayNotifyWnd` clock zone on Win11), multi-monitor DPI scaling, `WS_EX_NOACTIVATE` focus preservation, and dynamic `WorkArea` bounds clamping across all UI scales (85%–125%) |
| **Live Tri-Calendar (`time.ir`)** | Syncs Iran Standard Time via HTTP `Date` headers, renders Jalali (Shamsi), Hijri (Qamari), and Gregorian (Miladi) dates + daily occasions with instant offline `.NET` calendar fallback and an optional collapsible monthly grid (OFF by default) |
| **3-Source Failover Weather & AQI** | Displays current, daily min, and daily max temperatures with color-coded US AQI badges across 25 Iranian cities or direct-IP geolocation, automatically failing over across `Open-Meteo` → `wttr.in` → `MET Norway (Yr.no)` |
| **5-Exchange USDT Average** | Concurrently queries **Nobitex, Wallex, Tabdeal, Ramzinex, and Bitpin** (public, token-free endpoints), filters statistical outliers (>15% from median), and shows per-exchange prices on hover |
| **BargheMan Outages, In-App OTP & Alerts** | Connects to `uiapi2.saapa.ir` (`PlannedBlackoutsReport`) with Persian weekday resolution, manual & automatic in-app SMS OTP renewal, synthesized harmonic chime, and customizable pre-outage Fluent Toast notifications (default 3h & 30m prior) |
| **Smart Pre-Outage Auto-Hibernate** | Triggers a cancellable countdown modal (default 5 min prior, 90s grace) before scheduled blackouts and safely hibernates Windows via `powrprof.dll` (`SetSuspendState`) to protect open apps and hardware, with an optional laptop healthy-battery (>40%) guard |
| **20-Day Holiday & Bridge-Leave Planner** | Scans upcoming official Iranian Solar & Lunar holidays to highlight consecutive off-days and 1–2 day bridge-leave trip opportunities; stays completely hidden when nothing notable is upcoming |
| **Farsi ⇄ English Keyboard Rescue (`v2.0`)** | Replaces wrong-layout typing (`sghl` → `سلام`, `اثممخ` → `hello`) directly in-place (even without manual selection) and/or in the TimeHover card with a Fluent Glass toast notification, configurable in 3 modes via `Alt+Q` |
| **Multi-Asset Market Switcher (`v2.0`)** | Clean click-only asset switching between **USDT, BTC, and Telegram GRAM** (plus optional TON/ETH/SOL) with minimal typography, live sparklines, and 24h change badges |
| **Ambient Zero-Click Clipboard Lens (`v2.0`)** | Automatically recognizes 15+ currencies (`$`, `USD`, `USDT`, `EUR`, `GBP`, `AED`, `TRY`, Toman/Rial), Jalali & Gregorian dates (numeric & named), ISO 8601, 20+ timezones (`UTC/EST/PST/CET`), and 10/13-digit Unix timestamps—displaying live conversions with 1-click copy and staying hidden otherwise |
| **Live Connection & `v2rayN` Tunnel Pulse (`v2.0`)** | Concurrently probes direct domestic Iran latency and `v2rayN` proxy/global tunnel health + exit country/IP in a compact header pill to distinguish ISP outages from dead proxy configs instantly |
| **Live DWM Window-Crop Portal (`Alt+P`)** | Projects any arbitrary rectangular crop of any live window at 60fps with ~0% CPU via native `DwmRegisterThumbnail`, featuring Ghost Click-Through hover-fade mode, scroll-wheel aspect-locked zoom, and multi-portal support |
| **Zero-App Phone Remote, Live Multi-Monitor Mirror & Smart Tunnel (`QR`)** | One QR scan unlocks a low-latency **RFC 6455 WebSocket** 4-tab command deck: **60Hz Touch Trackpad + Persian Voice Keyboard + Media/Slide/Lock Deck**, **Fullscreen Portrait/Landscape Multi-Monitor Live Mirror (up to 1920p Ultra HD)** with accurate rotated tap-to-click, bi-directional file/clipboard transfer, **RAM-only Burn-After-Reading Vault**, and a **Unified Smart Multi-Transport Engine** (LAN, Windows Hotspot, USB Tethering, Tailscale/ZeroTier Mesh VPN, and in-process SOCKS5/HTTP bridge for Pinggy, localhost.run, Cloudflare HTTP/2, or custom CLI tunnels) |
| **Live Telemetry Tray Icon (`v2.0`)** | Displays a live color-ring around the Persian day-number tray icon (`AQI` / Connection Pulse) along with corner status indicators for imminent power outages and pending Keyboard Rescue fixes |
| **Live Theming & Per-Module `v2rayN` Routing** | 7 live themes (6 dark glass palettes + Frosted Light), real-time font/scale/opacity/radius controls, honest per-service refresh telemetry (`✓` / `!` with hover report), and per-module routing (**System Proxy / `v2rayN` local mixed proxy / Direct**) with automatic failover |

### Quick Start

* **Windows 10 & 11 (Portable `.exe`):** Download `TimeHover.exe` from the **[Latest Release](https://github.com/Ham3d-s/TimeHover/releases/latest)** and double-click—zero installation or external runtime required (uses built-in `.NET Framework 4.8`).
* **Linux (Ubuntu / Fedora / Arch):** Download and extract `TimeHover-Linux.tar.gz` from **[Releases](https://github.com/Ham3d-s/TimeHover/releases/latest)** and run:

```bash
chmod +x install.sh && ./install.sh
```

* **Build from Source (No IDE needed):** Open `src/` and double-click `Build.bat` to compile a standalone `TimeHover.exe` (with embedded icon and assets) in ~2 seconds using Windows' built-in `csc.exe`. Automated CI/CD builds for Windows & Linux are configured in `.github/workflows/release.yml`.

### Author & License (`BSAL-1.0`)

Designed and built by **Hamed Salehi** (*Creator & Security Researcher*) — [Telegram](https://t.me/Ham3d_Note) • [GitHub](https://github.com/Ham3d-s)

Released under the **BSAL-1.0 (Non-Commercial Attribution License)**. Personal, educational, research, and humanitarian use is freely permitted. Commercial use, resale, or removal/obscuration of the original author's attribution and links in forks or derivative works is strictly prohibited without prior written consent. See [LICENSE](LICENSE) for full terms.
