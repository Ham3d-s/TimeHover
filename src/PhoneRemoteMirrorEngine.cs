using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TimeHover
{
    public class RemoteMonitorInfo
    {
        public int Index { get; set; }
        public string Label { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool IsPrimary { get; set; }
    }

    // Native Win32 Hardware Input Injection & Low-Latency Multi-Monitor Screen Capture Engine
    // Zero external dependencies — C# 5 (.NET Framework 4.8) compatible.
    public static class PhoneRemoteMirrorEngine
    {
        private const uint INPUT_MOUSE = 0;
        private const uint INPUT_KEYBOARD = 1;

        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;
        private const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;
        private const uint MOUSEEVENTF_ABSOLUTE = 0x8000;

        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint KEYEVENTF_UNICODE = 0x0004;

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public INPUTUNION u;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool LockWorkStation();

        private static readonly ImageCodecInfo JpegCodec = FindJpegCodec();

        private static ImageCodecInfo FindJpegCodec()
        {
            try
            {
                ImageCodecInfo[] codecs = ImageCodecInfo.GetImageEncoders();
                for (int i = 0; i < codecs.Length; i++)
                {
                    if (codecs[i].FormatID == ImageFormat.Jpeg.Guid) return codecs[i];
                }
            }
            catch { }
            return null;
        }

        public static void MoveMouseRelative(int dx, int dy)
        {
            if (dx == 0 && dy == 0) return;
            INPUT[] inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].u.mi.dx = dx;
            inputs[0].u.mi.dy = dy;
            inputs[0].u.mi.dwFlags = MOUSEEVENTF_MOVE;
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void MouseClick(bool rightButton)
        {
            INPUT[] inputs = new INPUT[2];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].u.mi.dwFlags = rightButton ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_LEFTDOWN;
            inputs[1].type = INPUT_MOUSE;
            inputs[1].u.mi.dwFlags = rightButton ? MOUSEEVENTF_RIGHTUP : MOUSEEVENTF_LEFTUP;
            SendInput(2, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void MouseScroll(int wheelDelta)
        {
            if (wheelDelta == 0) return;
            INPUT[] inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].u.mi.mouseData = unchecked((uint)wheelDelta);
            inputs[0].u.mi.dwFlags = MOUSEEVENTF_WHEEL;
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static List<RemoteMonitorInfo> GetMonitors()
        {
            List<RemoteMonitorInfo> list = new List<RemoteMonitorInfo>();
            try
            {
                Screen[] all = Screen.AllScreens;
                for (int i = 0; i < all.Length; i++)
                {
                    Screen sc = all[i];
                    list.Add(new RemoteMonitorInfo
                    {
                        Index = i,
                        Label = sc.Primary ? ("مانیتور " + (i + 1) + " (اصلی)") : ("مانیتور " + (i + 1)),
                        Width = sc.Bounds.Width,
                        Height = sc.Bounds.Height,
                        IsPrimary = sc.Primary
                    });
                }
            }
            catch { }
            if (list.Count == 0)
            {
                Rectangle b = Screen.PrimaryScreen.Bounds;
                list.Add(new RemoteMonitorInfo { Index = 0, Label = "مانیتور ۱ (اصلی)", Width = b.Width, Height = b.Height, IsPrimary = true });
            }
            return list;
        }

        private static Rectangle ResolveTargetBounds(int screenIndex)
        {
            try
            {
                if (screenIndex < 0) return SystemInformation.VirtualScreen;
                Screen[] all = Screen.AllScreens;
                if (all != null && screenIndex >= 0 && screenIndex < all.Length) return all[screenIndex].Bounds;
            }
            catch { }
            return Screen.PrimaryScreen.Bounds;
        }

        // Clicks at normalized [0..1] coordinates on the primary screen
        public static void ClickNormalizedPrimary(double nx, double ny, bool rightButton)
        {
            ClickNormalizedScreen(0, nx, ny, rightButton);
        }

        // Clicks at normalized [0..1] coordinates on any monitor (or -1 for VirtualScreen)
        public static void ClickNormalizedScreen(int screenIndex, double nx, double ny, bool rightButton)
        {
            double cx = Math.Max(0.0, Math.Min(1.0, nx));
            double cy = Math.Max(0.0, Math.Min(1.0, ny));
            Rectangle target = ResolveTargetBounds(screenIndex);
            Rectangle virt = SystemInformation.VirtualScreen;

            int physX = target.Left + (int)Math.Round(cx * Math.Max(1, target.Width - 1));
            int physY = target.Top + (int)Math.Round(cy * Math.Max(1, target.Height - 1));

            int absX = (int)Math.Round((physX - virt.Left) * 65535.0 / Math.Max(1, virt.Width - 1));
            int absY = (int)Math.Round((physY - virt.Top) * 65535.0 / Math.Max(1, virt.Height - 1));

            INPUT[] inputs = new INPUT[3];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].u.mi.dx = absX;
            inputs[0].u.mi.dy = absY;
            inputs[0].u.mi.dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK;

            inputs[1].type = INPUT_MOUSE;
            inputs[1].u.mi.dwFlags = rightButton ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_LEFTDOWN;

            inputs[2].type = INPUT_MOUSE;
            inputs[2].u.mi.dwFlags = rightButton ? MOUSEEVENTF_RIGHTUP : MOUSEEVENTF_LEFTUP;

            SendInput(3, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        // Injects arbitrary Persian/English Unicode text directly into the active window
        public static void TypeUnicodeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\r') continue;
                if (ch == '\n')
                {
                    SendVirtualKey(0x0D); // Enter
                    continue;
                }
                INPUT[] inputs = new INPUT[2];
                inputs[0].type = INPUT_KEYBOARD;
                inputs[0].u.ki.wScan = ch;
                inputs[0].u.ki.dwFlags = KEYEVENTF_UNICODE;
                inputs[1].type = INPUT_KEYBOARD;
                inputs[1].u.ki.wScan = ch;
                inputs[1].u.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;
                SendInput(2, inputs, Marshal.SizeOf(typeof(INPUT)));
            }
        }

        public static void SendVirtualKey(ushort vk)
        {
            INPUT[] inputs = new INPUT[2];
            inputs[0].type = INPUT_KEYBOARD;
            inputs[0].u.ki.wVk = vk;
            inputs[1].type = INPUT_KEYBOARD;
            inputs[1].u.ki.wVk = vk;
            inputs[1].u.ki.dwFlags = KEYEVENTF_KEYUP;
            SendInput(2, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static bool ExecuteRemoteAction(string action)
        {
            string a = (action ?? string.Empty).Trim().ToLowerInvariant();
            if (a == "playpause") { SendVirtualKey(0xB3); return true; }
            if (a == "next") { SendVirtualKey(0xB0); return true; }
            if (a == "prev") { SendVirtualKey(0xB1); return true; }
            if (a == "volup") { SendVirtualKey(0xAF); return true; }
            if (a == "voldown") { SendVirtualKey(0xAE); return true; }
            if (a == "volmute") { SendVirtualKey(0xAD); return true; }
            if (a == "slide_next") { SendVirtualKey(0x27); return true; } // Right Arrow
            if (a == "slide_prev") { SendVirtualKey(0x25); return true; } // Left Arrow
            if (a == "enter") { SendVirtualKey(0x0D); return true; }
            if (a == "backspace") { SendVirtualKey(0x08); return true; }
            if (a == "esc") { SendVirtualKey(0x1B); return true; }
            if (a == "space") { SendVirtualKey(0x20); return true; }
            if (a == "lock") { LockWorkStation(); return true; }
            return false;
        }

        // Captures primary monitor to a scaled JPEG byte array in RAM (zero disk I/O, zero GDI leaks)
        public static byte[] CapturePrimaryScreenJpeg(int maxWidth, long jpegQuality)
        {
            return CaptureScreenJpeg(0, maxWidth, jpegQuality);
        }

        // Captures any monitor (or -1 for all monitors / virtual desktop) to a scaled JPEG byte array in RAM
        public static byte[] CaptureScreenJpeg(int screenIndex, int maxWidth, long jpegQuality)
        {
            try
            {
                Rectangle bounds = ResolveTargetBounds(screenIndex);
                if (bounds.Width <= 0 || bounds.Height <= 0) return null;

                int targetW = Math.Min(bounds.Width, Math.Max(320, Math.Min(2560, maxWidth)));
                int targetH = Math.Max(180, (int)Math.Round(bounds.Height * ((double)targetW / bounds.Width)));

                using (Bitmap raw = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(raw))
                    {
                        g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
                    }

                    using (Bitmap scaled = new Bitmap(targetW, targetH, PixelFormat.Format24bppRgb))
                    {
                        using (Graphics gs = Graphics.FromImage(scaled))
                        {
                            gs.InterpolationMode = (targetW >= 1400) ? InterpolationMode.HighQualityBilinear : InterpolationMode.Bilinear;
                            gs.CompositingQuality = CompositingQuality.HighSpeed;
                            gs.DrawImage(raw, 0, 0, targetW, targetH);
                        }

                        using (MemoryStream ms = new MemoryStream(65536))
                        {
                            if (JpegCodec != null)
                            {
                                using (EncoderParameters ep = new EncoderParameters(1))
                                {
                                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, Math.Max(25L, Math.Min(92L, jpegQuality)));
                                    scaled.Save(ms, JpegCodec, ep);
                                }
                            }
                            else
                            {
                                scaled.Save(ms, ImageFormat.Jpeg);
                            }
                            return ms.ToArray();
                        }
                    }
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
