using System;

namespace TimeHover
{
    // Single Source of Truth for application version (auto-synced by scripts/sync_repo.py & scripts/bump_version.py from root VERSION file)
    public static class AppVersion
    {
        public const string Current = "2.0.0";
        public const string Tag = "v2.0.0";
        public const string AssemblyQuad = "2.0.0.0";
        public const string ReleaseDate = "2026-12-01";

        // Structured plain-Persian highlights rendered as spotlight cards in AboutCreatorBuilder
        public static readonly string[] LatestUpdateHighlights = new string[]
        {
            "⚡|کرم‌چاله و کنترلر بی‌سیم v2.0 (WebSocket ۶۰Hz)|ترک‌پد کم‌تاخیر، کیبورد صوتی فارسی، مانیتور زنده تمام‌صفحه عمودی/افقی چندمانیتوره (تا Ultra HD)، انتقال فایل و پاکت یک‌بارخوان RAM با موتور اتصال هوشمند (LAN، Hotspot، USB، Mesh VPN و پل SOCKS5/HTTPS برای Pinggy، localhost.run و Cloudflare).",
            "⧉|پرتال زنده DWM (Alt+P)|برش زنده ۶۰fps از هر تکه یا تک‌کلیک برای کل پنجره، با حالت شبح عبور کلیک، حالت بدون هدر، اسنپ ۴ گوشه و عکسبرداری فوری به کلیپ‌بورد.",
            "⌨|نجات کیبورد + بازار زنده + لنز کلیپ‌بورد|جایگزینی مستقیم متن اشتباه فارسی ⇄ انگلیسی (Alt+Q)، کپسول چنددارایی زنده (USDT/BTC/GRAM) و تبدیل آنی ارز، تاریخ و تایم‌زون از کلیپ‌بورد.",
            "🔌|برق من ۴ لایه + رادار v2rayN + خودترمیمی|اتصال هوشمند تک‌کلیک خاموشی برق با هایبرنت خودکار، سنجش زنده پینگ داخلی/تونل و معماری فوق‌سبک بدون وابستگی با رمزنگاری DPAPI."
        };
    }
}
