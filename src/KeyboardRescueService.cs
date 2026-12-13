using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace TimeHover
{
    public class KeyboardRescueResult
    {
        public bool Changed { get; set; }
        public string OriginalText { get; set; }
        public string FixedText { get; set; }
        public string DirectionLabel { get; set; }
        public bool TargetIsPersian { get; set; }
        public double Confidence { get; set; }
        public bool ReplacedInPlace { get; set; }
        public bool ShouldShowInAppCard { get; set; }
        public string OutputModeUsed { get; set; }
    }

    public class KeyboardRescueService : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint WM_INPUTLANGCHANGEREQUEST = 0x0050;
        private const uint INPUTLANGCHANGE_FORWARD = 0x0002;
        private const int HotkeyId = 0x5448; // 'TH'

        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint MAPVK_VK_TO_VSC = 0;

        private const ushort VK_SHIFT = 0x10;
        private const ushort VK_LSHIFT = 0xA0;
        private const ushort VK_RSHIFT = 0xA1;
        private const ushort VK_CONTROL = 0x11;
        private const ushort VK_LCONTROL = 0xA2;
        private const ushort VK_RCONTROL = 0xA3;
        private const ushort VK_MENU = 0x12;
        private const ushort VK_LMENU = 0xA4;
        private const ushort VK_RMENU = 0xA5;
        private const ushort VK_HOME = 0x24;
        private const ushort VK_RIGHT = 0x27;
        private const ushort VK_A = 0x41;
        private const ushort VK_C = 0x43;
        private const ushort VK_V = 0x56;

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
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

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        // Standard Persian (ISIRI 9147 / Windows 10-11 Standard Persian) EN -> FA map
        private static readonly Dictionary<char, char> EnToFaStandard = new Dictionary<char, char>
        {
            {'q', 'ض'}, {'w', 'ص'}, {'e', 'ث'}, {'r', 'ق'}, {'t', 'ف'}, {'y', 'غ'}, {'u', 'ع'}, {'i', 'ه'}, {'o', 'خ'}, {'p', 'ح'}, {'[', 'ج'}, {']', 'چ'},
            {'a', 'ش'}, {'s', 'س'}, {'d', 'ی'}, {'f', 'ب'}, {'g', 'ل'}, {'h', 'ا'}, {'j', 'ت'}, {'k', 'ن'}, {'l', 'م'}, {';', 'ک'}, {'\'', 'گ'}, {'\\', 'پ'},
            {'z', 'ظ'}, {'x', 'ط'}, {'c', 'ز'}, {'v', 'ر'}, {'b', 'ذ'}, {'n', 'د'}, {'m', 'پ'}, {',', 'و'}, {'`', 'پ'},
            {'H', 'آ'}, {'C', 'ژ'}, {'M', 'ئ'}, {'N', 'أ'}, {'B', 'إ'}, {'T', '،'}, {'?', '؟'}, {'E', 'ٍ'}, {'R', 'ٌ'}, {'Q', 'ً'}, {'W', 'َ'}, {'A', 'ُ'}, {'S', 'ِ'}, {'D', 'ّ'}, {'F', 'ة'}, {'G', 'ۀ'}, {'J', 'ـ'}, {'K', '«'}, {'L', '»'}
        };

        // Legacy Windows Persian (where 'm' -> 'ئ' and '\' -> 'پ')
        private static readonly Dictionary<char, char> EnToFaLegacy = new Dictionary<char, char>
        {
            {'q', 'ض'}, {'w', 'ص'}, {'e', 'ث'}, {'r', 'ق'}, {'t', 'ف'}, {'y', 'غ'}, {'u', 'ع'}, {'i', 'ه'}, {'o', 'خ'}, {'p', 'ح'}, {'[', 'ج'}, {']', 'چ'},
            {'a', 'ش'}, {'s', 'س'}, {'d', 'ی'}, {'f', 'ب'}, {'g', 'ل'}, {'h', 'ا'}, {'j', 'ت'}, {'k', 'ن'}, {'l', 'م'}, {';', 'ک'}, {'\'', 'گ'}, {'\\', 'پ'},
            {'z', 'ظ'}, {'x', 'ط'}, {'c', 'ز'}, {'v', 'ر'}, {'b', 'ذ'}, {'n', 'د'}, {'m', 'ئ'}, {',', 'و'}, {'`', 'پ'},
            {'H', 'آ'}, {'C', 'ژ'}, {'M', 'ئ'}, {'T', '،'}, {'?', '؟'}
        };

        private static readonly Dictionary<char, char> FaToEnMap = new Dictionary<char, char>
        {
            {'ض', 'q'}, {'ص', 'w'}, {'ث', 'e'}, {'ق', 'r'}, {'ف', 't'}, {'غ', 'y'}, {'ع', 'u'}, {'ه', 'i'}, {'خ', 'o'}, {'ح', 'p'}, {'ج', '['}, {'چ', ']'},
            {'ش', 'a'}, {'س', 's'}, {'ی', 'd'}, {'ي', 'd'}, {'ب', 'f'}, {'ل', 'g'}, {'ا', 'h'}, {'آ', 'H'}, {'ت', 'j'}, {'ن', 'k'}, {'م', 'l'}, {'ک', ';'}, {'ك', ';'}, {'گ', '\''},
            {'ظ', 'z'}, {'ط', 'x'}, {'ز', 'c'}, {'ژ', 'C'}, {'ر', 'v'}, {'ذ', 'b'}, {'د', 'n'}, {'پ', 'm'}, {'ئ', 'm'}, {'و', ','}, {'؟', '?'}, {'،', 'T'}, {'ۀ', 'G'}, {'ة', 'F'}
        };

        private static readonly HashSet<string> CommonPersianWords = new HashSet<string>
        {
            "سلام", "خوبی", "چطوری", "ممنون", "مرسی", "باشه", "بله", "خیر", "چرا", "کجا",
            "الان", "امروز", "فردا", "دیروز", "ساعت", "برنامه", "ویندوز", "اینترنت", "تهران", "ایران",
            "میخوام", "میشه", "دارم", "هست", "نیست", "برای", "اینکه", "خیلی", "عالی", "لطفا", "ببخشید"
        };

        private static readonly HashSet<string> CommonEnglishWords = new HashSet<string>
        {
            "hello", "hi", "thanks", "thank", "please", "sorry", "yes", "no", "ok", "okay",
            "good", "great", "what", "when", "where", "why", "how", "this", "that", "with",
            "from", "have", "will", "would", "could", "should", "test", "code", "file", "time", "world"
        };

        private HwndSource _hwndSource;
        private IntPtr _hwnd;
        private bool _hotkeyRegistered;
        private bool _autoWatchActive;
        private string _lastDismissedRaw;
        private int _isRescuing;

        public bool AutoWatchActive
        {
            get { return _autoWatchActive; }
            set { _autoWatchActive = value; }
        }

        public event Action HotkeyPressed;

        public KeyboardRescueService(bool initialAutoWatch)
        {
            _autoWatchActive = initialAutoWatch;
            _lastDismissedRaw = string.Empty;
        }

        public void DismissRaw(string raw)
        {
            _lastDismissedRaw = raw ?? string.Empty;
        }

        public void AttachAndRegisterHotkey(Window owner, AppSettings settings)
        {
            try
            {
                // Use a dedicated hidden message-only HWND so we NEVER alter CalendarPopupWindow lifecycle or hover visibility!
                if (_hwndSource == null)
                {
                    HwndSourceParameters p = new HwndSourceParameters("TimeHoverHotkeySink");
                    p.Width = 0;
                    p.Height = 0;
                    p.WindowStyle = 0;
                    p.ParentWindow = new IntPtr(-3); // HWND_MESSAGE
                    _hwndSource = new HwndSource(p);
                    _hwndSource.AddHook(WndProc);
                    _hwnd = _hwndSource.Handle;
                }
                if (_hwnd == IntPtr.Zero) return;

                UnregisterCurrentHotkey();

                if (settings == null || !settings.KeyboardRescueEnabled) return;

                uint mods;
                uint vk;
                ParseHotkeySpec(settings.KeyboardRescueHotkey, out mods, out vk);
                _hotkeyRegistered = RegisterHotKey(_hwnd, HotkeyId, mods | MOD_NOREPEAT, vk);
            }
            catch { }
        }

        public void UnregisterCurrentHotkey()
        {
            try
            {
                if (_hotkeyRegistered && _hwnd != IntPtr.Zero)
                {
                    UnregisterHotKey(_hwnd, HotkeyId);
                    _hotkeyRegistered = false;
                }
            }
            catch { }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HotkeyId)
            {
                // NEVER block WndProc or the UI thread! Dispatch immediately so Windows stays 100% responsive.
                handled = true;
                if (HotkeyPressed != null)
                {
                    Dispatcher d = Application.Current != null ? Application.Current.Dispatcher : null;
                    if (d != null)
                    {
                        d.BeginInvoke(new Action(delegate { if (HotkeyPressed != null) HotkeyPressed(); }), DispatcherPriority.Background);
                    }
                    else
                    {
                        HotkeyPressed();
                    }
                }
            }
            return IntPtr.Zero;
        }

        public static void ParseHotkeySpec(string spec, out uint mods, out uint vk)
        {
            string s = (spec ?? "Alt+Q").Trim().ToUpperInvariant();
            if (s == "PAUSE")
            {
                mods = 0;
                vk = 0x13; // VK_PAUSE
                return;
            }
            if (s == "CTRL+SHIFT+L")
            {
                mods = MOD_CONTROL | MOD_SHIFT;
                vk = 0x4C; // L
                return;
            }
            if (s == "ALT+Q") { mods = MOD_ALT; vk = 0x51; return; }
            if (s == "ALT+SHIFT+Q")
            {
                mods = MOD_ALT | MOD_SHIFT;
                vk = 0x51; // Q
                return;
            }
            mods = MOD_CONTROL | MOD_SHIFT;
            vk = 0x51;
        }

        public static string NormalizeOutputMode(string rawMode)
        {
            if (string.Equals(rawMode, "InPlace", StringComparison.OrdinalIgnoreCase)) return "InPlace";
            if (string.Equals(rawMode, "AppCard", StringComparison.OrdinalIgnoreCase)) return "AppCard";
            return "Both";
        }

        // 100% Async Non-Blocking Keyboard Rescue using Win32 SendInput + Hardware Scan Codes.
        // Zero UI-thread freezes, works cleanly with Alt+Q in Chrome, Telegram, VS Code, Word, Notepad, etc.
        public async Task<KeyboardRescueResult> RescueActiveSelectionAsync(AppSettings settings, Dispatcher uiDispatcher)
        {
            if (Interlocked.CompareExchange(ref _isRescuing, 1, 0) != 0) return null;
            try
            {
                IntPtr targetHwnd = GetForegroundWindow();
                string outputMode = NormalizeOutputMode(settings != null ? settings.KeyboardRescueOutputMode : "Both");
                bool doInPlace = (outputMode == "InPlace" || outputMode == "Both");
                bool doAppCard = (outputMode == "AppCard" || outputMode == "Both");

                // 1. Wait asynchronously for user to lift Alt/Shift/Ctrl fingers (zero UI blocking!)
                await WaitAndReleaseModifiersAsync().ConfigureAwait(false);

                string previousClip = await ReadClipboardTextOnUiAsync(uiDispatcher).ConfigureAwait(false);
                string sentinel = "__TH_KB_EMPTY__" + Guid.NewGuid().ToString("N");

                bool hadInPlaceSelection = false;
                bool autoSelected = false;
                string selected = string.Empty;

                // 2. Attempt 1: Explicit user selection (Ctrl+C)
                await WriteClipboardTextOnUiAsync(uiDispatcher, sentinel).ConfigureAwait(false);
                await Task.Delay(25).ConfigureAwait(false);
                SendCtrlChord(VK_C);
                await Task.Delay(110).ConfigureAwait(false);
                selected = await ReadClipboardTextOnUiAsync(uiDispatcher).ConfigureAwait(false);

                if (!string.IsNullOrEmpty(selected) && selected != sentinel)
                {
                    hadInPlaceSelection = true;
                }
                else
                {
                    // 3. Attempt 2: Auto-select current typed line before cursor (Shift+Home -> Ctrl+C)
                    SendShiftHome();
                    await Task.Delay(45).ConfigureAwait(false);
                    await WriteClipboardTextOnUiAsync(uiDispatcher, sentinel).ConfigureAwait(false);
                    await Task.Delay(20).ConfigureAwait(false);
                    SendCtrlChord(VK_C);
                    await Task.Delay(110).ConfigureAwait(false);
                    selected = await ReadClipboardTextOnUiAsync(uiDispatcher).ConfigureAwait(false);

                    if (!string.IsNullOrEmpty(selected) && selected != sentinel)
                    {
                        hadInPlaceSelection = true;
                        autoSelected = true;
                    }
                    else
                    {
                        // 4. Attempt 3: Fallback for single-line / RTL fields (Ctrl+A -> Ctrl+C, guarded <= 800 chars)
                        SendCtrlChord(VK_A);
                        await Task.Delay(45).ConfigureAwait(false);
                        await WriteClipboardTextOnUiAsync(uiDispatcher, sentinel).ConfigureAwait(false);
                        await Task.Delay(20).ConfigureAwait(false);
                        SendCtrlChord(VK_C);
                        await Task.Delay(110).ConfigureAwait(false);
                        selected = await ReadClipboardTextOnUiAsync(uiDispatcher).ConfigureAwait(false);

                        if (!string.IsNullOrEmpty(selected) && selected != sentinel && selected.Trim().Length <= 800)
                        {
                            hadInPlaceSelection = true;
                            autoSelected = true;
                        }
                        else if (!string.IsNullOrEmpty(selected) && selected != sentinel)
                        {
                            SendSingleKey(VK_RIGHT, true);
                            selected = string.Empty;
                        }
                    }
                }

                string targetText = hadInPlaceSelection ? selected : previousClip;
                if (string.IsNullOrWhiteSpace(targetText))
                {
                    if (!string.IsNullOrEmpty(previousClip))
                    {
                        await WriteClipboardTextOnUiAsync(uiDispatcher, previousClip).ConfigureAwait(false);
                    }
                    return null;
                }

                KeyboardRescueResult res = AnalyzeAndRescue(targetText, settings, true);
                if (res != null && res.Changed)
                {
                    res.OutputModeUsed = outputMode;
                    res.ShouldShowInAppCard = doAppCard;

                    if (doInPlace && hadInPlaceSelection)
                    {
                        string replacement = PreserveOuterWhitespace(targetText, res.FixedText);
                        await WriteClipboardTextOnUiAsync(uiDispatcher, replacement).ConfigureAwait(false);
                        await Task.Delay(50).ConfigureAwait(false);

                        if (targetHwnd != IntPtr.Zero && GetForegroundWindow() != targetHwnd)
                        {
                            try { SetForegroundWindow(targetHwnd); } catch { }
                            await Task.Delay(35).ConfigureAwait(false);
                        }

                        ReleaseAllModifiersViaSendInput();
                        SendCtrlChord(VK_V);
                        res.ReplacedInPlace = true;

                        // Wait for foreground app to finish pasting before touching clipboard again
                        await Task.Delay(150).ConfigureAwait(false);

                        if (!doAppCard && !string.IsNullOrEmpty(previousClip))
                        {
                            await Task.Delay(50).ConfigureAwait(false);
                            await WriteClipboardTextOnUiAsync(uiDispatcher, previousClip).ConfigureAwait(false);
                        }
                    }
                    else
                    {
                        if (autoSelected) SendSingleKey(VK_RIGHT, true);
                        await WriteClipboardTextOnUiAsync(uiDispatcher, res.FixedText).ConfigureAwait(false);
                    }

                    if (settings != null && settings.KeyboardRescueSwitchLayout)
                    {
                        SwitchForegroundKeyboardLayout(targetHwnd);
                    }

                    return res;
                }

                if (autoSelected) SendSingleKey(VK_RIGHT, true);
                if (!string.IsNullOrEmpty(previousClip))
                {
                    await WriteClipboardTextOnUiAsync(uiDispatcher, previousClip).ConfigureAwait(false);
                }
            }
            catch { }
            finally
            {
                Interlocked.Exchange(ref _isRescuing, 0);
            }
            return null;
        }

        private static string PreserveOuterWhitespace(string original, string fixedTrimmed)
        {
            if (string.IsNullOrEmpty(original)) return fixedTrimmed ?? string.Empty;
            int start = 0;
            while (start < original.Length && char.IsWhiteSpace(original[start])) start++;
            int end = original.Length - 1;
            while (end >= start && char.IsWhiteSpace(original[end])) end--;
            string lead = (start > 0) ? original.Substring(0, start) : string.Empty;
            string trail = (end < original.Length - 1) ? original.Substring(end + 1) : string.Empty;
            return lead + (fixedTrimmed ?? string.Empty) + trail;
        }

        private static async Task<string> ReadClipboardTextOnUiAsync(Dispatcher uiDispatcher)
        {
            if (uiDispatcher == null) return string.Empty;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    return await uiDispatcher.InvokeAsync(new Func<string>(delegate
                    {
                        try { return Clipboard.ContainsText() ? (Clipboard.GetText() ?? string.Empty) : string.Empty; }
                        catch { return string.Empty; }
                    })).Task.ConfigureAwait(false);
                }
                catch { }
                await Task.Delay(25).ConfigureAwait(false);
            }
            return string.Empty;
        }

        private static async Task WriteClipboardTextOnUiAsync(Dispatcher uiDispatcher, string text)
        {
            if (uiDispatcher == null || text == null) return;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                bool ok = false;
                try
                {
                    ok = await uiDispatcher.InvokeAsync(new Func<bool>(delegate
                    {
                        try { Clipboard.SetText(text); return true; }
                        catch { return false; }
                    })).Task.ConfigureAwait(false);
                }
                catch { }
                if (ok) return;
                await Task.Delay(25).ConfigureAwait(false);
            }
        }

        private static async Task WaitAndReleaseModifiersAsync()
        {
            // Give user up to 450ms to release Alt / Shift / Ctrl physically without blocking the UI thread
            for (int i = 0; i < 30; i++)
            {
                bool shiftDown = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
                bool altDown = (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
                bool ctrlDown = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
                if (!shiftDown && !altDown && !ctrlDown) break;
                await Task.Delay(15).ConfigureAwait(false);
            }
            ReleaseAllModifiersViaSendInput();
            await Task.Delay(35).ConfigureAwait(false);
        }

        private static INPUT MakeKeyInput(ushort vk, bool keyUp, bool extended)
        {
            uint flags = 0;
            if (extended) flags |= KEYEVENTF_EXTENDEDKEY;
            if (keyUp) flags |= KEYEVENTF_KEYUP;
            ushort scan = (ushort)MapVirtualKey(vk, MAPVK_VK_TO_VSC);
            INPUT inp = new INPUT();
            inp.type = INPUT_KEYBOARD;
            inp.U.ki.wVk = vk;
            inp.U.ki.wScan = scan;
            inp.U.ki.dwFlags = flags;
            inp.U.ki.time = 0;
            inp.U.ki.dwExtraInfo = IntPtr.Zero;
            return inp;
        }

        private static void ReleaseAllModifiersViaSendInput()
        {
            INPUT[] inputs = new INPUT[]
            {
                MakeKeyInput(VK_LMENU, true, false),
                MakeKeyInput(VK_RMENU, true, true),
                MakeKeyInput(VK_MENU, true, false),
                MakeKeyInput(VK_LSHIFT, true, false),
                MakeKeyInput(VK_RSHIFT, true, false),
                MakeKeyInput(VK_SHIFT, true, false),
                MakeKeyInput(VK_LCONTROL, true, false),
                MakeKeyInput(VK_RCONTROL, true, true),
                MakeKeyInput(VK_CONTROL, true, false)
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private static void SendCtrlChord(ushort vk)
        {
            INPUT[] inputs = new INPUT[]
            {
                MakeKeyInput(VK_LCONTROL, false, false),
                MakeKeyInput(vk, false, false),
                MakeKeyInput(vk, true, false),
                MakeKeyInput(VK_LCONTROL, true, false)
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private static void SendShiftHome()
        {
            INPUT[] inputs = new INPUT[]
            {
                MakeKeyInput(VK_LSHIFT, false, false),
                MakeKeyInput(VK_HOME, false, true),
                MakeKeyInput(VK_HOME, true, true),
                MakeKeyInput(VK_LSHIFT, true, false)
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private static void SendSingleKey(ushort vk, bool extended)
        {
            INPUT[] inputs = new INPUT[]
            {
                MakeKeyInput(vk, false, extended),
                MakeKeyInput(vk, true, extended)
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public KeyboardRescueResult AnalyzeAndRescue(string raw, AppSettings settings, bool forceConvert)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string text = raw.Trim();
            if (text.Length < 2 || text.Length > 800) return null;
            if (!forceConvert && string.Equals(text, _lastDismissedRaw, StringComparison.Ordinal)) return null;

            if (!forceConvert && IsProtectedTechnicalToken(text)) return null;

            string dirMode = (settings != null && !string.IsNullOrEmpty(settings.KeyboardRescueDirection))
                ? settings.KeyboardRescueDirection : "Auto";
            bool useLegacy = (settings != null && string.Equals(settings.KeyboardRescueLayout, "Legacy", StringComparison.OrdinalIgnoreCase));

            int latinCount = 0;
            int persianCount = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z')) latinCount++;
                else if (ch >= '\u0600' && ch <= '\u06FF') persianCount++;
            }

            if (latinCount == 0 && persianCount == 0) return null;

            bool tryEnToFa = (latinCount >= persianCount) && !string.Equals(dirMode, "FaToEn", StringComparison.OrdinalIgnoreCase);
            bool tryFaToEn = (persianCount > latinCount) && !string.Equals(dirMode, "EnToFa", StringComparison.OrdinalIgnoreCase);

            if (tryEnToFa)
            {
                string converted = ConvertEnToFa(text, useLegacy);
                double conf = ScoreEnToFa(text, converted);
                if (forceConvert || conf >= 0.62)
                {
                    return new KeyboardRescueResult
                    {
                        Changed = !string.Equals(converted, text, StringComparison.Ordinal),
                        OriginalText = text,
                        FixedText = converted,
                        DirectionLabel = "اصلاح کیبورد (انگلیسی ← فارسی)",
                        TargetIsPersian = true,
                        Confidence = conf
                    };
                }
            }

            if (tryFaToEn)
            {
                string converted = ConvertFaToEn(text);
                double conf = ScoreFaToEn(text, converted);
                if (forceConvert || conf >= 0.62)
                {
                    return new KeyboardRescueResult
                    {
                        Changed = !string.Equals(converted, text, StringComparison.Ordinal),
                        OriginalText = text,
                        FixedText = converted,
                        DirectionLabel = "اصلاح کیبورد (فارسی ← انگلیسی)",
                        TargetIsPersian = false,
                        Confidence = conf
                    };
                }
            }

            return null;
        }

        public static string ConvertEnToFa(string input, bool legacyLayout)
        {
            Dictionary<char, char> map = legacyLayout ? EnToFaLegacy : EnToFaStandard;
            StringBuilder sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char ch = input[i];
                char mapped;
                if (map.TryGetValue(ch, out mapped)) sb.Append(mapped);
                else if (char.IsUpper(ch) && map.TryGetValue(char.ToLowerInvariant(ch), out mapped)) sb.Append(mapped);
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        public static string ConvertFaToEn(string input)
        {
            StringBuilder sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char ch = input[i];
                char mapped;
                if (FaToEnMap.TryGetValue(ch, out mapped)) sb.Append(mapped);
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        private static bool IsProtectedTechnicalToken(string text)
        {
            if (Regex.IsMatch(text, "^https?://", RegexOptions.IgnoreCase)) return true;
            if (Regex.IsMatch(text, "^www\\.", RegexOptions.IgnoreCase)) return true;
            if (text.IndexOf('@') > 0 && text.IndexOf('.') > text.IndexOf('@')) return true;
            if (Regex.IsMatch(text, "^[A-Za-z]:\\\\")) return true;
            if (Regex.IsMatch(text, "^[0-9\\s\\.,:\\-/\\+\\$€£¥%]+$")) return true;
            if (text.IndexOf('_') >= 0 && text.IndexOf(' ') < 0) return true;
            return false;
        }

        private static double ScoreEnToFa(string latin, string persian)
        {
            string[] words = latin.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            string[] faWords = persian.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return 0.0;

            int knownEn = 0;
            int vowellessEn = 0;
            int weirdPunctInWord = 0;
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i].Trim(',', '.', '!', '?').ToLowerInvariant();
                if (CommonEnglishWords.Contains(w)) knownEn++;
                if (w.Length >= 3 && !Regex.IsMatch(w, "[aeiouy]")) vowellessEn++;
                if (Regex.IsMatch(words[i], "[a-zA-Z][;,\\[\\]'\\\\][a-zA-Z]")) weirdPunctInWord++;
            }

            int knownFa = 0;
            for (int i = 0; i < faWords.Length; i++)
            {
                string fw = faWords[i].Trim('،', '.', '!', '؟');
                if (CommonPersianWords.Contains(fw)) knownFa++;
            }

            if (knownEn > 0 && knownFa == 0 && weirdPunctInWord == 0) return 0.1;

            double score = 0.0;
            if (knownFa > 0) score += 0.65;
            if (weirdPunctInWord > 0) score += 0.55;
            if (vowellessEn > 0) score += 0.45 * ((double)vowellessEn / words.Length);

            int strongFaChars = 0;
            for (int i = 0; i < persian.Length; i++)
            {
                char c = persian[i];
                if (c == 'ا' || c == 'ی' || c == 'ن' || c == 'ر' || c == 'م' || c == 'ت' || c == 'س' || c == 'د' || c == 'ل')
                    strongFaChars++;
            }
            if (persian.Length >= 4 && ((double)strongFaChars / persian.Length) >= 0.48 && vowellessEn > 0)
            {
                score += 0.30;
            }

            return Math.Min(1.0, score);
        }

        private static double ScoreFaToEn(string persian, string latin)
        {
            string[] enWords = latin.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (enWords.Length == 0) return 0.0;

            int knownEn = 0;
            int vowelEn = 0;
            for (int i = 0; i < enWords.Length; i++)
            {
                string w = enWords[i].Trim(',', '.', '!', '?').ToLowerInvariant();
                if (CommonEnglishWords.Contains(w)) knownEn++;
                if (w.Length >= 2 && Regex.IsMatch(w, "[aeiouy]") && Regex.IsMatch(w, "^[a-z]+$")) vowelEn++;
            }

            int rareFaClusters = 0;
            if (persian.IndexOf("ث") >= 0 || persian.IndexOf("ض") >= 0 || persian.IndexOf("ص") >= 0 || persian.IndexOf("ظ") >= 0)
            {
                rareFaClusters++;
            }

            double score = 0.0;
            if (knownEn > 0) score += 0.72;
            if (vowelEn == enWords.Length && rareFaClusters > 0 && enWords.Length >= 1) score += 0.45;
            return Math.Min(1.0, score);
        }

        private static void SwitchForegroundKeyboardLayout(IntPtr preferredHwnd)
        {
            try
            {
                IntPtr fg = (preferredHwnd != IntPtr.Zero) ? preferredHwnd : GetForegroundWindow();
                if (fg != IntPtr.Zero)
                {
                    PostMessage(fg, WM_INPUTLANGCHANGEREQUEST, (IntPtr)INPUTLANGCHANGE_FORWARD, IntPtr.Zero);
                }
            }
            catch { }
        }

        public void Dispose()
        {
            UnregisterCurrentHotkey();
            if (_hwndSource != null)
            {
                try { _hwndSource.RemoveHook(WndProc); _hwndSource.Dispose(); } catch { }
                _hwndSource = null;
                _hwnd = IntPtr.Zero;
            }
        }
    }

    // Zero-glitch, non-activating Fluent notification toast (no DWM acrylic/transparency conflict!)
    public class KeyboardRescueToastWindow : Window
    {
        private static KeyboardRescueToastWindow _activeToast;

        private readonly DispatcherTimer _closeTimer;
        private readonly TranslateTransform _slide;
        private readonly Action _onOpenApp;
        private bool _closing;

        public KeyboardRescueToastWindow(KeyboardRescueResult result, string fontName, Action onOpenApp)
        {
            _onOpenApp = onOpenApp;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = 342;
            FlowDirection = FlowDirection.RightToLeft;
            FontFamily = new FontFamily((string.IsNullOrEmpty(fontName) ? "Vazirmatn" : fontName) + ", Vazirmatn, Segoe UI, Tahoma");

            _slide = new TranslateTransform(0, 14);
            RenderTransform = _slide;
            Opacity = 0;

            string title = (result != null && result.ReplacedInPlace)
                ? "متن جایگزین شد و در کادر TimeHover آماده است"
                : "متن صحیح در کادر TimeHover آماده مشاهده است";
            string previewText = (result != null && !string.IsNullOrEmpty(result.FixedText)) ? result.FixedText : string.Empty;
            if (previewText.Length > 72) previewText = previewText.Substring(0, 70) + "…";

            Border shell = new Border
            {
                CornerRadius = new CornerRadius(15),
                Background = new SolidColorBrush(Color.FromArgb(245, 13, 22, 38)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(190, 34, 211, 238)),
                BorderThickness = new Thickness(1.2),
                Margin = new Thickness(4),
                ClipToBounds = true
            };

            StackPanel outer = new StackPanel();
            outer.Children.Add(new Border
            {
                Height = 3,
                Background = new LinearGradientBrush(
                    Color.FromRgb(34, 211, 238),
                    Color.FromRgb(16, 185, 129),
                    0)
            });

            StackPanel content = new StackPanel { Margin = new Thickness(13, 10, 13, 11) };

            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconPill = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Color.FromArgb(52, 34, 211, 238)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(120, 34, 211, 238)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            iconPill.Child = new TextBlock
            {
                Text = "⌨",
                FontSize = 13.5,
                Foreground = new SolidColorBrush(Color.FromRgb(103, 232, 249)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(iconPill, 0);
            header.Children.Add(iconPill);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 11.2,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(236, 254, 255)),
                TextWrapping = TextWrapping.Wrap
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = (result != null && !string.IsNullOrEmpty(result.DirectionLabel)) ? result.DirectionLabel : "نجات‌دهنده هوشمند کیبورد",
                FontSize = 9.5,
                Foreground = new SolidColorBrush(Color.FromRgb(103, 232, 249)),
                Margin = new Thickness(0, 1, 0, 0)
            });
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            Button closeBtn = new Button
            {
                Content = "✕",
                Width = 22,
                Height = 22,
                FontSize = 10,
                Cursor = Cursors.Hand,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Top
            };
            closeBtn.Click += delegate { CloseSmoothly(); };
            Grid.SetColumn(closeBtn, 2);
            header.Children.Add(closeBtn);
            content.Children.Add(header);

            Border previewBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(55, 34, 211, 238)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 8)
            };
            previewBox.Child = new TextBlock
            {
                Text = previewText,
                FontSize = 11.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 44
            };
            content.Children.Add(previewBox);

            Grid actions = new Grid();
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button openBtn = CreateToastButton("مشاهده در کادر برنامه  ←", true);
            openBtn.Click += delegate
            {
                CloseSmoothly();
                if (_onOpenApp != null) _onOpenApp();
            };
            Grid.SetColumn(openBtn, 0);
            actions.Children.Add(openBtn);

            Button copyBtn = CreateToastButton("کپی", false);
            copyBtn.Click += delegate
            {
                try
                {
                    if (result != null && !string.IsNullOrEmpty(result.FixedText))
                    {
                        Clipboard.SetText(result.FixedText);
                        copyBtn.Content = "کپی شد ✓";
                    }
                }
                catch { }
            };
            Grid.SetColumn(copyBtn, 2);
            actions.Children.Add(copyBtn);

            content.Children.Add(actions);
            outer.Children.Add(content);
            shell.Child = outer;
            Content = shell;

            SourceInitialized += delegate
            {
                WindowBlurHelper.SetNonActivatingMode(this, true);
            };

            _closeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5.0) };
            _closeTimer.Tick += delegate { CloseSmoothly(); };

            MouseEnter += delegate { _closeTimer.Stop(); };
            MouseLeave += delegate { if (!_closing) _closeTimer.Start(); };
        }

        private static Button CreateToastButton(string text, bool primary)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = 10.5,
                FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
                Padding = new Thickness(10, 4.5, 10, 4.5),
                Cursor = Cursors.Hand,
                Foreground = new SolidColorBrush(primary ? Color.FromRgb(103, 232, 249) : Color.FromRgb(226, 232, 240)),
                Background = new SolidColorBrush(primary ? Color.FromArgb(46, 34, 211, 238) : Color.FromArgb(24, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(primary ? Color.FromArgb(120, 34, 211, 238) : Color.FromArgb(45, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
            return btn;
        }

        public static void ShowForResult(KeyboardRescueResult result, string fontName, Action onOpenApp)
        {
            try
            {
                if (_activeToast != null)
                {
                    try { _activeToast.Close(); } catch { }
                    _activeToast = null;
                }
                KeyboardRescueToastWindow toast = new KeyboardRescueToastWindow(result, fontName, onOpenApp);
                _activeToast = toast;
                toast.ShowToast();
            }
            catch { }
        }

        public void ShowToast()
        {
            Show();
            UpdateLayout();

            Rect work = SystemParameters.WorkArea;
            Left = work.Right - ActualWidth - 10;
            Top = work.Bottom - ActualHeight - 10;

            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            _slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            _closeTimer.Start();
        }

        private void CloseSmoothly()
        {
            if (_closing) return;
            _closing = true;
            _closeTimer.Stop();

            DoubleAnimation fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160));
            fade.Completed += delegate
            {
                if (_activeToast == this) _activeToast = null;
                try { Close(); } catch { }
            };
            BeginAnimation(OpacityProperty, fade);
            _slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, TimeSpan.FromMilliseconds(160)));
        }
    }
}
