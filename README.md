&lt;div align=&quot;center&quot;&gt;

# ⏱️ TimeHover

**فقط موس رو ببر روی ساعت؛ بقیه‌ش با TimeHover**  
*A whisper-light, Fluent Glass desktop assistant for Windows 10, Windows 11 & Linux — crafted for everyday Iranian workflows.*

&lt;p&gt;
  &lt;a href=&quot;https://github.com/Ham3d-s/TimeHover/releases/latest&quot;&gt;
    &lt;img src=&quot;https://img.shields.io/github/v/release/Ham3d-s/TimeHover?style=for-the-badge&amp;color=10B981&amp;label=Latest%20Release&quot; alt=&quot;Latest Release&quot; /&gt;
  &lt;/a&gt;
  &lt;a href=&quot;https://ham3d-s.github.io/TimeHover/&quot;&gt;
    &lt;img src=&quot;https://img.shields.io/badge/Live-Landing%20Page-0EA5E9?style=for-the-badge&quot; alt=&quot;Landing Page&quot; /&gt;
  &lt;/a&gt;
  &lt;img src=&quot;https://img.shields.io/badge/Platform-Win10%20%7C%20Win11%20%7C%20Linux-6366F1?style=for-the-badge&quot; alt=&quot;Platform&quot; /&gt;
  &lt;img src=&quot;https://img.shields.io/badge/Size-~110%20KB%20Portable-1E293B?style=for-the-badge&quot; alt=&quot;Portable Size&quot; /&gt;
  &lt;a href=&quot;https://www.google.com/search?q=LICENSE&quot;&gt;
    &lt;img src=&quot;https://img.shields.io/badge/License-BSAL--1.0-F59E0B?style=for-the-badge&quot; alt=&quot;License BSAL-1.0&quot; /&gt;
  &lt;/a&gt;
&lt;/p&gt;

&lt;p dir=&quot;rtl&quot;&gt;
  &lt;a href=&quot;https://ham3d-s.github.io/TimeHover/&quot;&gt;🌐 صفحه معرفی و پیش‌نمایش زنده&lt;/a&gt;
  &amp;nbsp;•&amp;nbsp;
  &lt;a href=&quot;https://github.com/Ham3d-s/TimeHover/releases/latest&quot;&gt;⬇️ دانلود آخرین نسخه&lt;/a&gt;
  &amp;nbsp;•&amp;nbsp;
  &lt;a href=&quot;https://t.me/Ham3d_Note&quot;&gt;💬 تلگرام سازنده&lt;/a&gt;
  &amp;nbsp;•&amp;nbsp;
  &lt;a href=&quot;https://github.com/Ham3d-s&quot;&gt;🐙 گیت‌هاب سازنده&lt;/a&gt;
&lt;/p&gt;

&lt;/div&gt;

---

&lt;div dir=&quot;rtl&quot;&gt;

## &rlm;🇮🇷 معرفی جامع (فارسی)

&rlm;**TimeHover** یک دستیار دسکتاپ بومی، فوق‌سبک (حدود ۱۱۰ کیلوبایت، بدون نیاز به نصب و بدون هیچ‌گونه وابستگی اضافی) با طراحی شیشه‌ای **Fluent Acrylic** است. به محض اینکه نشانگر ماوس را روی ساعت تسک‌بار ویندوز ۱۰ یا ۱۱ ببرید، بدون اینکه فوکوس پنجره فعال شما گرفته شود، یک پنجره شیشه‌ای روان بالا می‌آید و مهم‌ترین اطلاعات روزمره‌تان را در یک نگاه نمایش می‌دهد.

&lt;/div&gt;

