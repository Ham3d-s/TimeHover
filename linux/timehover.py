#!/usr/bin/env python3
"""
TimeHover Linux Edition (v2.0.0) - by Hamed Salehi (BSAL-1.0)
Full-featured Fluent Glass desktop assistant for Linux (Ubuntu/Fedora/Arch/KDE/GNOME)
with feature parity to Windows: Tri-Calendar (time.ir), Monthly Grid, 20-Day Holiday Planner,
3-Source Weather + 5-Source Iranian/Global AQI (25 cities), 5-Exchange USDT Average,
BargheMan Outages + In-App OTP + Pre-Outage Alerts & Auto-Hibernate, 6 Live Themes,
Per-Module Proxy/v2rayN Routing, and Multi-Monitor Smart Positioning.
Requires only Python 3 + python3-tk (zero third-party pip packages).
"""
import datetime
import json
import math
import os
import re
import statistics
import subprocess
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
import tkinter as tk
from tkinter import ttk

_FALLBACK_VERSION = "v2.0.0"
def _load_app_version():
    try:
        vf = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "VERSION")
        if os.path.exists(vf):
            with open(vf, "r", encoding="utf-8") as f:
                v = f.read().strip()
            if v:
                return "v" + v.lstrip("v")
    except Exception:
        pass
    return _FALLBACK_VERSION

APP_VERSION = _load_app_version()
PERSIAN_DIGITS = str.maketrans("0123456789", "۰۱۲۳۴۵۶۷۸۹")
ASCII_DIGITS = str.maketrans("۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩", "01234567890123456789")
SHAMSI_MONTHS = ["فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"]
QAMARI_MONTHS = ["محرم", "صفر", "ربیع‌الاول", "ربیع‌الثانی", "جمادی‌الاول", "جمادی‌الثانی", "رجب", "شعبان", "رمضان", "شوال", "ذی‌القعده", "ذی‌الحجه"]
WEEKDAYS_FA = ["دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه", "یکشنبه"]
WEEKDAYS_SHORT = ["ش", "ی", "د", "س", "چ", "پ", "ج"]

IRAN_CITIES = [
    ("تهران", "tehran", 35.6892, 51.3890),
    ("مشهد", "mashhad", 36.2972, 59.6067),
    ("اصفهان", "isfahan", 32.6546, 51.6680),
    ("کرج", "karaj", 35.8400, 50.9391),
    ("شیراز", "shiraz", 29.5918, 52.5837),
    ("تبریز", "tabriz", 38.0962, 46.2738),
    ("اهواز", "ahvaz", 31.3183, 48.6706),
    ("قم", "qom", 34.6416, 50.8746),
    ("کرمانشاه", "kermanshah", 34.3142, 47.0650),
    ("ارومیه", "urmia", 37.5527, 45.0761),
    ("رشت", "rasht", 37.2808, 49.5832),
    ("یزد", "yazd", 31.8974, 54.3569),
    ("کرمان", "kerman", 30.2839, 57.0834),
    ("زاهدان", "zahedan", 29.4963, 60.8629),
    ("همدان", "hamadan", 34.7992, 48.5146),
    ("اراک", "arak", 34.0917, 49.6892),
    ("ساری", "sari", 36.5633, 53.0601),
    ("بندرعباس", "bandar-abbas", 27.1865, 56.2808),
    ("قزوین", "qazvin", 36.2688, 50.0041),
    ("اردبیل", "ardabil", 38.2498, 48.2933),
    ("بوشهر", "bushehr", 28.9234, 50.8203),
    ("سنندج", "sanandaj", 35.3219, 46.9862),
    ("گرگان", "gorgan", 36.8427, 54.4439),
    ("زنجان", "zanjan", 36.6736, 48.4787),
    ("کیش", "kish", 26.5325, 53.9868),
]

THEMES = {
    "emerald": {"name": "زمرد شب", "bg": "#111622", "card": "#1A2233", "border": "#2A3447", "accent": "#34D399", "fg": "#F8FAFC", "muted": "#94A3B8"},
    "sapphire": {"name": "آبی اقیانوسی", "bg": "#0F172A", "card": "#172540", "border": "#243B61", "accent": "#38BDF8", "fg": "#F8FAFC", "muted": "#94A3B8"},
    "violet": {"name": "بنفش کیهانی", "bg": "#171326", "card": "#231D38", "border": "#362C54", "accent": "#A78BFA", "fg": "#F8FAFC", "muted": "#A1A1AA"},
    "amber": {"name": "طلایی گرم", "bg": "#1C1712", "card": "#29221A", "border": "#423629", "accent": "#FBBF24", "fg": "#FEFCE8", "muted": "#A8A29E"},
    "sunset": {"name": "غروب خورشیدی", "bg": "#23151B", "card": "#311C23", "border": "#522A32", "accent": "#FB923C", "fg": "#FFF7ED", "muted": "#C29B89"},
    "rose": {"name": "رز شبانه", "bg": "#1D1219", "card": "#2B1B25", "border": "#442A3A", "accent": "#FB7185", "fg": "#FFF1F2", "muted": "#A1A1AA"},
    "light": {"name": "روشن شیشه‌ای", "bg": "#F1F5F9", "card": "#FFFFFF", "border": "#CBD5E1", "accent": "#059669", "fg": "#0F172A", "muted": "#475569"},
}

FIXED_SHAMSI_HOLIDAYS = {
    (1, 1): "جشن نوروز", (1, 2): "عید نوروز", (1, 3): "عید نوروز", (1, 4): "عید نوروز",
    (1, 12): "روز جمهوری اسلامی", (1, 13): "روز طبیعت (سیزده‌بدر)",
    (3, 14): "رحلت امام خمینی (ره)", (3, 15): "قیام ۱۵ خرداد",
    (11, 22): "پیروزی انقلاب اسلامی", (12, 29): "ملی شدن صنعت نفت",
}

FIXED_QAMARI_HOLIDAYS = {
    (1, 9): "تاسوعای حسینی", (1, 10): "عاشورای حسینی", (2, 20): "اربعین حسینی",
    (2, 28): "رحلت پیامبر (ص) و شهادت امام حسن (ع)", (2, 30): "شهادت امام رضا (ع)",
    (3, 8): "شهادت امام حسن عسکری (ع)", (3, 17): "میلاد پیامبر (ص) و امام صادق (ع)",
    (6, 3): "شهادت حضرت فاطمه (س)", (7, 13): "ولادت امام علی (ع)", (7, 27): "مبعث پیامبر (ص)",
    (8, 15): "ولادت حضرت مهدی (عج)", (9, 21): "شهادت امام علی (ع)",
    (10, 1): "عید سعید فطر", (10, 2): "تعطیلات عید فطر", (10, 25): "شهادت امام صادق (ع)",
    (12, 10): "عید سعید قربان", (12, 18): "عید سعید غدیر خم",
}


def to_fa(s):
    return str(s).translate(PERSIAN_DIGITS)


def to_ascii_digits(s):
    return str(s).translate(ASCII_DIGITS)


