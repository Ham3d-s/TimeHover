#!/usr/bin/env python3
"""
TimeHover Linux Edition (v4.4.0) - by Hamed Salehi (BSAL-1.0)
Lightweight floating dark-glass widget for Linux (Ubuntu/Fedora/Arch/KDE/GNOME).
Requires only Python 3 + python3-tk (zero third-party pip packages).
"""
import datetime, json, threading, urllib.request
import tkinter as tk

PERSIAN_DIGITS = str.maketrans("0123456789", "۰۱۲۳۴۵۶۷۸۹")
SHAMSI_MONTHS = ["فروردین","اردیبهشت","خرداد","تیر","مرداد","شهریور","مهر","آبان","آذر","دی","بهمن","اسفند"]
WEEKDAYS_FA = ["دوشنبه","سه‌شنبه","چهارشنبه","پنجشنبه","جمعه","شنبه","یکشنبه"]

def to_fa(s): return str(s).translate(PERSIAN_DIGITS)

def gregorian_to_jalali(gy, gm, gd):
    g_d_m = [0,31,59,90,120,151,181,212,243,273,304,334]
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

def fetch_json(url, timeout=6):
    req = urllib.request.Request(url, headers={"User-Agent": "TimeHover-Linux/4.4"})
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return json.loads(r.read().decode("utf-8", "ignore"))

def fetch_usdt_avg():
    prices = []
    try:
        d = fetch_json("https://apiv2.nobitex.ir/market/stats?srcCurrency=usdt&dstCurrency=rls")
        p = float(d["stats"]["usdt-rls"]["latest"]) / 10.0
        if p > 10000: prices.append(p)
    except Exception: pass
    try:
        d = fetch_json("https://api.wallex.ir/v1/markets")
        p = float(d["result"]["symbols"]["USDTTMN"]["stats"]["lastPrice"])
        if p > 10000: prices.append(p)
    except Exception: pass
    try:
        d = fetch_json("https://api.tabdeal.org/r/api/v1/trades?symbol=USDTIRT&limit=1")
        p = float(d[0]["price"])
        if p > 10000: prices.append(p)
    except Exception: pass
    return (round(sum(prices) / len(prices)), len(prices)) if prices else (0, 0)

def fetch_weather_tehran():
    try:
        w = fetch_json("https://api.open-meteo.com/v1/forecast?latitude=35.6892&longitude=51.3890&current=temperature_2m&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1")
        cur = round(w["current"]["temperature_2m"])
        mn = round(w["daily"]["temperature_2m_min"][0])
        mx = round(w["daily"]["temperature_2m_max"][0])
        aqi = None
        try:
            a = fetch_json("https://air-quality-api.open-meteo.com/v1/air-quality?latitude=35.6892&longitude=51.3890&current=us_aqi")
            aqi = round(a["current"]["us_aqi"])
        except Exception: pass
        return cur, mn, mx, aqi
    except Exception:
        return None

class TimeHoverLinux(tk.Tk):
    def __init__(self):
        super().__init__()
        self.title("TimeHover")
        self.overrideredirect(True)
        self.attributes("-topmost", True)
        try: self.attributes("-alpha", 0.94)
        except Exception: pass
        self.configure(bg="#111622")

        w, h = 360, 315
        sw, sh = self.winfo_screenwidth(), self.winfo_screenheight()
        self.geometry(f"{w}x{h}+{sw - w - 18}+{sh - h - 54}")

        frame = tk.Frame(self, bg="#111622", highlightbackground="#2A3447", highlightthickness=1, padx=16, pady=14)
        frame.pack(fill="both", expand=True)

        top = tk.Frame(frame, bg="#111622")
        top.pack(fill="x")
        tk.Button(top, text="✕", command=self.destroy, bg="#1E2536", fg="#CBD5E1", bd=0, padx=8, pady=2, cursor="hand2").pack(side="left")
        tk.Button(top, text="↻", command=self.refresh_async, bg="#1E2536", fg="#34D399", bd=0, padx=8, pady=2, cursor="hand2").pack(side="left", padx=6)
        self.lbl_clock = tk.Label(top, text="00:00:00", font=("Sans", 24, "bold"), bg="#111622", fg="#FFFFFF")
        self.lbl_clock.pack(side="right")

        self.lbl_shamsi = tk.Label(frame, text="...", font=("Sans", 13, "bold"), bg="#1A2233", fg="#34D399", pady=8)
        self.lbl_shamsi.pack(fill="x", pady=(10, 4))

        self.lbl_miladi = tk.Label(frame, text="...", font=("Sans", 10), bg="#1A2233", fg="#CBD5E1", pady=4)
        self.lbl_miladi.pack(fill="x", pady=(0, 8))

        self.lbl_weather = tk.Label(frame, text="در حال دریافت آب‌وهوا...", font=("Sans", 10), bg="#1A2233", fg="#7DD3FC", pady=8)
        self.lbl_weather.pack(fill="x", pady=(0, 8))

        self.lbl_usdt = tk.Label(frame, text="در حال دریافت قیمت تتر...", font=("Sans", 11, "bold"), bg="#1A2233", fg="#34D399", pady=8)
        self.lbl_usdt.pack(fill="x")

        tk.Label(frame, text="TimeHover v4.4.0 • Hamed Salehi (BSAL-1.0)", font=("Sans", 8), bg="#111622", fg="#64748B").pack(side="bottom", pady=(8, 0))

        self.bind("<Escape>", lambda e: self.destroy())
        self.tick_clock()
        self.refresh_async()

    def tick_clock(self):
        now = datetime.datetime.now()
        self.lbl_clock.config(text=to_fa(now.strftime("%H:%M:%S")))
        jy, jm, jd = gregorian_to_jalali(now.year, now.month, now.day)
        wd = WEEKDAYS_FA[now.weekday()]
        self.lbl_shamsi.config(text=f"{wd} {to_fa(jd)} {SHAMSI_MONTHS[jm-1]} {to_fa(jy)}")
        self.lbl_miladi.config(text=now.strftime("%d %B %Y"))
        self.after(1000, self.tick_clock)

    def refresh_async(self):
        def worker():
            avg, cnt = fetch_usdt_avg()
            w = fetch_weather_tehran()
            def update_ui():
                if avg > 0:
                    self.lbl_usdt.config(text=f"تتر: {to_fa(f'{avg:,}'.replace(',', '٬'))} تومان  ({to_fa(cnt)} صرافی)")
                else:
                    self.lbl_usdt.config(text="عدم دریافت قیمت تتر")
                if w:
                    cur, mn, mx, aqi = w
                    aqi_str = f"  •  AQI: {to_fa(aqi)}" if aqi is not None else ""
                    self.lbl_weather.config(text=f"تهران {to_fa(cur)}°  (↓{to_fa(mn)}° ↑{to_fa(mx)}°){aqi_str}")
                else:
                    self.lbl_weather.config(text="عدم دریافت آب‌وهوا")
            self.after(0, update_ui)
        threading.Thread(target=worker, daemon=True).start()

if __name__ == "__main__":
    TimeHoverLinux().mainloop()