> [!TIP]
> &rlm;برای دیدن پیش‌نمایش زنده و تعاملی برنامه (تست تم‌ها، هاور ساعت و شبیه‌ساز هایبرنت برق من) وارد **[لندینگ پیج رسمی TimeHover](https://ham3d-s.github.io/TimeHover/)** شوید.

&lt;div dir=&quot;rtl&quot;&gt;

### جدول کامل امکانات و معماری فنی

| بخش | قابلیت‌ها و جزئیات فنی |
| ---: | ---: |
| **هاور بومی ویندوز ۱۰ و ۱۱** | تشخیص دقیق ناحیه ساعت تسک‌بار (`TrayClockWClass` در ویندوز ۱۰ و ناحیه XAML ساعت در ویندوز ۱۱)، پشتیبانی چندمانیتوره و DPIهای مختلف، عدم دریافت فوکوس (`WS_EX_NOACTIVATE`) و قفل خودکار درون کادر صفحه (`WorkArea`) در تمام مقیاس‌ها (۸۵٪ تا ۱۲۵٪) |
| **تقویم سه‌گانه زنده (`time.ir`)** | همگام‌سازی ساعت رسمی ایران از هدر `Date` سرور `time.ir`، نمایش هم‌زمان تاریخ خورشیدی، هجری قمری و میلادی، نمایش مناسبت‌ها و تعطیلات رسمی روز، محاسبه دقیق آفلاین و جدول تقویم ماهانه اختیاری (به‌صورت پیش‌فرض خاموش برای حفظ مینیمال بودن) |
| **آب‌وهوا و آلودگی هوا (۳ منبع)** | نمایش دمای فعلی، سردترین و گرم‌ترین دمای روز و بج رنگی شاخص کیفیت هوا (**پاک، سالم، ناسالم، آلوده، بسیار آلوده، خطرناک**) با سوییچ خودکار ضدقطعی بین `Open-Meteo`، `wttr.in` و `MET Norway (Yr.no)` و پشتیبانی از ۲۵ شهر ایران یا تشخیص خودکار موقعیت |
| **میانگین لحظه‌ای تتر (۵ صرافی)** | استعلام هم‌زمان و بدون نیاز به توکن از **نوبیتکس، والکس، تبدیل، رمزینکس و بیت‌پین**، حذف خودکار قیمت‌های پرت (بیش از ۱۵٪ اختلاف با میانه) و نمایش جزئیات تک‌تک صرافی‌ها با هاور روی کارت تتر |
| **برق من + OTP + هشدار صوتی** | اتصال مستقیم به سامانه برق من (`uiapi2.saapa.ir`) با نمایش **روز هفته + بازه ساعت + تاریخ خاموشی**، ورود پیامکی (OTP) درون‌برنامه‌ای (خودکار و دستی)، و دو نوبت هشدار صوتی و نوتیفیکیشن شیشه‌ای قابل شخصی‌سازی (پیش‌فرض: ۳ ساعت و ۳۰ دقیقه قبل از خاموشی) |
| **هایبرنت هوشمند پیش از خاموشی** | ۵ دقیقه قبل از شروع خاموشی (قابل تنظیم)، با زنگ هشدار و پنجره شمارش معکوس (قابل لغو تا ۹۰ ثانیه یا زمان دلخواه) سیستم را از طریق `powrprof.dll` وارد حالت **Hibernate** می‌کند تا برنامه‌های باز و اطلاعاتتان نسوزد (همراه با محافظ هوشمند عدم اجرا در لپ‌تاپ با شارژ بالای ۴۰٪) |
| **هوشمند تعطیلات ۲۰ روز آینده** | اسکن خودکار تعطیلات رسمی شمسی و قمری در بازه قابل تنظیم (پیش‌فرض ۲۰ روز) و پیشنهاد هوشمند تعطیلات متصل یا سفر چندروزه با ۱ تا ۲ روز مرخصی؛ در صورت نبود فرصت، کاملاً مخفی می‌ماند |
| **شخصی‌سازی زنده و `v2rayN`** | ۶ تم رنگی (۵ تم تیره شیشه‌ای + حالت روشن شیشه‌ای)، تغییر زنده فونت، مقیاس، شفافیت، گردی گوشه و افکت Acrylic، تأیید هوشمند رفرش (`✓` سبز / `!` زرد با گزارش تک‌تک سرویس‌ها) و انتخاب مسیر شبکه (**پیش‌فرض سیستم، پروکسی `v2rayN` یا مستقیم**) به تفکیک هر ماژول |

### نصب و اجرای سریع

#### ۱. ویندوز ۱۰ و ویندوز ۱۱ (فایل تک و بدون نصب)
1. از صفحه **[آخرین ریلیز گیت‌هاب](https://github.com/Ham3d-s/TimeHover/releases/latest)** فایل `TimeHover.exe` را دانلود کنید.
2. روی آن دابل‌کلیک کنید (از `.NET Framework 4.8` داخلی ویندوز استفاده می‌کند و به هیچ پیش‌نیازی احتیاج ندارد).
3. برای اجرای همیشگی با شروع ویندوز، روی آیکون روزشمار کنار ساعت راست‌کلیک کرده و **«اجرای خودکار با ویندوز»** را تیک بزنید.

#### ۲. لینوکس (Ubuntu / Fedora / Arch)
فایل `TimeHover-Linux.tar.gz` را از **[Releases](https://github.com/Ham3d-s/TimeHover/releases/latest)** دانلود و استخراج کنید، سپس دستور زیر را اجرا کنید:

&lt;/div&gt;

&lt;div dir=&quot;ltr&quot;&gt;

```bash
chmod +x install.sh && ./install.sh
```

&lt;/div&gt;

> [!NOTE]
> &rlm;نسخه لینوکس تنها به `python3` و بسته استاندارد `python3-tk` نیاز دارد و بدون هیچ کتابخانه اضافی (`pip`) اجرا می‌شود.

&lt;div dir=&quot;rtl&quot;&gt;

&lt;details dir=&quot;rtl&quot;&gt;
&lt;summary&gt;&lt;strong&gt;⚡ راهنمای فعال‌سازی خاموشی «برق من» (ورود پیامکی OTP یا توکن دستی)&lt;/strong&gt;&lt;/summary&gt;
&lt;br /&gt;

1. در پنجره TimeHover روی آیکون تنظیمات (`⚙`) بزنید و وارد تب **«برق من»** شوید.
2. **شناسه قبض ۱۳ رقمی** منزل خود را وارد کنید.
3. **روش سریع (OTP درون‌برنامه‌ای):** شماره موبایل خود را وارد کنید، روی **«ارسال کد»** بزنید و پس از دریافت پیامک، کد را وارد کرده و **«تأیید و دریافت توکن»** را بزنید.
4. **روش جایگزین (توکن دستی):** در مرورگر وارد `bargheman.com` شوید، با `F12` تب **Network** را باز کنید، صفحه خاموشی‌ها را ببینید و مقدار `Authorization` (پس از `Bearer `) را در فیلد توکن دستی کپی کنید.
5. تمام اطلاعات شما صرفاً به‌صورت محلی در مسیر `%AppData%\TimeHover\settings.conf` روی سیستم خودتان ذخیره می‌شود.

&lt;/details&gt;

&lt;details dir=&quot;rtl&quot;&gt;
&lt;summary&gt;&lt;strong&gt;🛡️ تنظیمات شبکه و سازگاری با v2rayN&lt;/strong&gt;&lt;/summary&gt;
&lt;br /&gt;

به‌صورت پیش‌فرض تمام سرویس‌ها روی **«پیش‌فرض سیستم»** تنظیم شده‌اند تا با قوانین مسیریابی `v2rayN` شما (مثل `IR-مستقیم، بقیه پراکسی`) سازگار باشند و در صورت خطا به‌طور خودکار مسیر جایگزین را امتحان کنند. در صورت نیاز می‌توانید در تب **«عمومی ← شبکه و پروکسی (v2rayN)»** پورت محلی (پیش‌فرض `127.0.0.1:10808`) و مسیر هر بخش (آب‌وهوا، تتر، `time.ir`، برق من) را جداگانه تعیین کنید.

&lt;/details&gt;

&lt;details dir=&quot;rtl&quot;&gt;
&lt;summary&gt;&lt;strong&gt;🏗️ ساختار فنی مخزن و ساخت دستی از سورس&lt;/strong&gt;&lt;/summary&gt;
&lt;br /&gt;

برای ساخت دستی روی ویندوز بدون نیاز به Visual Studio، وارد پوشه `src/` شده و روی `Build.bat` دابل‌کلیک کنید تا `TimeHover.exe` در کمتر از ۲ ثانیه با کامپایلر داخلی ویندوز (`csc.exe`) ساخته و اجرا شود.

&lt;div dir=&quot;ltr&quot;&gt;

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
│   ├── HolidayPlannerService.cs # 20-day Iranian Solar/Lunar holiday & bridge-leave engine
│   ├── ThemePalette.cs          # 6 live dark & frosted-light glass themes
│   ├── AppSettings.cs           # Persistent local config (%AppData%\TimeHover\settings.conf)
│   ├── AboutCreatorBuilder.cs   # Creator profile card & BSAL-1.0 license view
│   ├── WindowBlurHelper.cs      # Win32 Acrylic blur & WS_EX_NOACTIVATE helper
│   ├── TrayIconManager.cs       # Dynamic Persian day-number tray icon & context menu
│   ├── TimeHover.ico            # Multi-size vector-rendered application icon
│   ├── creator.jpg              # Embedded creator portrait resource
│   └── Build.bat                # Zero-dependency one-click Windows compiler script
├── linux/                       # Lightweight Linux edition (timehover.py + install.sh)
├── docs/                        # Interactive Landing Page (GitHub Pages / Cloudflare Pages)
└── .github/workflows/           # Automated Windows .exe & Linux .tar.gz GitHub Release CI/CD
```

&lt;/div&gt;

&lt;/details&gt;

### سازنده و مجوز انتشار (BSAL-1.0)

&lt;table dir=&quot;rtl&quot;&gt;
  &lt;tr&gt;
    &lt;td align=&quot;center&quot; width=&quot;110&quot;&gt;
      &lt;img src=&quot;src/creator.jpg&quot; alt=&quot;حامد صالحی&quot; width=&quot;84&quot; /&gt;
    &lt;/td&gt;
    &lt;td align=&quot;right&quot; dir=&quot;rtl&quot;&gt;
      &lt;strong&gt;حامد صالحی (Hamed Salehi)&lt;/strong&gt; — &lt;em&gt;Creator &amp;amp; Security Researcher&lt;/em&gt;&lt;br /&gt;
      طراح و توسعه‌دهنده TimeHover.&lt;br /&gt;&lt;br /&gt;
      &lt;a href=&quot;https://t.me/Ham3d_Note&quot;&gt;&lt;img src=&quot;https://img.shields.io/badge/Telegram-@Ham3d__Note-26A5E4?style=flat-square&amp;logo=telegram&amp;logoColor=white&quot; alt=&quot;Telegram&quot; /&gt;&lt;/a&gt;
      &amp;nbsp;
      &lt;a href=&quot;https://github.com/Ham3d-s&quot;&gt;&lt;img src=&quot;https://img.shields.io/badge/GitHub-Ham3d--s-181717?style=flat-square&amp;logo=github&amp;logoColor=white&quot; alt=&quot;GitHub&quot; /&gt;&lt;/a&gt;
    &lt;/td&gt;
  &lt;/tr&gt;
&lt;/table&gt;

&lt;/div&gt;

> [!IMPORTANT]
> &rlm;**مجوز رسمی BSAL-1.0 (استفاده غیرتجاری و الزام حفظ نام سازنده):** استفاده شخصی، آموزشی، پژوهشی و بشردوستانه از این اثر کاملاً آزاد است؛ اما هرگونه استفاده تجاری، فروش، یا حذف و تغییر نام و لینک سازنده اصلی در نسخه‌های فورک‌شده اکیداً ممنوع است. متن کامل حقوقی در فایل [LICENSE](https://www.google.com/search?q=LICENSE) قرار دارد.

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
| **Live Theming & Per-Module `v2rayN` Routing** | 6 live themes (5 dark glass palettes + Frosted Light), real-time font/scale/opacity/radius controls, honest per-service refresh telemetry (`✓` / `!` with hover report), and per-module routing (**System Proxy / `v2rayN` local mixed proxy / Direct**) with automatic failover |

### Quick Start

* **Windows 10 & 11 (Portable `.exe`):** Download `TimeHover.exe` from the **[Latest Release](https://github.com/Ham3d-s/TimeHover/releases/latest)** and double-click—zero installation or external runtime required (uses built-in `.NET Framework 4.8`).
* **Linux (Ubuntu / Fedora / Arch):** Download and extract `TimeHover-Linux.tar.gz` from **[Releases](https://github.com/Ham3d-s/TimeHover/releases/latest)** and run:

```bash
chmod +x install.sh && ./install.sh
```

* **Build from Source (No IDE needed):** Open `src/` and double-click `Build.bat` to compile a standalone `TimeHover.exe` (with embedded icon and assets) in ~2 seconds using Windows' built-in `csc.exe`. Automated CI/CD builds for Windows & Linux are configured in `.github/workflows/release.yml`.

### Author & License (`BSAL-1.0`)

Designed and built by **Hamed Salehi** (*Creator & Security Researcher*) — [Telegram](https://t.me/Ham3d_Note) • [GitHub](https://github.com/Ham3d-s)

Released under the **BSAL-1.0 (Non-Commercial Attribution License)**. Personal, educational, research, and humanitarian use is freely permitted. Commercial use, resale, or removal/obscuration of the original author's attribution and links in forks or derivative works is strictly prohibited without prior written consent. See [LICENSE](https://www.google.com/search?q=LICENSE) for full terms.