def gregorian_to_jalali(gy, gm, gd):
    g_d_m = [0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334]
    gy2 = gy + 1 if gm > 2 else gy
    days = 355666 + (365 * gy) + ((gy2 + 3) // 4) - ((gy2 + 99) // 100) + ((gy2 + 399) // 400) + gd + g_d_m[gm - 1]
    jy = -1595 + (33 * (days // 12053))
    days %= 12053
    jy += 4 * (days // 1461)
    days %= 1461
    if days > 365:
        jy += (days - 1) // 365
        days = (days - 1) % 365
    jm = 1 + (days // 31) if days < 186 else 7 + ((days - 186) // 30)
    jd = 1 + (days % 31) if days < 186 else 1 + ((days - 186) % 30)
    return jy, jm, jd


def is_jalali_leap(jy):
    return (((((jy - 474) % 2820) + 474) + 38) * 682) % 2816 < 682


def jalali_month_days(jy, jm):
    if jm <= 6:
        return 31
    if jm <= 11:
        return 30
    return 30 if is_jalali_leap(jy) else 29


def gregorian_to_hijri(d, adjustment=0):
    dt = d + datetime.timedelta(days=adjustment)
    y, m, day = dt.year, dt.month, dt.day
    if m <= 2:
        y -= 1
        m += 12
    a = y // 100
    b = 2 - a + (a // 4)
    jd = int(365.25 * (y + 4716)) + int(30.6001 * (m + 1)) + day + b - 1524
    l = jd - 1948440 + 10632
    n = (l - 1) // 10631
    l = l - 10631 * n + 354
    j = ((10985 - l) // 5316) * ((50 * l) // 17719) + (l // 5670) * ((43 * l) // 15238)
    l = l - ((30 - j) // 15) * ((17719 * j) // 50) - (j // 16) * ((15238 * j) // 43) + 29
    hm = (24 * l) // 709
    hd = l - (709 * hm) // 24
    hy = 30 * n + j - 30
    hm = max(1, min(12, hm))
    hd = max(1, min(30, hd))
    return hy, hm, hd


def is_holiday(d, hijri_adj=0, thursday_off=False):
    if d.weekday() == 4:  # Friday
        return True, "جمعه"
    if thursday_off and d.weekday() == 3:
        return True, "پنج‌شنبه"
    _, jm, jd = gregorian_to_jalali(d.year, d.month, d.day)
    if (jm, jd) in FIXED_SHAMSI_HOLIDAYS:
        return True, FIXED_SHAMSI_HOLIDAYS[(jm, jd)]
    _, hm, hd = gregorian_to_hijri(d, hijri_adj)
    if (hm, hd) in FIXED_QAMARI_HOLIDAYS:
        return True, FIXED_QAMARI_HOLIDAYS[(hm, hd)]
    return False, ""


def find_holiday_opportunity(today, settings):
    days_ahead = max(7, min(60, int(settings.get("holiday_lookahead_days", 20))))
    max_bridge = max(0, min(2, int(settings.get("max_bridge_leave_days", 1))))
    thurs_off = bool(settings.get("thursday_is_weekend", False))
    hijri_adj = int(settings.get("hijri_adjustment", 0))

    flags = []
    for i in range(days_ahead):
        d = today + datetime.timedelta(days=i)
        hol, name = is_holiday(d, hijri_adj, thurs_off)
        flags.append((d, hol, name))

    best = None
    for i in range(len(flags)):
        if not flags[i][1]:
            continue
        bridges_used = 0
        j = i
        while j < len(flags):
            if flags[j][1]:
                j += 1
            elif bridges_used < max_bridge and (j + 1 < len(flags)) and flags[j + 1][1]:
                bridges_used += 1
                j += 1
            else:
                break
        span = j - i
        if span >= 3:
            cand = (span, -bridges_used, flags[i][0], flags[j - 1][0], bridges_used)
            if best is None or cand[:2] > best[:2]:
                best = cand
    if not best:
        return None
    span, _, d1, d2, bridges = best
    _, m1, day1 = gregorian_to_jalali(d1.year, d1.month, d1.day)
    _, m2, day2 = gregorian_to_jalali(d2.year, d2.month, d2.day)
    if bridges == 0:
        headline = f"فرصت سفر {to_fa(span)} روزه بدون مرخصی!"
    else:
        headline = f"با {to_fa(bridges)} روز مرخصی، {to_fa(span)} روز سفر برو!"
    detail = f"از {to_fa(day1)} {SHAMSI_MONTHS[m1 - 1]} تا {to_fa(day2)} {SHAMSI_MONTHS[m2 - 1]}"
    return headline, detail


# ---------------- Settings Persistence (0600 secure permissions) ----------------
def default_settings():
    return {
        "theme_id": "emerald",
        "opacity": 0.94,
        "show_monthly_calendar": False,
        "show_weather_aqi": True,
        "show_holiday_planner": True,
        "show_usdt_price": True,
        "show_bargheman": True,
        "hijri_adjustment": 0,
        "weather_city": "AUTO",
        "holiday_lookahead_days": 20,
        "thursday_is_weekend": False,
        "max_bridge_leave_days": 1,
        "clipboard_lens_enabled": True,
        "clipboard_lens_currency": True,
        "clipboard_lens_dates": True,
        "show_connection_pulse": True,
        "pulse_interval_seconds": 60,
        "show_solar_rhythm": True,
        "solar_adaptive_theme": False,
        "solar_schedule_mode": "Solar",
        "solar_day_theme": "light",
        "solar_golden_enabled": True,
        "solar_golden_theme": "sunset",
        "solar_golden_minutes": 45,
        "solar_night_theme": "emerald",
        "solar_custom_day_hour": 7,
        "solar_custom_night_hour": 19,
        "solar_custom_opacity": False,
        "solar_day_opacity": 0.95,
        "solar_golden_opacity": 0.93,
        "solar_night_opacity": 0.90,
        "tray_telemetry_enabled": True,
        "tray_telemetry_metric": "AQI",
        "keyboard_rescue_enabled": True,
        "keyboard_rescue_autowatch": True,
        "keyboard_rescue_direction": "Auto",
        "keyboard_rescue_layout": "Standard",
        "market_enabled_assets": "USDT,BTC,GRAM",
        "market_default_asset": "USDT",
        "market_display_unit": "Both",
        "proxy_enabled": True,
        "proxy_host": "127.0.0.1",
        "proxy_port": 10808,
        "route_weather": "System",
        "route_usdt": "System",
        "route_bargheman": "System",
        "bargheman_bill_id": "",
        "bargheman_mobile": "",
        "bargheman_token": "",
        "outage_alerts_enabled": True,
        "alert1_minutes": 180,
        "alert2_minutes": 30,
        "auto_hibernate_enabled": True,
        "auto_hibernate_before_minutes": 5,
        "auto_hibernate_countdown_sec": 90,
        "auto_hibernate_action": "Hibernate",
        "skip_healthy_battery": True,
    }


def settings_path():
    cfg_dir = os.path.join(os.path.expanduser("~"), ".config", "timehover")
    os.makedirs(cfg_dir, exist_ok=True)
    return os.path.join(cfg_dir, "settings.json")


def load_settings():
    s = default_settings()
    try:
        p = settings_path()
        if os.path.exists(p):
            with open(p, "r", encoding="utf-8") as f:
                data = json.load(f)
            if isinstance(data, dict):
                s.update(data)
    except Exception:
        pass
    return s


def save_settings(s):
    try:
        p = settings_path()
        with open(p, "w", encoding="utf-8") as f:
            json.dump(s, f, ensure_ascii=False, indent=2)
        try:
            os.chmod(p, 0o600)
        except Exception:
            pass
    except Exception:
        pass


# ---------------- Smart HTTP Client with Per-Module Routing ----------------
def build_opener(route_mode, settings):
    if route_mode == "Direct":
        return urllib.request.build_opener(urllib.request.ProxyHandler({}))
    if route_mode == "Proxy" and settings.get("proxy_enabled", True):
        host = str(settings.get("proxy_host", "127.0.0.1")).strip() or "127.0.0.1"
        port = int(settings.get("proxy_port", 10808))
        proxy_url = f"http://{host}:{port}"
        return urllib.request.build_opener(urllib.request.ProxyHandler({"http": proxy_url, "https": proxy_url}))
    return urllib.request.build_opener()


def http_request(url, route_mode="System", settings=None, timeout=7, method="GET", data=None, headers=None):
    settings = settings or {}
    modes = [route_mode]
    for m in ("System", "Proxy", "Direct"):
        if m not in modes:
            modes.append(m)
    req_headers = {"User-Agent": "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 TimeHover/1.0"}
    if headers:
        req_headers.update(headers)
    for m in modes:
        try:
            opener = build_opener(m, settings)
            req = urllib.request.Request(url, data=data, headers=req_headers, method=method)
            with opener.open(req, timeout=timeout) as r:
                return r.read().decode("utf-8", "ignore")
        except Exception:
            continue
    return ""


# ---------------- AQI & Weather (3 Weather + 5 Iranian/Global AQI) ----------------
def pm25_to_us_aqi(pm25):
    c = math.floor(max(0.0, float(pm25)) * 10.0) / 10.0
    for c_lo, c_hi, i_lo, i_hi in ((0.0, 9.0, 0, 50), (9.1, 35.4, 51, 100), (35.5, 55.4, 101, 150),
                                   (55.5, 125.4, 151, 200), (125.5, 225.4, 201, 300), (225.5, 325.4, 301, 500)):
        if c <= c_hi:
            return round(((i_hi - i_lo) / (c_hi - c_lo)) * (c - c_lo) + i_lo)
    return 500


def map_aqi_label(aqi):
    if aqi <= 50: return "پاک", "#34D399"
    if aqi <= 100: return "سالم", "#A3E635"
    if aqi <= 150: return "ناسالم (حساس)", "#FBBF24"
    if aqi <= 200: return "آلوده", "#FB923C"
    if aqi <= 300: return "بسیار آلوده", "#F87171"
    return "خطرناک", "#C084FC"


def map_wmo(code):
    if code == 0: return "☀", "آفتابی"
    if code <= 3: return "⛅", "نیمه‌ابری"
    if code in (45, 48): return "🌫", "مه‌آلود"
    if 51 <= code <= 67: return "🌧", "بارانی"
    if 71 <= code <= 77: return "❄", "برفی"
    if 80 <= code <= 82: return "🌦", "رگبار"
    if code >= 95: return "⛈", "طوفانی"
    return "☁", "ابری"


def resolve_city(configured_city, settings):
    if configured_city and configured_city != "AUTO":
        for c in IRAN_CITIES:
            if c[0] == configured_city:
                return c
    raw = http_request("http://ip-api.com/json/?fields=status,city,lat,lon", "Direct", settings, timeout=4)
    if raw:
        try:
            d = json.loads(raw)
            if d.get("status") == "success":
                en = str(d.get("city", "Tehran")).lower()
                for c in IRAN_CITIES:
                    if c[1] in en:
                        return c
                return (d.get("city", "تهران"), en.replace(" ", "-"), float(d["lat"]), float(d["lon"]))
        except Exception:
            pass
    return IRAN_CITIES[0]


def fetch_aqi_multi(city_tuple, settings):
    name_fa, name_en, lat, lon = city_tuple
    route = settings.get("route_weather", "System")

    # 1. Tehran official airnow.tehran.ir (Direct)
    if name_fa == "تهران" or name_en == "tehran":
        for u in ("https://airnow.tehran.ir/", "http://airnow.tehran.ir/"):
            html = http_request(u, "Direct", settings, timeout=5)
            if html:
                norm = to_ascii_digits(html)
                for pat in (r'id\s*=\s*["\'][^"\']*lblAqi3h[^"\']*["\'][^>]*>\s*(\d{1,3})',
                            r'id\s*=\s*["\'][^"\']*lblAqi24h[^"\']*["\'][^>]*>\s*(\d{1,3})',
                            r'id\s*=\s*["\'][^"\']*lblAqi[^"\']*["\'][^>]*>\s*(\d{1,3})'):
                    m = re.search(pat, norm, re.I)
                    if m and 5 <= int(m.group(1)) <= 500:
                        return int(m.group(1)), "airnow.tehran.ir"

    # 2. Iran DOE aqms.doe.ir (Direct)
    for u in ("https://aqms.doe.ir/Home/LoadAQIMap?type=2", "http://aqms.doe.ir/Home/LoadAQIMap?type=2"):
        raw = http_request(u, "Direct", settings, timeout=6)
        if raw and "AQI" in raw:
            try:
                arr = json.loads(to_ascii_digits(raw))
                vals = []
                for st in arr if isinstance(arr, list) else []:
                    aqi = st.get("AQI")
                    if aqi is None:
                        continue
                    aqi = int(round(float(aqi)))
                    if not (5 <= aqi <= 500):
                        continue
                    s_text = json.dumps(st, ensure_ascii=False)
                    if name_fa in s_text:
                        vals.append(aqi)
                    else:
                        slat = st.get("Latitude") or st.get("Lat")
                        slon = st.get("Longitude") or st.get("Lon")
                        if slat and slon and abs(float(slat) - lat) <= 0.45 and abs(float(slon) - lon) <= 0.45:
                            vals.append(aqi)
                if vals:
                    return int(round(statistics.median(vals))), "aqms.doe.ir"
            except Exception:
                pass

    # 3. Open-Meteo Air Quality (auto + cams_global fallback)
    for suffix in ("", "&domains=cams_global"):
        u = f"https://air-quality-api.open-meteo.com/v1/air-quality?latitude={lat:.4f}&longitude={lon:.4f}&current=us_aqi,european_aqi,pm2_5,pm10&hourly=us_aqi,pm2_5&timezone=auto&forecast_days=1{suffix}"
        raw = http_request(u, route, settings, timeout=7)
        if raw:
            try:
                d = json.loads(raw)
                cur = d.get("current") or {}
                if cur.get("us_aqi") is not None:
                    return int(round(cur["us_aqi"])), "Open-Meteo"
                if cur.get("pm2_5") is not None:
                    return pm25_to_us_aqi(cur["pm2_5"]), "Open-Meteo (PM2.5)"
                hr_idx = datetime.datetime.now().hour
                hourly = d.get("hourly") or {}
                for k, conv in (("us_aqi", lambda x: int(round(x))), ("pm2_5", pm25_to_us_aqi)):
                    arr = hourly.get(k) or []
                    valid = [(abs(i - hr_idx), v) for i, v in enumerate(arr) if v is not None]
                    if valid:
                        valid.sort(key=lambda x: x[0])
                        return conv(valid[0][1]), "Open-Meteo"
            except Exception:
                pass

    # 4. AQICN / WAQI city page
    for u in (f"https://aqicn.org/city/iran/{name_en}/", f"https://aqicn.org/city/{name_en}/"):
        html = http_request(u, route, settings, timeout=6)
        if html:
            for pat in (r'overall air quality index is\s+(\d{1,3})', r'id=["\']aqiwgtvalue["\'][^>]*>\s*(\d{1,3})', r'"aqi"\s*:\s*(\d{1,3})\b'):
                m = re.search(pat, html, re.I)
                if m and 5 <= int(m.group(1)) <= 500:
                    return int(m.group(1)), "AQICN"

    return None, ""


def fetch_weather_and_aqi(settings):
    city = resolve_city(settings.get("weather_city", "AUTO"), settings)
    name_fa, _, lat, lon = city
    route = settings.get("route_weather", "System")

    aqi_res = [None, ""]
    def aqi_worker():
        aqi_res[0], aqi_res[1] = fetch_aqi_multi(city, settings)

    t = threading.Thread(target=aqi_worker, daemon=True)
    t.start()

    weather = None
    # 1. Open-Meteo
    raw = http_request(f"https://api.open-meteo.com/v1/forecast?latitude={lat:.4f}&longitude={lon:.4f}&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1", route, settings, timeout=7)
    if raw:
        try:
            d = json.loads(raw)
            cur = round(d["current"]["temperature_2m"])
            glyph, label = map_wmo(int(round(d["current"].get("weather_code", 2))))
            mn = round(d["daily"]["temperature_2m_min"][0])
            mx = round(d["daily"]["temperature_2m_max"][0])
            weather = (name_fa, cur, mn, mx, glyph, label, "Open-Meteo")
        except Exception:
            pass

    # 2. wttr.in
    if not weather:
        raw = http_request(f"https://wttr.in/{lat:.4f},{lon:.4f}?format=j1", route, settings, timeout=7, headers={"User-Agent": "curl/8.0"})
        if raw:
            try:
                d = json.loads(raw)
                cc = d["current_condition"][0]
                w0 = d["weather"][0]
                weather = (name_fa, round(float(cc["temp_C"])), round(float(w0["mintempC"])), round(float(w0["maxtempC"])), "⛅", "wttr.in", "wttr.in")
            except Exception:
                pass

    # 3. MET Norway
    if not weather:
        raw = http_request(f"https://api.met.no/weatherapi/locationforecast/2.0/compact?lat={lat:.4f}&lon={lon:.4f}", route, settings, timeout=7, headers={"User-Agent": "TimeHover/1.0 github.com/Ham3d-s"})
        if raw:
            temps = [float(x) for x in re.findall(r'"air_temperature"\s*:\s*(-?\d+(?:\.\d+)?)', raw)[:24]]
            if temps:
                weather = (name_fa, round(temps[0]), round(min(temps)), round(max(temps)), "⛅", "Yr.no", "MET Norway")

    t.join(timeout=8)
    if not weather:
        return None
    return (*weather, aqi_res[0], aqi_res[1])


# ---------------- 5-Exchange Live USDT Average ----------------
def fetch_usdt_5ex(settings):
    route = settings.get("route_usdt", "System")
    prices = []

    def try_nobitex():
        r = http_request("https://apiv2.nobitex.ir/market/stats?srcCurrency=usdt&dstCurrency=rls", route, settings, 6)
        if r:
            p = float(json.loads(r)["stats"]["usdt-rls"]["latest"]) / 10.0
            if p > 10000: prices.append(p)

    def try_wallex():
        r = http_request("https://api.wallex.ir/v1/markets", route, settings, 6)
        if r:
            p = float(json.loads(r)["result"]["symbols"]["USDTTMN"]["stats"]["lastPrice"])
            if p > 10000: prices.append(p)

    def try_tabdeal():
        r = http_request("https://api.tabdeal.org/r/api/v1/trades?symbol=USDTIRT&limit=1", route, settings, 6)
        if r:
            p = float(json.loads(r)[0]["price"])
            if p > 10000: prices.append(p)

    def try_ramzinex():
        r = http_request("https://publicapi.ramzinex.com/exchange/api/v1.0/exchange/pairs/11", route, settings, 6)
        if r:
            d = json.loads(r)["data"]
            p = float(d.get("buy") or d.get("sell") or 0) / 10.0
            if p > 10000: prices.append(p)

    def try_bitpin():
        r = http_request("https://api.bitpin.ir/v1/mkt/markets/", route, settings, 6)
        if r:
            for item in json.loads(r).get("results", []):
                if item.get("code") == "USDT_IRT":
                    p = float(item["price_info"]["price"])
                    if p > 10000: prices.append(p)
                    break

    threads = []
    for fn in (try_nobitex, try_wallex, try_tabdeal, try_ramzinex, try_bitpin):
        def wrap(f=fn):
            try: f()
            except Exception: pass
        th = threading.Thread(target=wrap, daemon=True)
        th.start()
        threads.append(th)
    for th in threads:
        th.join(timeout=7)

    if not prices:
        return 0, 0
    med = statistics.median(prices)
    filtered = [p for p in prices if abs(p - med) / med <= 0.15] or prices
    return round(sum(filtered) / len(filtered)), len(filtered)


# ---------------- BargheMan Outages + In-App OTP ----------------
def bargheman_send_otp(mobile, settings):
    mob = to_ascii_digits(mobile).strip()
    if not re.match(r'^09\d{9}$', mob):
        return False, "شماره موبایل باید ۱۱ رقم و با ۰۹ شروع شود."
    payload = json.dumps({"mobile": mob}).encode("utf-8")
    raw = http_request("https://uiapi2.saapa.ir/api/ebills/SendOtp", settings.get("route_bargheman", "Direct"),
                       settings, 8, method="POST", data=payload,
                       headers={"Content-Type": "application/json", "Accept": "application/json"})
    if raw:
        return True, "کد پیامکی ارسال شد؛ کد دریافتی را وارد کنید."
    return False, "عدم ارتباط با سامانه برق من."


def bargheman_verify_otp(mobile, code, settings):
    mob = to_ascii_digits(mobile).strip()
    otp = to_ascii_digits(code).strip()
    payload = json.dumps({"mobile": mob, "code": otp}).encode("utf-8")
    raw = http_request("https://uiapi2.saapa.ir/api/ebills/VerifyOtp", settings.get("route_bargheman", "Direct"),
                       settings, 8, method="POST", data=payload,
                       headers={"Content-Type": "application/json", "Accept": "application/json"})
    if raw:
        try:
            d = json.loads(raw)
            for k in ("token", "access_token", "jwt", "Token", "AccessToken"):
                if isinstance(d, dict) and d.get(k):
                    return True, "ورود موفق! توکن ذخیره شد.", str(d[k])
                if isinstance(d, dict) and isinstance(d.get("data"), dict) and d["data"].get(k):
                    return True, "ورود موفق! توکن ذخیره شد.", str(d["data"][k])
        except Exception:
            pass
    return False, "کد تایید نامعتبر است یا خطایی رخ داد.", ""


def fetch_bargheman_outages(settings):
    bill = to_ascii_digits(settings.get("bargheman_bill_id", "")).strip()
    tok = str(settings.get("bargheman_token", "")).strip()
    if tok.lower().startswith("bearer "):
        tok = tok[7:].strip()
    if not bill or not tok:
        return "unconfigured", []
    today = datetime.date.today()
    jy, jm, jd = gregorian_to_jalali(today.year, today.month, today.day)
    end_dt = today + datetime.timedelta(days=4)
    ejy, ejm, ejd = gregorian_to_jalali(end_dt.year, end_dt.month, end_dt.day)
    payload = json.dumps({
        "bill_id": bill,
        "from_date": f"{jy:04d}/{jm:02d}/{jd:02d}",
        "to_date": f"{ejy:04d}/{ejm:02d}/{ejd:02d}",
    }).encode("utf-8")
    raw = http_request("https://uiapi2.saapa.ir/api/ebills/PlannedBlackoutsReport",
                       settings.get("route_bargheman", "Direct"), settings, 8, method="POST",
                       data=payload, headers={"Content-Type": "application/json", "Authorization": f"Bearer {tok}"})
    if not raw:
        return "error", []
    try:
        d = json.loads(raw)
        items = d.get("data") if isinstance(d, dict) else d
        if not isinstance(items, list):
            return "ok", []
        out = []
        for it in items:
            dt_str = str(it.get("outage_date", ""))
            st = str(it.get("outage_start_time", ""))
            en = str(it.get("outage_stop_time", ""))
            reason = str(it.get("reason_outage", ""))
            if st and en:
                out.append((dt_str, st, en, reason))
        return "ok", out
    except Exception:
        return "error", []


def read_linux_battery_percent():
    try:
        base = "/sys/class/power_supply"
        if not os.path.isdir(base):
            return None
        for entry in os.listdir(base):
            if entry.startswith("BAT"):
                cap = os.path.join(base, entry, "capacity")
                if os.path.exists(cap):
                    with open(cap, "r") as f:
                        return int(f.read().strip())
    except Exception:
        pass
    return None


def send_linux_notification(title, body):
    try:
        subprocess.Popen(["notify-send", title, body])
    except Exception:
        pass


# ---------------- Multi-Monitor Active Screen Detection ----------------
def get_active_monitor_geometry(root):
    px, py = root.winfo_pointerx(), root.winfo_pointery()
    try:
        out = subprocess.check_output(["xrandr", "--query"], stderr=subprocess.DEVNULL, timeout=2).decode("utf-8", "ignore")
        monitors = []
        for m in re.finditer(r'\bconnected\b(?:\s+primary)?\s+(\d+)x(\d+)\+(-?\d+)\+(-?\d+)', out):
            w, h, x, y = int(m.group(1)), int(m.group(2)), int(m.group(3)), int(m.group(4))
            monitors.append((x, y, w, h))
        for (x, y, w, h) in monitors:
            if x <= px < x + w and y <= py < y + h:
                return x, y, w, h
        if monitors:
            return monitors[0]
    except Exception:
        pass
    return 0, 0, root.winfo_screenwidth(), root.winfo_screenheight()



# ---------------- v2.0.0 Engines: Clipboard Lens, Connection Pulse, Solar Rhythm ----------------
PERSIAN_MONTH_MAP = {m: i + 1 for i, m in enumerate(SHAMSI_MONTHS)}
ENGLISH_MONTH_MAP = {
    "jan": 1, "january": 1, "feb": 2, "february": 2, "mar": 3, "march": 3,
    "apr": 4, "april": 4, "may": 5, "jun": 6, "june": 6, "jul": 7, "july": 7,
    "aug": 8, "august": 8, "sep": 9, "sept": 9, "september": 9, "oct": 10, "october": 10,
    "nov": 11, "november": 11, "dec": 12, "december": 12,
}
TZ_OFFSET_MINUTES = {
    "UTC": 0, "GMT": 0, "Z": 0, "EST": -300, "EDT": -240, "ET": -300,
    "CST": -360, "CDT": -300, "CT": -360, "MST": -420, "MDT": -360, "MT": -420,
    "PST": -480, "PDT": -420, "PT": -480, "BST": 60, "CET": 60, "CEST": 120,
    "EET": 120, "EEST": 180, "TRT": 180, "MSK": 180, "IRST": 210, "IRDT": 210,
    "GST": 240, "IST": 330, "PKT": 300, "SGT": 480, "HKT": 480, "JST": 540,
    "KST": 540, "AEST": 600, "AEDT": 660, "NZST": 720,
}
USD_CROSS_RATES = {
    "USD": 1.0, "USDT": 1.0, "EUR": 1.08, "GBP": 1.27, "AED": 0.2723,
    "TRY": 0.0290, "CAD": 0.725, "AUD": 0.655, "CHF": 1.13, "JPY": 0.0065,
    "CNY": 0.138, "SAR": 0.2666, "QAR": 0.2747,
}
CURRENCY_FA_NAMES = {
    "USD": "دلار", "USDT": "تتر", "EUR": "یورو", "GBP": "پوند", "AED": "درهم",
    "TRY": "لیر", "CAD": "دلار کانادا", "AUD": "دلار استرالیا", "CHF": "فرانک",
    "JPY": "ین", "CNY": "یوان", "SAR": "ریال سعودی", "QAR": "ریال قطر",
}


def jalali_to_gregorian(jy, jm, jd):
    jy += 1595
    days = -355668 + (365 * jy) + ((jy // 33) * 8) + (((jy % 33) + 3) // 4) + jd
    if jm < 7:
        days += (jm - 1) * 31
    else:
        days += ((jm - 7) * 30) + 186
    gy = 400 * (days // 146097)
    days %= 146097
    if days > 36524:
        days -= 1
        gy += 100 * (days // 36524)
        days %= 36524
        if days >= 365:
            days += 1
    gy += 4 * (days // 1461)
    days %= 1461
    if days > 365:
        gy += (days - 1) // 365
        days = (days - 1) % 365
    gd = days + 1
    sal_a = [0, 31, 29 if ((gy % 4 == 0 and gy % 100 != 0) or (gy % 400 == 0)) else 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31]
    gm = 0
    while gm < 13 and gd > sal_a[gm]:
        gd -= sal_a[gm]
        gm += 1
    return datetime.date(gy, gm, gd)


def _resolve_tz_offset(tok):
    if not tok:
        return None
    t = tok.strip().upper()
    if t in TZ_OFFSET_MINUTES:
        return TZ_OFFSET_MINUTES[t]
    m = re.match(r"^([+-])(\d{2}):?(\d{2})$", t)
    if m:
        sign = -1 if m.group(1) == "-" else 1
        h, mn = int(m.group(2)), int(m.group(3))
        if h <= 14 and mn < 60:
            return sign * (h * 60 + mn)
    return None


def _canon_currency(tok):
    s = (tok or "").strip().upper()
    mapping = {
        "$": "USD", "USD": "USD", "دلار": "USD",
        "USDT": "USDT", "تتر": "USDT",
        "€": "EUR", "EUR": "EUR", "یورو": "EUR",
        "£": "GBP", "GBP": "GBP", "پوند": "GBP",
        "AED": "AED", "درهم": "AED",
        "₺": "TRY", "TRY": "TRY", "TL": "TRY", "لیر": "TRY",
        "¥": "JPY", "JPY": "JPY", "CAD": "CAD", "AUD": "AUD",
        "CHF": "CHF", "CNY": "CNY", "SAR": "SAR", "QAR": "QAR",
        "IRT": "IRT", "تومان": "IRT", "تومن": "IRT",
        "IRR": "IRR", "ریال": "IRR",
    }
    return mapping.get(s, "")


def _rel_days(target_date, today_date):
    diff = (target_date - today_date).days
    if diff == 0:
        return "امروز"
    if diff == 1:
        return "فردا"
    if diff == -1:
        return "دیروز"
    return f"{to_fa(diff)} روز دیگر" if diff > 1 else f"{to_fa(abs(diff))} روز پیش"


def analyze_clipboard_text(raw, iran_now, live_usdt_toman, enable_currency=True, enable_dates=True):
    if not raw or not isinstance(raw, str):
        return None
    cleaned = raw.strip()
    if len(cleaned) < 2 or len(cleaned) > 120 or "\n" in cleaned or "\r" in cleaned:
        return None
    norm = to_ascii_digits(cleaned).replace("،", ",").replace("٬", ",").replace("٫", ".")

    # 1. Unix timestamp (10 or 13 digits)
    if enable_dates and re.match(r"^\d{10}(\d{3})?$", norm):
        val = int(norm)
        is_ms = len(norm) == 13
        sec = val / 1000.0 if is_ms else float(val)
        if 946684800 <= sec <= 4102444800:
            utc_dt = datetime.datetime.utcfromtimestamp(sec)
            iran_dt = utc_dt + datetime.timedelta(minutes=210)
            jy, jm, jd = gregorian_to_jalali(iran_dt.year, iran_dt.month, iran_dt.day)
            wd = WEEKDAYS_FA[iran_dt.weekday()]
            return {
                "glyph": "⏱", "badge": "Unix (ms)" if is_ms else "Unix", "accent": "#38BDF8", "raw": cleaned,
                "primary": f"{wd} {to_fa(jd)} {SHAMSI_MONTHS[jm - 1]} {to_fa(jy)} • {to_fa(iran_dt.strftime('%H:%M:%S'))}",
                "secondary": f"میلادی: {utc_dt.strftime('%Y-%m-%d %H:%M')} UTC • {_rel_days(iran_dt.date(), iran_now.date())}",
                "copy": f"{jy:04d}/{jm:02d}/{jd:02d} {iran_dt.strftime('%H:%M:%S')}",
            }

    # 2. ISO 8601 / DateTime with TZ / Time+TZ
    if enable_dates:
        m_iso = re.match(r"^(\d{4})[-/](\d{1,2})[-/](\d{1,2})[T\s](\d{1,2}):(\d{2})(?::(\d{2}))?(?:\.\d+)?\s*(Z|[+-]\d{2}:?\d{2}|[A-Za-z]{2,5})?$", norm, re.I)
        if m_iso:
            y, mo, d, hh, mm = int(m_iso.group(1)), int(m_iso.group(2)), int(m_iso.group(3)), int(m_iso.group(4)), int(m_iso.group(5))
            if 1900 <= y <= 2150 and 1 <= mo <= 12 and 1 <= d <= 31 and 0 <= hh <= 23 and 0 <= mm <= 59:
                try:
                    tz_tok = (m_iso.group(7) or "UTC").upper()
                    off = _resolve_tz_offset(tz_tok)
                    if off is None:
                        off = 0
                    iran_dt = datetime.datetime(y, mo, d, hh, mm) + datetime.timedelta(minutes=210 - off)
                    jy, jm, jd = gregorian_to_jalali(iran_dt.year, iran_dt.month, iran_dt.day)
                    wd = WEEKDAYS_FA[iran_dt.weekday()]
                    return {
                        "glyph": "🌐", "badge": f"تاریخ و زمان ({tz_tok})", "accent": "#A78BFA", "raw": cleaned,
                        "primary": f"{wd} {to_fa(jd)} {SHAMSI_MONTHS[jm - 1]} {to_fa(jy)} • {to_fa(iran_dt.strftime('%H:%M'))} ایران",
                        "secondary": f"{to_fa(f'{jy:04d}/{jm:02d}/{jd:02d}')} • {_rel_days(iran_dt.date(), iran_now.date())}",
                        "copy": f"{jy:04d}/{jm:02d}/{jd:02d} {iran_dt.strftime('%H:%M')}",
                    }
                except ValueError:
                    pass

        m_tz = re.match(r"^(\d{1,2})(?::(\d{2}))?\s*(am|pm)?\s*(UTC|GMT|EST|EDT|ET|CST|CDT|CT|MST|MDT|MT|PST|PDT|PT|BST|CET|CEST|EET|EEST|TRT|MSK|GST|IST|PKT|SGT|HKT|JST|KST|AEST|AEDT|NZST|[+-]\d{2}:?\d{2})$", norm, re.I)
        if m_tz:
            hh = int(m_tz.group(1))
            mm = int(m_tz.group(2) or 0)
            ap = (m_tz.group(3) or "").lower()
            if ap == "pm" and 1 <= hh <= 11:
                hh += 12
            elif ap == "am" and hh == 12:
                hh = 0
            tz_tok = m_tz.group(4).upper()
            off = _resolve_tz_offset(tz_tok)
            if off is not None and 0 <= hh <= 23 and 0 <= mm <= 59:
                utc_today = (iran_now - datetime.timedelta(minutes=210)).date()
                iran_dt = datetime.datetime(utc_today.year, utc_today.month, utc_today.day, hh, mm) + datetime.timedelta(minutes=210 - off)
                day_note = "امروز" if iran_dt.date() == iran_now.date() else ("فردا" if iran_dt.date() > iran_now.date() else "دیروز")
                return {
                    "glyph": "🌐", "badge": f"تبدیل ساعت ({tz_tok})", "accent": "#A78BFA", "raw": cleaned,
                    "primary": f"ساعت {to_fa(iran_dt.strftime('%H:%M'))} به وقت ایران ({day_note})",
                    "secondary": f"تبدیل از {cleaned}",
                    "copy": f"{iran_dt.strftime('%H:%M')} IRST",
                }

    # 3. Currencies & Crypto
    if enable_currency:
        m_pre = re.match(r"^(\$|€|£|₺|¥|USD|USDT|EUR|GBP|AED|TRY|TL|CAD|AUD|CHF|JPY|CNY|SAR|QAR|IRT|IRR)\s*([0-9]{1,3}(?:[,\s][0-9]{3})*(?:\.[0-9]+)?|[0-9]+(?:\.[0-9]+)?)\s*(k|m|میلیون|هزار)?(?:\s*/\s*(?:mo|month|yr|year|ماه|سال))?$", norm, re.I)
        m_suf = re.match(r"^([0-9]{1,3}(?:[,\s][0-9]{3})*(?:\.[0-9]+)?|[0-9]+(?:\.[0-9]+)?)\s*(k|m|میلیون|هزار)?\s*(\$|€|£|₺|¥|USD|USDT|EUR|GBP|AED|TRY|TL|CAD|AUD|CHF|JPY|CNY|SAR|QAR|IRT|IRR|دلار|تتر|یورو|پوند|درهم|لیر|تومان|تومن|ریال)(?:\s*/\s*(?:mo|month|yr|year|ماه|سال))?$", norm, re.I)
        code, amt, mult = "", 0.0, ""
        if m_pre:
            code = _canon_currency(m_pre.group(1))
            amt = float(m_pre.group(2).replace(",", "").replace(" ", ""))
            mult = (m_pre.group(3) or "").lower()
        elif m_suf:
            amt = float(m_suf.group(1).replace(",", "").replace(" ", ""))
            mult = (m_suf.group(2) or "").lower()
            code = _canon_currency(m_suf.group(3))
        if code and amt > 0:
            if mult in ("k", "هزار"):
                amt *= 1000.0
            elif mult in ("m", "میلیون"):
                amt *= 1000000.0
            if live_usdt_toman > 1000:
                if code in ("IRT", "IRR"):
                    toman = amt / 10.0 if code == "IRR" else amt
                    usd = toman / float(live_usdt_toman)
                    usd_s = f"{usd:,.2f}"
                    return {
                        "glyph": "💱", "badge": "تبدیل به دلار", "accent": "#10B981", "raw": cleaned,
                        "primary": f"≈ {to_fa(usd_s)} دلار / تتر",
                        "secondary": f"با تتر {to_fa(f'{int(live_usdt_toman):,}'.replace(',', '٬'))} تومان",
                        "copy": f"${usd_s}",
                    }
                rate = USD_CROSS_RATES.get(code, 1.0)
                toman_val = int(round(amt * rate * live_usdt_toman))
                toman_s = to_fa(f"{toman_val:,}".replace(",", "٬"))
                amt_s = to_fa(f"{int(round(amt)):,}" if abs(amt - round(amt)) < 0.001 else f"{amt:,.2f}")
                cname = CURRENCY_FA_NAMES.get(code, code)
                return {
                    "glyph": "💱", "badge": f"تبدیل {cname}", "accent": "#10B981", "raw": cleaned,
                    "primary": f"{amt_s} {cname} ≈ {toman_s} تومان",
                    "secondary": f"نرخ مبنا: تتر {to_fa(f'{int(live_usdt_toman):,}'.replace(',', '٬'))} تومان",
                    "copy": f"{toman_val:,} تومان",
                }

    # 4. Dates (Jalali & Gregorian)
    if enable_dates:
        m_fa = re.match(r"^(\d{1,2})\s+(فروردین|اردیبهشت|خرداد|تیر|مرداد|شهریور|مهر|آبان|آذر|دی|بهمن|اسفند)(?:\s+(\d{4}))?$", norm)
        if m_fa:
            jd, jm = int(m_fa.group(1)), PERSIAN_MONTH_MAP[m_fa.group(2)]
            jy = int(m_fa.group(3)) if m_fa.group(3) else gregorian_to_jalali(iran_now.year, iran_now.month, iran_now.day)[0]
            try:
                g = jalali_to_gregorian(jy, jm, jd)
                return {
                    "glyph": "📅", "badge": "شمسی ← میلادی", "accent": "#38BDF8", "raw": cleaned,
                    "primary": f"{g.strftime('%d %B %Y')} ({g.strftime('%Y-%m-%d')})",
                    "secondary": f"{WEEKDAYS_FA[g.weekday()]} • {_rel_days(g, iran_now.date())}",
                    "copy": g.strftime("%Y-%m-%d"),
                }
            except ValueError:
                pass

        m_ymd = re.match(r"^(\d{4})[/\-.](\d{1,2})[/\-.](\d{1,2})$", norm)
        if m_ymd:
            y, m, d = int(m_ymd.group(1)), int(m_ymd.group(2)), int(m_ymd.group(3))
            if 1300 <= y <= 1500 and 1 <= m <= 12 and 1 <= d <= 31:
                try:
                    g = jalali_to_gregorian(y, m, d)
                    return {
                        "glyph": "📅", "badge": "شمسی ← میلادی", "accent": "#38BDF8", "raw": cleaned,
                        "primary": f"{g.strftime('%d %B %Y')} ({g.strftime('%Y-%m-%d')})",
                        "secondary": f"{WEEKDAYS_FA[g.weekday()]} • {_rel_days(g, iran_now.date())}",
                        "copy": g.strftime("%Y-%m-%d"),
                    }
                except ValueError:
                    pass
            elif 1900 <= y <= 2150 and 1 <= m <= 12 and 1 <= d <= 31:
                try:
                    g = datetime.date(y, m, d)
                    jy, jm, jd = gregorian_to_jalali(y, m, d)
                    return {
                        "glyph": "📅", "badge": "میلادی ← شمسی", "accent": "#38BDF8", "raw": cleaned,
                        "primary": f"{WEEKDAYS_FA[g.weekday()]} {to_fa(jd)} {SHAMSI_MONTHS[jm - 1]} {to_fa(jy)}",
                        "secondary": f"{to_fa(f'{jy:04d}/{jm:02d}/{jd:02d}')} • {_rel_days(g, iran_now.date())}",
                        "copy": f"{jy:04d}/{jm:02d}/{jd:02d}",
                    }
                except ValueError:
                    pass

        m_en1 = re.match(r"^([A-Za-z]{3,9})\s+(\d{1,2})(?:st|nd|rd|th)?(?:,?\s+(\d{4}))?$", norm, re.I)
        m_en2 = re.match(r"^(\d{1,2})(?:st|nd|rd|th)?\s+([A-Za-z]{3,9})(?:,?\s+(\d{4}))?$", norm, re.I)
        if m_en1 or m_en2:
            if m_en1:
                mo = ENGLISH_MONTH_MAP.get(m_en1.group(1).lower(), 0)
                day, year = int(m_en1.group(2)), int(m_en1.group(3) or iran_now.year)
            else:
                mo = ENGLISH_MONTH_MAP.get(m_en2.group(2).lower(), 0)
                day, year = int(m_en2.group(1)), int(m_en2.group(3) or iran_now.year)
            if 1 <= mo <= 12 and 1 <= day <= 31:
                try:
                    g = datetime.date(year, mo, day)
                    jy, jm, jd = gregorian_to_jalali(year, mo, day)
                    return {
                        "glyph": "📅", "badge": "میلادی ← شمسی", "accent": "#38BDF8", "raw": cleaned,
                        "primary": f"{WEEKDAYS_FA[g.weekday()]} {to_fa(jd)} {SHAMSI_MONTHS[jm - 1]} {to_fa(jy)}",
                        "secondary": f"{to_fa(f'{jy:04d}/{jm:02d}/{jd:02d}')} • {_rel_days(g, iran_now.date())}",
                        "copy": f"{jy:04d}/{jm:02d}/{jd:02d}",
                    }
                except ValueError:
                    pass
    return None


def compute_solar_rhythm(now_dt, configured_city="AUTO", golden_minutes=45):
    """Pure offline NOAA astronomical sunrise/sunset/Golden Hour calculation (strictly secular)."""
    coord = IRAN_CITIES[0]
    if configured_city and configured_city != "AUTO":
        for c in IRAN_CITIES:
            if c[0] == configured_city or c[1].lower() == configured_city.lower():
                coord = c
                break
    city_fa, _, lat, lon = coord
    g_mins = max(15, min(90, int(golden_minutes)))
    doy = now_dt.timetuple().tm_yday
    gamma = 2.0 * math.pi / 365.0 * (doy - 1)
    eq_time = 229.18 * (0.000075 + 0.001868 * math.cos(gamma) - 0.032077 * math.sin(gamma)
                        - 0.014615 * math.cos(2 * gamma) - 0.040849 * math.sin(2 * gamma))
    decl = (0.006918 - 0.399912 * math.cos(gamma) + 0.070257 * math.sin(gamma)
            - 0.006758 * math.cos(2 * gamma) + 0.000907 * math.sin(2 * gamma)
            - 0.002697 * math.cos(3 * gamma) + 0.00148 * math.sin(3 * gamma))
    lat_rad = math.radians(lat)
    cos_ha = (math.cos(math.radians(90.833)) / (math.cos(lat_rad) * math.cos(decl))) - math.tan(lat_rad) * math.tan(decl)
    cos_ha = max(-1.0, min(1.0, cos_ha))
    ha_deg = math.degrees(math.acos(cos_ha))
    noon_min = 720.0 - 4.0 * lon - eq_time + 3.5 * 60.0
    sr_min = noon_min - 4.0 * ha_deg
    ss_min = noon_min + 4.0 * ha_deg

    day_start = datetime.datetime(now_dt.year, now_dt.month, now_dt.day)
    sunrise = day_start + datetime.timedelta(minutes=sr_min)
    sunset = day_start + datetime.timedelta(minutes=ss_min)
    golden_start = sunset - datetime.timedelta(minutes=g_mins)
    dl_mins = int((sunset - sunrise).total_seconds() // 60)

    def fmt_dur(sec):
        m = max(1, int(sec // 60))
        h, rem = divmod(m, 60)
        if h <= 0:
            return f"{to_fa(rem)} دقیقه"
        return f"{to_fa(h)} ساعت" if rem == 0 else f"{to_fa(h)} ساعت و {to_fa(rem)} دقیقه"

    if sunrise <= now_dt < golden_start:
        phase, plbl = "Day", "نور روز"
        prog = max(0.0, min(1.0, (now_dt - sunrise).total_seconds() / max(1.0, (sunset - sunrise).total_seconds())))
        cd = fmt_dur((sunset - now_dt).total_seconds()) + " تا غروب"
    elif golden_start <= now_dt <= sunset:
        phase, plbl = "GoldenHour", "ساعت طلایی"
        prog = max(0.0, min(1.0, (now_dt - sunrise).total_seconds() / max(1.0, (sunset - sunrise).total_seconds())))
        cd = fmt_dur((sunset - now_dt).total_seconds()) + " تا غروب"
    else:
        phase, plbl = "Night", "شب"
        prog = 0.0 if now_dt < sunrise else 1.0
        nxt = sunrise if now_dt < sunrise else sunrise + datetime.timedelta(days=1)
        cd = fmt_dur((nxt - now_dt).total_seconds()) + " تا طلوع"

    return {
        "city": city_fa, "sunrise": sunrise, "sunset": sunset, "golden_start": golden_start,
        "daylight_hm": (dl_mins // 60, dl_mins % 60), "progress": prog,
        "phase": phase, "phase_fa": plbl, "countdown": cd,
    }


def resolve_adaptive_theme(settings, now_dt, solar):
    tid = settings.get("theme_id", "emerald")
    op = float(settings.get("opacity", 0.94))
    if not settings.get("solar_adaptive_theme", False):
        return tid, op
    mode = settings.get("solar_schedule_mode", "Solar")
    if mode == "Custom":
        now_m = now_dt.hour * 60 + now_dt.minute
        d_m = int(settings.get("solar_custom_day_hour", 7)) * 60
        n_m = int(settings.get("solar_custom_night_hour", 19)) * 60
        g_m = int(settings.get("solar_golden_minutes", 45))
        if d_m <= now_m < n_m:
            phase = "GoldenHour" if (settings.get("solar_golden_enabled", True) and now_m >= n_m - g_m) else "Day"
        else:
            phase = "Night"
    else:
        phase = solar["phase"]
        if phase == "GoldenHour" and not settings.get("solar_golden_enabled", True):
            phase = "Day"
    use_op = bool(settings.get("solar_custom_opacity", False))
    if phase == "Day":
        return settings.get("solar_day_theme", "light"), float(settings.get("solar_day_opacity", 0.95)) if use_op else op
    if phase == "GoldenHour":
        return settings.get("solar_golden_theme", "sunset"), float(settings.get("solar_golden_opacity", 0.93)) if use_op else op
    return settings.get("solar_night_theme", "emerald"), float(settings.get("solar_night_opacity", 0.90)) if use_op else op


def probe_connection_pulse(settings):
    def _probe(url, mode):
        t0 = time.monotonic()
        st, body, _ = http_request(url, mode, settings, timeout=4)
        ms = int((time.monotonic() - t0) * 1000)
        return (200 <= st < 500), ms, body

    ir_ok, ir_ms, _ = _probe("https://www.time.ir/", "Direct")
    tun_mode = "Proxy" if settings.get("proxy_enabled", True) else "System"
    tun_ok, tun_ms, body = _probe("https://1.1.1.1/cdn-cgi/trace", tun_mode)
    loc = ""
    if tun_ok and body:
        m = re.search(r"loc=([A-Z]{2})", body)
        if m:
            loc = m.group(1)
    if ir_ok and tun_ok:
        health, color, lbl = "both", "#10B981", "اینترنت و تونل سالم"
    elif ir_ok and not tun_ok:
        health, color, lbl = "ir_only", "#F59E0B", "فقط داخلی — تونل قطع"
    elif not ir_ok and tun_ok:
        health, color, lbl = "tun_only", "#38BDF8", "فقط تونل متصل"
    else:
        health, color, lbl = "offline", "#EF4444", "اینترنت قطع"
    return {"health": health, "color": color, "label": lbl, "ir_ok": ir_ok, "ir_ms": ir_ms, "tun_ok": tun_ok, "tun_ms": tun_ms, "loc": loc}



# ---------------- v2.0.0 Engines: Keyboard Rescue, Multi-Asset Market (USDT/BTC/GRAM/TON/ETH/SOL), Smart BargheMan ----------------
EN_TO_FA_STD = {
    'q': 'ض', 'w': 'ص', 'e': 'ث', 'r': 'ق', 't': 'ف', 'y': 'غ', 'u': 'ع', 'i': 'ه', 'o': 'خ', 'p': 'ح', '[': 'ج', ']': 'چ',
    'a': 'ش', 's': 'س', 'd': 'ی', 'f': 'ب', 'g': 'ل', 'h': 'ا', 'j': 'ت', 'k': 'ن', 'l': 'م', ';': 'ک', "'": 'گ', '\\': 'پ',
    'z': 'ظ', 'x': 'ط', 'c': 'ز', 'v': 'ر', 'b': 'ذ', 'n': 'د', 'm': 'پ', ',': 'و', '`': 'پ',
    'H': 'آ', 'C': 'ژ', 'M': 'ئ', 'T': '،', '?': '؟', 'K': '«', 'L': '»',
}
EN_TO_FA_LEG = dict(EN_TO_FA_STD, m='ئ')
FA_TO_EN = {
    'ض': 'q', 'ص': 'w', 'ث': 'e', 'ق': 'r', 'ف': 't', 'غ': 'y', 'ع': 'u', 'ه': 'i', 'خ': 'o', 'ح': 'p', 'ج': '[', 'چ': ']',
    'ش': 'a', 'س': 's', 'ی': 'd', 'ي': 'd', 'ب': 'f', 'ل': 'g', 'ا': 'h', 'آ': 'H', 'ت': 'j', 'ن': 'k', 'م': 'l', 'ک': ';', 'ك': ';', 'گ': "'",
    'ظ': 'z', 'ط': 'x', 'ز': 'c', 'ژ': 'C', 'ر': 'v', 'ذ': 'b', 'د': 'n', 'پ': 'm', 'ئ': 'm', 'و': ',', '؟': '?', '،': 'T',
}
COMMON_FA = {"سلام", "خوبی", "چطوری", "ممنون", "مرسی", "باشه", "بله", "خیر", "چرا", "کجا", "الان", "امروز", "فردا", "ساعت", "برنامه", "ویندوز", "تهران", "ایران", "عالی", "لطفا"}
COMMON_EN = {"hello", "hi", "thanks", "please", "sorry", "yes", "no", "ok", "good", "great", "what", "when", "where", "why", "how", "this", "that", "with", "test", "code", "world"}

MARKET_META = {
    "USDT": ("تتر", "₮", "#10B981"),
    "BTC": ("بیت‌کوین", "₿", "#F59E0B"),
    "GRAM": ("گرام (تلگرام)", "◈", "#38BDF8"),
    "TON": ("تون‌کوین", "💎", "#0EA5E9"),
    "ETH": ("اتریوم", "Ξ", "#A78BFA"),
    "SOL": ("سولانا", "◎", "#14F195"),
}


def extract_smart_bargheman_token(raw_input):
    if not raw_input:
        return ""
    s = str(raw_input).strip()
    m = re.search(r"eyJ[A-Za-z0-9_\-]{8,}\.[A-Za-z0-9_\-]{8,}\.[A-Za-z0-9_\-]{8,}", s)
    if m:
        return m.group(0).strip()
    s = re.sub(r"(?i)^authorization\s*:\s*", "", s).strip()
    s = re.sub(r"(?i)^bearer\s+", "", s).strip()
    return s.strip('"' + "' ;,\r\n\t")


def analyze_keyboard_rescue(raw, direction="Auto", legacy=False, force=False):
    if not raw or not isinstance(raw, str):
        return None
    text = raw.strip()
    if len(text) < 2 or len(text) > 800:
        return None
    if not force:
        if re.match(r"^(https?://|www\.)", text, re.I) or ("@" in text and "." in text) or re.match(r"^[0-9\s.,:\-/+$€£¥%]+$", text):
            return None
        if "_" in text and " " not in text:
            return None

    lat = sum(1 for c in text if ("a" <= c <= "z") or ("A" <= c <= "Z"))
    per = sum(1 for c in text if "\u0600" <= c <= "\u06FF")
    if lat == 0 and per == 0:
        return None

    if lat >= per and direction != "FaToEn":
        mp = EN_TO_FA_LEG if legacy else EN_TO_FA_STD
        conv = "".join(mp.get(c, mp.get(c.lower(), c)) for c in text)
        words = [w.strip(",.!?").lower() for w in text.split() if w.strip()]
        fa_words = [w.strip("،.!?؟") for w in conv.split() if w.strip()]
        known_en = sum(1 for w in words if w in COMMON_EN)
        known_fa = sum(1 for w in fa_words if w in COMMON_FA)
        vowelless = sum(1 for w in words if len(w) >= 3 and not re.search(r"[aeiouy]", w))
        weird = sum(1 for w in text.split() if re.search(r"[a-zA-Z][;,\[\]'\\][a-zA-Z]", w))
        if known_en > 0 and known_fa == 0 and weird == 0 and not force:
            return None
        score = (0.65 if known_fa > 0 else 0.0) + (0.55 if weird > 0 else 0.0) + (0.45 * vowelless / max(1, len(words)))
        if force or score >= 0.62:
            return {"glyph": "⌨", "badge": "اصلاح کیبورد (انگلیسی ← فارسی)", "accent": "#22D3EE", "raw": text, "primary": conv, "secondary": "متن اشتباه کیبورد شناسایی شد", "copy": conv}

    if per > lat and direction != "EnToFa":
        conv = "".join(FA_TO_EN.get(c, c) for c in text)
        en_words = [w.strip(",.!?").lower() for w in conv.split() if w.strip()]
        known_en = sum(1 for w in en_words if w in COMMON_EN)
        vowel_en = sum(1 for w in en_words if len(w) >= 2 and re.search(r"[aeiouy]", w) and re.match(r"^[a-z]+$", w))
        rare_fa = any(ch in text for ch in ("ث", "ض", "ص", "ظ"))
        score = (0.72 if known_en > 0 else 0.0) + (0.45 if (vowel_en == len(en_words) and rare_fa) else 0.0)
        if force or score >= 0.62:
            return {"glyph": "⌨", "badge": "اصلاح کیبورد (فارسی ← انگلیسی)", "accent": "#22D3EE", "raw": text, "primary": conv, "secondary": "متن اشتباه کیبورد شناسایی شد", "copy": conv}
    return None


def fetch_market_bundle(settings):
    avg_usdt, cnt_usdt = fetch_usdt_5ex(settings)
    raw_syms = [x.strip().upper() for x in settings.get("market_enabled_assets", "USDT,BTC,GRAM").split(",") if x.strip()]
    if not raw_syms:
        raw_syms = ["USDT", "BTC", "GRAM"]
    bundle = {"USDT": {"usd": 1.0, "toman": avg_usdt, "count": cnt_usdt, "change": None}}
    route = settings.get("route_usdt", "System")

    for sym in raw_syms:
        if sym == "USDT":
            continue
        prices, changes = [], []
        if sym == "GRAM":
            urls = [
                ("https://api.coingecko.com/api/v3/simple/price?ids=gram-2&vs_currencies=usd&include_24hr_change=true", r'"usd"\s*:\s*([0-9.eE+-]+)', r'"usd_24h_change"\s*:\s*([+-]?[0-9.]+)'),
                ("https://api.mexc.com/api/v3/ticker/24hr?symbol=GRAMUSDT", r'"lastPrice"\s*:\s*"([0-9.]+)"', None),
                ("https://api.gateio.ws/api/v4/spot/tickers?currency_pair=GRAM_USDT", r'"last"\s*:\s*"([0-9.]+)"', r'"change_percentage"\s*:\s*"([+-]?[0-9.]+)"'),
                ("https://api.ston.fi/v1/assets/EQC47093oX5Xhb0xuk2lCr2RhS8rj-vul61u4W2UH5ORmG_O", r'"dex_price_usd"\s*:\s*"([0-9.]+)"', None),
            ]
        else:
            cg_map = {"BTC": "bitcoin", "TON": "the-open-network", "ETH": "ethereum", "SOL": "solana"}
            cg = cg_map.get(sym, "bitcoin")
            urls = [
                (f"https://api.binance.com/api/v3/ticker/24hr?symbol={sym}USDT", r'"lastPrice"\s*:\s*"([0-9.]+)"', r'"priceChangePercent"\s*:\s*"([+-]?[0-9.]+)"'),
                (f"https://api.coingecko.com/api/v3/simple/price?ids={cg}&vs_currencies=usd&include_24hr_change=true", r'"usd"\s*:\s*([0-9.eE+-]+)', r'"usd_24h_change"\s*:\s*([+-]?[0-9.]+)'),
                (f"https://api.kucoin.com/api/v1/market/stats?symbol={sym}-USDT", r'"last"\s*:\s*"([0-9.]+)"', None),
                (f"https://www.okx.com/api/v5/market/ticker?instId={sym}-USDT", r'"last"\s*:\s*"([0-9.]+)"', None),
            ]
        for u, p_rx, c_rx in urls:
            st, body, _ = http_request(u, route, settings, timeout=5)
            if st == 200 and body:
                m = re.search(p_rx, body)
                if m:
                    try:
                        val = float(m.group(1))
                        if val > 0:
                            prices.append(val)
                    except Exception:
                        pass
                if c_rx:
                    mc = re.search(c_rx, body)
                    if mc:
                        try:
                            changes.append(float(mc.group(1)))
                        except Exception:
                            pass
        if prices:
            med = statistics.median(prices)
            kept = [p for p in prices if abs(p - med) / med <= 0.15]
            usd = sum(kept) / len(kept) if kept else med
            toman = int(round(usd * avg_usdt)) if avg_usdt > 1000 else 0
            ch = statistics.median(changes) if changes else None
            bundle[sym] = {"usd": usd, "toman": toman, "count": len(kept), "change": ch}
    return bundle


class TimeHoverLinux(tk.Tk):
    def __init__(self):
        super().__init__()
        self.settings = load_settings()
        self.title("TimeHover")
        self.overrideredirect(True)
        self.attributes("-topmost", True)
        self.view_mode = "main"
        self.cal_y, self.cal_m, _ = gregorian_to_jalali(*datetime.date.today().timetuple()[:3])
        self._drag_x = 0
        self._drag_y = 0
        self.last_usdt_avg = 0
        self.last_pulse = None
        self.last_clip = None
        self.dismissed_clip_raw = ""

        self.outer = tk.Frame(self, highlightthickness=1, padx=14, pady=12)
        self.outer.pack(fill="both", expand=True)

        self.main_frame = tk.Frame(self.outer)
        self.settings_frame = tk.Frame(self.outer)

        self._build_main_ui()
        self._build_settings_ui()
        self.main_frame.pack(fill="both", expand=True)

        self.apply_theme_and_geometry()
        self.bind("<Escape>", lambda e: self.destroy())
        self.tick_clock()
        self.refresh_async()

    def _start_drag(self, event):
        self._drag_x = event.x
        self._drag_y = event.y

    def _on_drag(self, event):
        x = self.winfo_x() + (event.x - self._drag_x)
        y = self.winfo_y() + (event.y - self._drag_y)
        self.geometry(f"+{x}+{y}")

    def _build_main_ui(self):
        top = tk.Frame(self.main_frame)
        top.pack(fill="x", pady=(0, 8))
        top.bind("<Button-1>", self._start_drag)
        top.bind("<B1-Motion>", self._on_drag)

        self.btn_close = tk.Button(top, text="✕", command=self.destroy, bd=0, padx=7, pady=2, cursor="hand2")
        self.btn_close.pack(side="left")
        self.btn_settings = tk.Button(top, text="⚙", command=lambda: self.switch_view("settings"), bd=0, padx=7, pady=2, cursor="hand2")
        self.btn_settings.pack(side="left", padx=4)
        self.btn_refresh = tk.Button(top, text="↻", command=self.refresh_async, bd=0, padx=7, pady=2, cursor="hand2")
        self.btn_refresh.pack(side="left")
        self.lbl_pulse = tk.Label(top, text="● ...", font=("Sans", 8, "bold"), padx=6, pady=2, cursor="hand2")
        self.lbl_pulse.pack(side="left", padx=(4, 0))
        self.lbl_pulse.bind("<Button-1>", lambda e: self.refresh_async())

        self.lbl_clock = tk.Label(top, text="00:00:00", font=("Sans", 22, "bold"))
        self.lbl_clock.pack(side="right")

        # Date Card
        self.card_date = tk.Frame(self.main_frame, padx=10, pady=8)
        self.card_date.pack(fill="x", pady=(0, 7))
        self.lbl_shamsi = tk.Label(self.card_date, text="...", font=("Sans", 12, "bold"), anchor="e")
        self.lbl_shamsi.pack(fill="x")
        self.lbl_subdates = tk.Label(self.card_date, text="...", font=("Sans", 9), anchor="e")
        self.lbl_subdates.pack(fill="x", pady=(3, 0))

        # Ambient Clipboard Lens Card (auto-hidden when nothing matches)
        self.card_clip = tk.Frame(self.main_frame, padx=10, pady=7)
        clip_top = tk.Frame(self.card_clip)
        clip_top.pack(fill="x")
        self.btn_clip_dismiss = tk.Button(clip_top, text="×", command=self.dismiss_clip, bd=0, padx=5, cursor="hand2")
        self.btn_clip_dismiss.pack(side="left")
        self.btn_clip_copy = tk.Button(clip_top, text="کپی", command=self.copy_clip, bd=0, padx=6, font=("Sans", 8), cursor="hand2")
        self.btn_clip_copy.pack(side="left", padx=4)
        self.lbl_clip_badge = tk.Label(clip_top, text="لنز کلیپ‌بورد", font=("Sans", 8, "bold"), anchor="e")
        self.lbl_clip_badge.pack(side="right")
        self.lbl_clip_primary = tk.Label(self.card_clip, text="", font=("Sans", 9, "bold"), anchor="e", justify="right", wraplength=330)
        self.lbl_clip_primary.pack(fill="x", pady=(3, 0))
        self.lbl_clip_secondary = tk.Label(self.card_clip, text="", font=("Sans", 8), anchor="e")
        self.lbl_clip_secondary.pack(fill="x")

        # Weather + AQI Card
        self.card_weather = tk.Frame(self.main_frame, padx=10, pady=8)
        self.lbl_weather = tk.Label(self.card_weather, text="در حال دریافت آب‌وهوا...", font=("Sans", 10, "bold"), anchor="e")
        self.lbl_weather.pack(side="right", fill="x", expand=True)
        self.lbl_aqi = tk.Label(self.card_weather, text="AQI --", font=("Sans", 9, "bold"), padx=8, pady=3)
        self.lbl_aqi.pack(side="left")

        # Solar Rhythm Card (strictly astronomical/secular)
        self.card_solar = tk.Frame(self.main_frame, padx=10, pady=7)
        sol_top = tk.Frame(self.card_solar)
        sol_top.pack(fill="x")
        self.lbl_solar_cd = tk.Label(sol_top, text="", font=("Sans", 8, "bold"))
        self.lbl_solar_cd.pack(side="left")
        self.lbl_solar_phase = tk.Label(sol_top, text="☀ ریتم خورشیدی", font=("Sans", 9, "bold"))
        self.lbl_solar_phase.pack(side="right")
        self.lbl_solar_bar = tk.Label(self.card_solar, text="", font=("Sans", 8), anchor="center")
        self.lbl_solar_bar.pack(fill="x", pady=(3, 0))

        # Holiday Opportunity Card
        self.card_holiday = tk.Frame(self.main_frame, padx=10, pady=7)
        self.lbl_holiday = tk.Label(self.card_holiday, text="", font=("Sans", 9, "bold"), anchor="e", justify="right")
        self.lbl_holiday.pack(fill="x")

        # USDT Card
        self.card_usdt = tk.Frame(self.main_frame, padx=10, pady=8)
        self.lbl_usdt = tk.Label(self.card_usdt, text="در حال دریافت قیمت تتر...", font=("Sans", 10, "bold"), anchor="e")
        self.lbl_usdt.pack(fill="x")

        # BargheMan Card
        self.card_bm = tk.Frame(self.main_frame, padx=10, pady=8)
        self.lbl_bm = tk.Label(self.card_bm, text="برق من: تنظیم نشده (⚙)", font=("Sans", 9), anchor="e", justify="right")
        self.lbl_bm.pack(fill="x")

        # Optional Monthly Calendar Grid
        self.card_cal = tk.Frame(self.main_frame, padx=8, pady=6)
        cal_nav = tk.Frame(self.card_cal)
        cal_nav.pack(fill="x", pady=(0, 4))
        tk.Button(cal_nav, text="‹", command=lambda: self.shift_month(-1), bd=0, padx=6).pack(side="left")
        tk.Button(cal_nav, text="›", command=lambda: self.shift_month(1), bd=0, padx=6).pack(side="left", padx=2)
        self.lbl_cal_title = tk.Label(cal_nav, text="", font=("Sans", 10, "bold"))
        self.lbl_cal_title.pack(side="right")
        self.cal_grid_frame = tk.Frame(self.card_cal)
        self.cal_grid_frame.pack(fill="x")

        self.lbl_footer = tk.Label(self.main_frame, text=f"TimeHover {APP_VERSION} • Hamed Salehi (BSAL-1.0)", font=("Sans", 8))
        self.lbl_footer.pack(side="bottom", pady=(6, 0))

    def _build_settings_ui(self):
        hdr = tk.Frame(self.settings_frame)
        hdr.pack(fill="x", pady=(0, 6))
        tk.Button(hdr, text="← بازگشت", command=lambda: self.switch_view("main"), bd=0, padx=8, pady=3, cursor="hand2").pack(side="left")
        tk.Label(hdr, text="تنظیمات TimeHover", font=("Sans", 11, "bold")).pack(side="right")

        nb = ttk.Notebook(self.settings_frame)
        nb.pack(fill="both", expand=True)

        # Tab 1: Appearance
        t_app = tk.Frame(nb, padx=8, pady=8)
        nb.add(t_app, text="ظاهر")
        self.var_theme = tk.StringVar(value=self.settings["theme_id"])
        tk.Label(t_app, text="انتخاب تم رنگی:", anchor="e").pack(fill="x")
        for tid, tdata in THEMES.items():
            tk.Radiobutton(t_app, text=tdata["name"], value=tid, variable=self.var_theme, anchor="e").pack(fill="x")
        self.var_opacity = tk.DoubleVar(value=float(self.settings.get("opacity", 0.94)))
        tk.Label(t_app, text="شفافیت پنجره:", anchor="e").pack(fill="x", pady=(6, 0))
        tk.Scale(t_app, from_=0.65, to=1.0, resolution=0.02, orient="horizontal", variable=self.var_opacity).pack(fill="x")
        self.var_show_solar = tk.BooleanVar(value=self.settings.get("show_solar_rhythm", True))
        self.var_solar_adapt = tk.BooleanVar(value=self.settings.get("solar_adaptive_theme", False))
        tk.Checkbutton(t_app, text="نمایش نوار ریتم خورشیدی (طلوع و غروب)", variable=self.var_show_solar, anchor="e").pack(fill="x", pady=(4, 0))
        tk.Checkbutton(t_app, text="تغییر خودکار تم با نور روز (Adaptive Glass)", variable=self.var_solar_adapt, anchor="e").pack(fill="x")

        # Tab 2: General & Proxy
        t_gen = tk.Frame(nb, padx=8, pady=8)
        nb.add(t_gen, text="عمومی")
        self.var_show_cal = tk.BooleanVar(value=self.settings["show_monthly_calendar"])
        self.var_show_weather = tk.BooleanVar(value=self.settings["show_weather_aqi"])
        self.var_show_hol = tk.BooleanVar(value=self.settings["show_holiday_planner"])
        self.var_show_usdt = tk.BooleanVar(value=self.settings["show_usdt_price"])
        self.var_show_bm = tk.BooleanVar(value=self.settings["show_bargheman"])
        self.var_clip_lens = tk.BooleanVar(value=self.settings.get("clipboard_lens_enabled", True))
        self.var_show_pulse = tk.BooleanVar(value=self.settings.get("show_connection_pulse", True))
        for lbl, var in (("تقویم ماهانه", self.var_show_cal), ("آب‌وهوا و آلودگی هوا (AQI)", self.var_show_weather),
                         ("هوشمند تعطیلات ۲۰ روزه", self.var_show_hol), ("میانگین ۵ صرافی تتر", self.var_show_usdt),
                         ("خاموشی برق من", self.var_show_bm), ("لنز هوشمند کلیپ‌بورد", self.var_clip_lens), ("رادار سلامت اتصال و v2rayN", self.var_show_pulse)):
            tk.Checkbutton(t_gen, text=lbl, variable=var, anchor="e").pack(fill="x")

        city_names = ["خودکار (IP)"] + [c[0] for c in IRAN_CITIES]
        self.var_city = tk.StringVar(value="خودکار (IP)" if self.settings["weather_city"] == "AUTO" else self.settings["weather_city"])
        tk.Label(t_gen, text="شهر آب‌وهوا و آلودگی:", anchor="e").pack(fill="x", pady=(4, 0))
        ttk.Combobox(t_gen, textvariable=self.var_city, values=city_names, state="readonly").pack(fill="x")

        self.var_proxy_port = tk.StringVar(value=str(self.settings.get("proxy_port", 10808)))
        tk.Label(t_gen, text="پورت پروکسی v2rayN (پیش‌فرض 10808):", anchor="e").pack(fill="x", pady=(4, 0))
        tk.Entry(t_gen, textvariable=self.var_proxy_port).pack(fill="x")

        # Tab 3: BargheMan + OTP + Hibernate
        t_bm = tk.Frame(nb, padx=8, pady=8)
        nb.add(t_bm, text="برق من")
        self.var_bill = tk.StringVar(value=self.settings.get("bargheman_bill_id", ""))
        self.var_mob = tk.StringVar(value=self.settings.get("bargheman_mobile", ""))
        self.var_otp = tk.StringVar()
        self.var_tok = tk.StringVar(value=self.settings.get("bargheman_token", ""))
        self.var_hib = tk.BooleanVar(value=self.settings.get("auto_hibernate_enabled", True))
        tk.Label(t_bm, text="شناسه قبض ۱۳ رقمی:", anchor="e").pack(fill="x")
        tk.Entry(t_bm, textvariable=self.var_bill).pack(fill="x")
        tk.Label(t_bm, text="موبایل برای ورود پیامکی (OTP):", anchor="e").pack(fill="x", pady=(4, 0))
        tk.Entry(t_bm, textvariable=self.var_mob).pack(fill="x")
        otp_btns = tk.Frame(t_bm)
        otp_btns.pack(fill="x", pady=4)
        tk.Button(otp_btns, text="ارسال کد", command=self.on_send_otp).pack(side="right")
        tk.Entry(otp_btns, textvariable=self.var_otp, width=10).pack(side="right", padx=4)
        tk.Button(otp_btns, text="تایید کد", command=self.on_verify_otp).pack(side="right")
        self.lbl_otp_msg = tk.Label(t_bm, text="", font=("Sans", 8), fg="#34D399")
        self.lbl_otp_msg.pack(fill="x")
        tk.Label(t_bm, text="توکن دستی (Bearer):", anchor="e").pack(fill="x")
        tk.Entry(t_bm, textvariable=self.var_tok).pack(fill="x")
        tk.Checkbutton(t_bm, text="هایبرنت خودکار ۵ دقیقه قبل از قطع برق", variable=self.var_hib, anchor="e").pack(fill="x", pady=(4, 0))

        # Tab 4: About Creator
        t_ab = tk.Frame(nb, padx=8, pady=8)
        nb.add(t_ab, text="سازنده")
        tk.Label(t_ab, text=f"حامد صالحی (Hamed Salehi) — {APP_VERSION}", font=("Sans", 10, "bold"), anchor="e").pack(fill="x")
        tk.Label(
            t_ab,
            text="طراح و توسعه‌دهنده TimeHover؛ دستیار فوق‌سبک و هوشمند دسکتاپ برای کاربران ایرانی.\n\n✨ تازه‌های نسخه جدید:\n• نجات‌دهنده هوشمند کیبورد (فارسی ⇄ انگلیسی)\n• کپسول چنددارایی بازار (تتر، بیت‌کوین، گرام تلگرام، تون، اتریوم و سولانا) از ده‌ها منبع بدون API Key\n• سامانه مقاوم برق من با اتصال مستقیم و استخراج هوشمند توکن\n• لنز کلیپ‌بورد + رادار زنده اینترنت و تونل v2rayN\n\nمجوز BSAL-1.0: استفاده غیرتجاری با حفظ نام سازنده آزاد است.\nTelegram: @Ham3d_Note  |  GitHub: Ham3d-s",
            font=("Sans", 9), justify="right", wraplength=300, anchor="e"
        ).pack(fill="x", pady=(6, 0))

        tk.Button(self.settings_frame, text="ذخیره تنظیمات و اعمال", command=self.save_and_apply_settings,
                  bg="#10B981", fg="#042F1E", font=("Sans", 10, "bold"), bd=0, pady=6, cursor="hand2").pack(fill="x", pady=(8, 0))

    def on_send_otp(self):
        def w():
            ok, msg = bargheman_send_otp(self.var_mob.get(), self.settings)
            self.after(0, lambda: self.lbl_otp_msg.config(text=msg, fg="#34D399" if ok else "#F87171"))
        threading.Thread(target=w, daemon=True).start()

    def on_verify_otp(self):
        def w():
            ok, msg, tok = bargheman_verify_otp(self.var_mob.get(), self.var_otp.get(), self.settings)
            def done():
                self.lbl_otp_msg.config(text=msg, fg="#34D399" if ok else "#F87171")
                if ok and tok:
                    self.var_tok.set(tok)
            self.after(0, done)
        threading.Thread(target=w, daemon=True).start()

    def save_and_apply_settings(self):
        self.settings["theme_id"] = self.var_theme.get()
        self.settings["opacity"] = float(self.var_opacity.get())
        self.settings["show_monthly_calendar"] = bool(self.var_show_cal.get())
        self.settings["show_weather_aqi"] = bool(self.var_show_weather.get())
        self.settings["show_holiday_planner"] = bool(self.var_show_hol.get())
        self.settings["show_usdt_price"] = bool(self.var_show_usdt.get())
        self.settings["show_bargheman"] = bool(self.var_show_bm.get())
        self.settings["show_solar_rhythm"] = bool(self.var_show_solar.get())
        self.settings["solar_adaptive_theme"] = bool(self.var_solar_adapt.get())
        self.settings["clipboard_lens_enabled"] = bool(self.var_clip_lens.get())
        self.settings["show_connection_pulse"] = bool(self.var_show_pulse.get())
        self.settings["weather_city"] = "AUTO" if self.var_city.get().startswith("خودکار") else self.var_city.get()
        try:
            self.settings["proxy_port"] = int(self.var_proxy_port.get().strip())
        except Exception:
            pass
        self.settings["bargheman_bill_id"] = self.var_bill.get().strip()
        self.settings["bargheman_mobile"] = self.var_mob.get().strip()
        self.settings["bargheman_token"] = self.var_tok.get().strip()
        self.settings["auto_hibernate_enabled"] = bool(self.var_hib.get())
        save_settings(self.settings)
        self.switch_view("main")
        self.apply_theme_and_geometry()
        self.refresh_async()

    def copy_clip(self):
        if self.last_clip and self.last_clip.get("copy"):
            try:
                self.clipboard_clear()
                self.clipboard_append(self.last_clip["copy"])
                self.btn_clip_copy.config(text="✓ کپی شد")
            except Exception:
                pass

    def dismiss_clip(self):
        if self.last_clip:
            self.dismissed_clip_raw = self.last_clip.get("raw", "")
        self.last_clip = None
        self.card_clip.pack_forget()

    def switch_view(self, mode):
        self.view_mode = mode
        if mode == "settings":
            self.main_frame.pack_forget()
            self.settings_frame.pack(fill="both", expand=True)
        else:
            self.settings_frame.pack_forget()
            self.main_frame.pack(fill="both", expand=True)
        self.apply_theme_and_geometry()

    def shift_month(self, delta):
        self.cal_m += delta
        if self.cal_m > 12:
            self.cal_m = 1
            self.cal_y += 1
        elif self.cal_m < 1:
            self.cal_m = 12
            self.cal_y -= 1
        self.render_monthly_calendar()

    def render_monthly_calendar(self):
        for w in self.cal_grid_frame.winfo_children():
            w.destroy()
        t = THEMES.get(self.settings["theme_id"], THEMES["emerald"])
        self.lbl_cal_title.config(text=f"{SHAMSI_MONTHS[self.cal_m - 1]} {to_fa(self.cal_y)}", bg=t["card"], fg=t["fg"])
        for col, wd in enumerate(WEEKDAYS_SHORT):
            tk.Label(self.cal_grid_frame, text=wd, font=("Sans", 8, "bold"), bg=t["card"],
                     fg="#F87171" if col == 6 else t["muted"], width=3).grid(row=0, column=6 - col)
        total = jalali_month_days(self.cal_y, self.cal_m)
        today_j = gregorian_to_jalali(*datetime.date.today().timetuple()[:3])
        r, c = 1, 0
        for day in range(1, total + 1):
            is_today = (self.cal_y, self.cal_m, day) == today_j
            tk.Label(self.cal_grid_frame, text=to_fa(day), font=("Sans", 8, "bold" if is_today else "normal"),
                     bg=t["accent"] if is_today else t["card"],
                     fg="#042F1E" if is_today else ("#F87171" if c == 6 else t["fg"]), width=3, pady=2).grid(row=r, column=6 - c, padx=1, pady=1)
            c += 1
            if c == 7:
                c = 0
                r += 1

    def apply_theme_and_geometry(self):
        now_dt = datetime.datetime.now()
        sol = compute_solar_rhythm(now_dt, self.settings.get("weather_city", "AUTO"), self.settings.get("solar_golden_minutes", 45))
        eff_tid, eff_op = resolve_adaptive_theme(self.settings, now_dt, sol)
        t = THEMES.get(eff_tid, THEMES["emerald"])
        try:
            self.attributes("-alpha", float(eff_op))
        except Exception:
            pass
        self.configure(bg=t["bg"])
        self.outer.config(bg=t["bg"], highlightbackground=t["border"])
        self.main_frame.config(bg=t["bg"])
        self.lbl_clock.config(bg=t["bg"], fg=t["fg"])
        self.lbl_footer.config(bg=t["bg"], fg=t["muted"])
        for btn in (self.btn_close, self.btn_settings, self.btn_refresh):
            btn.config(bg=t["card"], fg=t["accent"] if btn == self.btn_refresh else t["fg"])

        self.lbl_pulse.config(bg=t["card"], fg=self.last_pulse["color"] if self.last_pulse else t["muted"])
        for card in (self.card_date, self.card_clip, self.card_weather, self.card_solar, self.card_holiday, self.card_usdt, self.card_bm, self.card_cal):
            card.config(bg=t["card"])
        self.lbl_shamsi.config(bg=t["card"], fg=t["accent"])
        self.lbl_subdates.config(bg=t["card"], fg=t["muted"])
        self.lbl_weather.config(bg=t["card"], fg=t["fg"])
        self.lbl_holiday.config(bg=t["card"], fg="#C4B5FD")
        self.lbl_usdt.config(bg=t["card"], fg=t["accent"])
        self.lbl_bm.config(bg=t["card"], fg="#FBBF24")
        self.cal_grid_frame.config(bg=t["card"])

        # Toggle module visibility cleanly
        self.lbl_clip_badge.config(bg=t["card"], fg="#38BDF8")
        self.lbl_clip_primary.config(bg=t["card"], fg=t["fg"])
        self.lbl_clip_secondary.config(bg=t["card"], fg=t["muted"])
        self.lbl_solar_phase.config(bg=t["card"], fg=t["fg"])
        self.lbl_solar_cd.config(bg=t["card"], fg=t["accent"])
        self.lbl_solar_bar.config(bg=t["card"], fg=t["muted"])
        for card, key in ((self.card_weather, "show_weather_aqi"), (self.card_solar, "show_solar_rhythm"), (self.card_usdt, "show_usdt_price"),
                          (self.card_bm, "show_bargheman"), (self.card_cal, "show_monthly_calendar")):
            card.pack_forget()
            if self.settings.get(key, True):
                card.pack(fill="x", pady=(0, 7))

        if self.settings.get("show_monthly_calendar"):
            self.render_monthly_calendar()

        self.update_idletasks()
        mx, my, mw, mh = get_active_monitor_geometry(self)
        w = 370
        h = max(340, min(mh - 70, self.winfo_reqheight() + 10))
        self.geometry(f"{w}x{h}+{mx + mw - w - 18}+{my + mh - h - 54}")

    def tick_clock(self):
        now = datetime.datetime.now()
        self.lbl_clock.config(text=to_fa(now.strftime("%H:%M:%S")))
        jy, jm, jd = gregorian_to_jalali(now.year, now.month, now.day)
        hy, hm, hd = gregorian_to_hijri(now.date(), int(self.settings.get("hijri_adjustment", 0)))
        wd = WEEKDAYS_FA[now.weekday()]
        self.lbl_shamsi.config(text=f"{wd} {to_fa(jd)} {SHAMSI_MONTHS[jm - 1]} {to_fa(jy)}")
        self.lbl_subdates.config(text=f"{to_fa(hd)} {QAMARI_MONTHS[hm - 1]} {to_fa(hy)}   •   {now.strftime('%d %b %Y')}")

        if self.settings.get("show_holiday_planner", True):
            op = find_holiday_opportunity(now.date(), self.settings)
            if op:
                self.lbl_holiday.config(text=f"✈ {op[0]}  ({op[1]})")
                if not self.card_holiday.winfo_ismapped():
                    self.card_holiday.pack(fill="x", pady=(0, 7))
            else:
                self.card_holiday.pack_forget()
        else:
            self.card_holiday.pack_forget()

        if self.settings.get("show_solar_rhythm", True):
            sol = compute_solar_rhythm(now, self.settings.get("weather_city", "AUTO"), self.settings.get("solar_golden_minutes", 45))
            glyph = "☀" if sol["phase"] == "Day" else ("🌇" if sol["phase"] == "GoldenHour" else "🌙")
            self.lbl_solar_phase.config(text=f"{glyph} {sol['phase_fa']} • {sol['city']}")
            self.lbl_solar_cd.config(text=sol["countdown"])
            self.lbl_solar_bar.config(text=f"طلوع {to_fa(sol['sunrise'].strftime('%H:%M'))}  •  طول روز {to_fa(sol['daylight_hm'][0])}س {to_fa(sol['daylight_hm'][1])}د  •  غروب {to_fa(sol['sunset'].strftime('%H:%M'))}")

        if self.settings.get("clipboard_lens_enabled", True):
            try:
                cb = self.clipboard_get()
            except Exception:
                cb = ""
            if cb and cb.strip() != self.dismissed_clip_raw:
                res = analyze_clipboard_text(cb, now, self.last_usdt_avg,
                                             self.settings.get("clipboard_lens_currency", True),
                                             self.settings.get("clipboard_lens_dates", True))
                if res:
                    self.last_clip = res
                    self.lbl_clip_badge.config(text=f"{res['glyph']} {res['badge']}", fg=res["accent"])
                    self.lbl_clip_primary.config(text=res["primary"])
                    self.lbl_clip_secondary.config(text=res["secondary"])
                    if not self.card_clip.winfo_ismapped():
                        self.card_clip.pack(fill="x", pady=(0, 7), after=self.card_date)
                else:
                    self.card_clip.pack_forget()
            else:
                self.card_clip.pack_forget()
        else:
            self.card_clip.pack_forget()

        self.after(1000, self.tick_clock)

    def refresh_async(self):
        def worker():
            avg, cnt = fetch_usdt_5ex(self.settings) if self.settings.get("show_usdt_price", True) else (0, 0)
            w = fetch_weather_and_aqi(self.settings) if self.settings.get("show_weather_aqi", True) else None
            bm_state, bm_items = fetch_bargheman_outages(self.settings) if self.settings.get("show_bargheman", True) else ("off", [])
            pulse = probe_connection_pulse(self.settings) if self.settings.get("show_connection_pulse", True) else None

            def update_ui():
                self.last_usdt_avg = avg
                self.last_pulse = pulse
                if pulse:
                    loc = (pulse["loc"] + " ") if pulse["loc"] else ""
                    ms_txt = f"{loc}{to_fa(pulse['tun_ms'])}ms" if pulse["tun_ok"] else ("تونل ✗" if pulse["ir_ok"] else "آفلاین")
                    self.lbl_pulse.config(text=f"● {ms_txt}", fg=pulse["color"])
                if avg > 0:
                    self.lbl_usdt.config(text=f"تتر: {to_fa(f'{avg:,}'.replace(',', '٬'))} تومان  ({to_fa(cnt)} صرافی)")
                else:
                    self.lbl_usdt.config(text="عدم دریافت قیمت تتر")

                if w:
                    city, cur, mn, mx, glyph, label, src, aqi, aqi_src = w
                    self.lbl_weather.config(text=f"{glyph} {city} {to_fa(cur)}° ({label})  •  ↓{to_fa(mn)}° ↑{to_fa(mx)}°")
                    if aqi is not None:
                        albl, acol = map_aqi_label(aqi)
                        self.lbl_aqi.config(text=f"{albl} • {to_fa(aqi)}", fg=acol, bg="#223344")
                    else:
                        self.lbl_aqi.config(text="آلودگی --", fg="#94A3B8", bg="#223344")
                else:
                    self.lbl_weather.config(text="عدم دریافت آب‌وهوا")

                if bm_state == "unconfigured":
                    self.lbl_bm.config(text="برق من: شناسه قبض و توکن را در تنظیمات (⚙) وارد کنید")
                elif bm_state == "ok":
                    if bm_items:
                        dt_s, st, en, reason = bm_items[0]
                        self.lbl_bm.config(text=f"⚡ خاموشی: {to_fa(dt_s)} از {to_fa(st)} تا {to_fa(en)}")
                    else:
                        self.lbl_bm.config(text="⚡ برق من: خاموشی برنامه‌ریزی‌شده‌ای ثبت نشده است")
                elif bm_state == "error":
                    self.lbl_bm.config(text="⚡ برق من: خطا در دریافت (توکن یا شبکه را بررسی کنید)")

            self.after(0, update_ui)

        threading.Thread(target=worker, daemon=True).start()


if __name__ == "__main__":
    TimeHoverLinux().mainloop()
