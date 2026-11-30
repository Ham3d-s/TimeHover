#!/usr/bin/env python3
"""
TimeHover Linux Edition (v1.0.0) - by Hamed Salehi (BSAL-1.0)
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

APP_VERSION = "v1.0.0"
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

        self.lbl_clock = tk.Label(top, text="00:00:00", font=("Sans", 22, "bold"))
        self.lbl_clock.pack(side="right")

        # Date Card
        self.card_date = tk.Frame(self.main_frame, padx=10, pady=8)
        self.card_date.pack(fill="x", pady=(0, 7))
        self.lbl_shamsi = tk.Label(self.card_date, text="...", font=("Sans", 12, "bold"), anchor="e")
        self.lbl_shamsi.pack(fill="x")
        self.lbl_subdates = tk.Label(self.card_date, text="...", font=("Sans", 9), anchor="e")
        self.lbl_subdates.pack(fill="x", pady=(3, 0))

        # Weather + AQI Card
        self.card_weather = tk.Frame(self.main_frame, padx=10, pady=8)
        self.lbl_weather = tk.Label(self.card_weather, text="در حال دریافت آب‌وهوا...", font=("Sans", 10, "bold"), anchor="e")
        self.lbl_weather.pack(side="right", fill="x", expand=True)
        self.lbl_aqi = tk.Label(self.card_weather, text="AQI --", font=("Sans", 9, "bold"), padx=8, pady=3)
        self.lbl_aqi.pack(side="left")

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

        # Tab 2: General & Proxy
        t_gen = tk.Frame(nb, padx=8, pady=8)
        nb.add(t_gen, text="عمومی")
        self.var_show_cal = tk.BooleanVar(value=self.settings["show_monthly_calendar"])
        self.var_show_weather = tk.BooleanVar(value=self.settings["show_weather_aqi"])
        self.var_show_hol = tk.BooleanVar(value=self.settings["show_holiday_planner"])
        self.var_show_usdt = tk.BooleanVar(value=self.settings["show_usdt_price"])
        self.var_show_bm = tk.BooleanVar(value=self.settings["show_bargheman"])
        for lbl, var in (("تقویم ماهانه", self.var_show_cal), ("آب‌وهوا و آلودگی هوا (AQI)", self.var_show_weather),
                         ("هوشمند تعطیلات ۲۰ روزه", self.var_show_hol), ("میانگین ۵ صرافی تتر", self.var_show_usdt),
                         ("خاموشی برق من", self.var_show_bm)):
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
            text="طراح و توسعه‌دهنده TimeHover؛ دستیار فوق‌سبک و هوشمند دسکتاپ برای کاربران ایرانی با تمرکز بر سرعت، زیبایی، پایداری و حفظ حریم خصوصی.\n\nمجوز BSAL-1.0: استفاده شخصی، آموزشی و بشردوستانه کاملاً آزاد است؛ هرگونه استفاده تجاری یا حذف نام سازنده ممنوع است.\nTelegram: @Ham3d_Note  |  GitHub: Ham3d-s",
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
        t = THEMES.get(self.settings.get("theme_id", "emerald"), THEMES["emerald"])
        try:
            self.attributes("-alpha", float(self.settings.get("opacity", 0.94)))
        except Exception:
            pass
        self.configure(bg=t["bg"])
        self.outer.config(bg=t["bg"], highlightbackground=t["border"])
        self.main_frame.config(bg=t["bg"])
        self.lbl_clock.config(bg=t["bg"], fg=t["fg"])
        self.lbl_footer.config(bg=t["bg"], fg=t["muted"])
        for btn in (self.btn_close, self.btn_settings, self.btn_refresh):
            btn.config(bg=t["card"], fg=t["accent"] if btn == self.btn_refresh else t["fg"])

        for card in (self.card_date, self.card_weather, self.card_holiday, self.card_usdt, self.card_bm, self.card_cal):
            card.config(bg=t["card"])
        self.lbl_shamsi.config(bg=t["card"], fg=t["accent"])
        self.lbl_subdates.config(bg=t["card"], fg=t["muted"])
        self.lbl_weather.config(bg=t["card"], fg=t["fg"])
        self.lbl_holiday.config(bg=t["card"], fg="#C4B5FD")
        self.lbl_usdt.config(bg=t["card"], fg=t["accent"])
        self.lbl_bm.config(bg=t["card"], fg="#FBBF24")
        self.cal_grid_frame.config(bg=t["card"])

        # Toggle module visibility cleanly
        for card, key in ((self.card_weather, "show_weather_aqi"), (self.card_usdt, "show_usdt_price"),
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

        self.after(1000, self.tick_clock)

    def refresh_async(self):
        def worker():
            avg, cnt = fetch_usdt_5ex(self.settings) if self.settings.get("show_usdt_price", True) else (0, 0)
            w = fetch_weather_and_aqi(self.settings) if self.settings.get("show_weather_aqi", True) else None
            bm_state, bm_items = fetch_bargheman_outages(self.settings) if self.settings.get("show_bargheman", True) else ("off", [])

            def update_ui():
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
