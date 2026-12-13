using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace TimeHover
{
    public class Program
    {
        private static Mutex _singleInstanceMutex;

        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "Global\\TimeHoverPersianCalendarMutex", out createdNew);
            if (!createdNew) return;

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += delegate (object sender, DispatcherUnhandledExceptionEventArgs exArgs)
                {
                    exArgs.Handled = true;
                };
                TaskScheduler.UnobservedTaskException += delegate (object sender, UnobservedTaskExceptionEventArgs exArgs)
                {
                    exArgs.SetObserved();
                };
                AppDomain.CurrentDomain.UnhandledException += delegate { };

                AppSettings settings = AppSettings.Load();
                NetworkClientFactory netFactory = new NetworkClientFactory(settings);

                TimeIrService timeIrService = new TimeIrService(netFactory);
                UsdtPriceService usdtService = new UsdtPriceService(netFactory);
                MarketAssetsService marketService = new MarketAssetsService(netFactory, usdtService);
                WeatherAqiService weatherService = new WeatherAqiService(netFactory);
                BargheManService bargheManService = new BargheManService(netFactory);
                OutageAlertManager alertManager = new OutageAlertManager(timeIrService, bargheManService, settings);

                ClipboardLensService clipboardLens = new ClipboardLensService(netFactory);
                ConnectionPulseService pulseService = new ConnectionPulseService(netFactory);
                KeyboardRescueService kbRescue = new KeyboardRescueService(settings.KeyboardRescueAutoWatch);
                LivePortalManager portalManager = new LivePortalManager();
                LanWormholeWindow activeWormhole = null;

                CalendarPopupWindow popup = new CalendarPopupWindow(timeIrService, netFactory, settings);
                TrayIconManager trayIcon = new TrayIconManager(settings.HijriAdjustment);

                TaskbarClockWatcher watcher = new TaskbarClockWatcher(
                    delegate { return popup.GetScreenBoundsPixels(); },
                    delegate { return popup.IsVisible; });

                bool autoOtpAlreadySentThisSession = false;

                Func<List<string>> getEnabledAssets = delegate
                {
                    List<string> list = new List<string>();
                    string raw = string.IsNullOrWhiteSpace(settings.MarketEnabledAssets) ? "USDT,BTC,GRAM" : settings.MarketEnabledAssets;
                    string[] parts = raw.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < parts.Length; i++)
                    {
                        string sym = parts[i].Trim().ToUpperInvariant();
                        if (!string.IsNullOrEmpty(sym) && !list.Contains(sym)) list.Add(sym);
                    }
                    if (list.Count == 0)
                    {
                        list.Add("USDT");
                        list.Add("BTC");
                        list.Add("GRAM");
                    }
                    return list;
                };

                Func<bool> isOutageImminent = delegate
                {
                    if (!settings.TrayOutageDotEnabled || !settings.ShowBargheMan) return false;
                    BargheManSnapshot bm = bargheManService.Latest;
                    if (bm == null || bm.Outages == null || bm.Outages.Count == 0) return false;
                    DateTime nowIran = timeIrService.GetCurrentIranTime();
                    for (int i = 0; i < bm.Outages.Count; i++)
                    {
                        if (bm.Outages[i].StartDateTimeIran.HasValue)
                        {
                            double mins = (bm.Outages[i].StartDateTimeIran.Value - nowIran).TotalMinutes;
                            if (mins >= -15 && mins <= 120) return true;
                        }
                    }
                    return false;
                };

                Action updateTrayTelemetry = delegate
                {
                    DateTime iranNow = timeIrService.GetCurrentIranTime();
                    CalendarDateInfo todayInfo = CalendarEngine.FromGregorian(iranNow, iranNow, settings.HijriAdjustment);

                    TrayTelemetryState tel = new TrayTelemetryState
                    {
                        TelemetryEnabled = settings.TrayTelemetryEnabled,
                        OutageImminent = isOutageImminent(),
                        KeyboardRescuePending = popup.HasPendingKeyboardRescue,
                        RingColorHex = string.Empty,
                        StatusSummary = string.Empty
                    };

                    string metric = settings.TrayTelemetryMetric ?? "AQI";
                    if (settings.TrayTelemetryEnabled)
                    {
                        if (string.Equals(metric, "AQI", StringComparison.OrdinalIgnoreCase) &&
                            weatherService.Latest != null && weatherService.Latest.HasAqi)
                        {
                            tel.RingColorHex = weatherService.Latest.AqiColorHex;
                            tel.StatusSummary = string.Format("AQI {0} ({1})",
                                CalendarEngine.ToPersianDigits(weatherService.Latest.UsAqi),
                                weatherService.Latest.AqiLabel);
                        }
                        else if (string.Equals(metric, "Pulse", StringComparison.OrdinalIgnoreCase) &&
                                 pulseService.Latest != null && pulseService.Latest.Health != PulseHealth.Unknown)
                        {
                            tel.RingColorHex = pulseService.Latest.StatusColorHex;
                            tel.StatusSummary = pulseService.Latest.StatusLabelFa;
                        }
                    }

                    if (tel.OutageImminent) tel.StatusSummary = "هشدار خاموشی نزدیک!";
                    else if (tel.KeyboardRescuePending) tel.StatusSummary = "متن اصلاح‌شده آماده مشاهده است";

                    trayIcon.UpdateDayIcon(todayInfo, tel);
                };

                Action evaluateClipboardOnUi = delegate
                {
                    try
                    {
                        if (!Clipboard.ContainsText())
                        {
                            popup.ApplyClipboardLensResult(null);
                            return;
                        }
                        string txt = Clipboard.GetText();

                        // 1. Check Keyboard Rescue Auto-Watch first if active!
                        if (settings.KeyboardRescueEnabled && kbRescue.AutoWatchActive)
                        {
                            KeyboardRescueResult kbRes = kbRescue.AnalyzeAndRescue(txt, settings, false);
                            if (kbRes != null && kbRes.Changed)
                            {
                                ClipboardLensResult lensFromKb = new ClipboardLensResult
                                {
                                    Kind = ClipboardLensKind.Date,
                                    SourceRaw = kbRes.OriginalText,
                                    Glyph = "⌨",
                                    BadgeLabel = kbRes.DirectionLabel,
                                    PrimaryText = kbRes.FixedText,
                                    SecondaryText = "متن اشتباه کیبورد شناسایی شد — با یک کلیک کپی کنید",
                                    CopyText = kbRes.FixedText,
                                    AccentHex = "#22D3EE"
                                };
                                popup.ApplyClipboardLensResult(lensFromKb);
                                return;
                            }
                        }

                        // 2. Standard Ambient Clipboard Lens (Currency, Date, Timezone, Unix)
                        if (!settings.ClipboardLensEnabled)
                        {
                            popup.ApplyClipboardLensResult(null);
                            return;
                        }
                        long usdtRate = (usdtService.Latest != null && usdtService.Latest.HasData) ? (long)Math.Round(usdtService.Latest.AverageToman) : 0;
                        DateTime iranNow = timeIrService.GetCurrentIranTime();
                        ClipboardLensResult res = clipboardLens.Analyze(
                            txt, iranNow, settings.HijriAdjustment, usdtRate,
                            settings.ClipboardLensCurrency, settings.ClipboardLensDates);
                        popup.ApplyClipboardLensResult(res);
                    }
                    catch
                    {
                        popup.ApplyClipboardLensResult(null);
                    }
                };

                Action refreshPulseOnly = delegate
                {
                    if (!settings.ShowConnectionPulse) return;
                    Task.Run(async delegate
                    {
                        ConnectionPulseSnapshot snap = await pulseService.ProbeAsync(settings);
                        await app.Dispatcher.InvokeAsync(new Action(delegate
                        {
                            popup.ApplyConnectionPulseSnapshot(snap);
                            updateTrayTelemetry();
                        }));
                    });
                };

                Action refreshMarketOnly = delegate
                {
                    if (!settings.ShowUsdtPrice) return;
                    List<string> syms = getEnabledAssets();
                    Task.Run(async delegate
                    {
                        RouteMode rUsdt = NetworkClientFactory.ParseMode(settings.RouteUsdt, RouteMode.System);
                        MarketBundleSnapshot bundle = await marketService.RefreshAllAsync(syms, rUsdt);
                        await app.Dispatcher.InvokeAsync(new Action(delegate
                        {
                            popup.ApplyMarketBundleSnapshot(bundle);
                        }));
                    });
                };

                Action refreshAll = delegate
                {
                    popup.SetRefreshingAnimation(true);
                    List<string> syms = getEnabledAssets();
                    Task.Run(async delegate
                    {
                        RouteMode rTime = NetworkClientFactory.ParseMode(settings.RouteTimeIr, RouteMode.System);
                        RouteMode rUsdt = NetworkClientFactory.ParseMode(settings.RouteUsdt, RouteMode.System);
                        RouteMode rWeather = NetworkClientFactory.ParseMode(settings.RouteWeather, RouteMode.System);
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.Direct);

                        Task<TimeIrSnapshot> tTime = timeIrService.RefreshAsync(rTime);
                        Task<MarketBundleSnapshot> tMarket = settings.ShowUsdtPrice
                            ? marketService.RefreshAllAsync(syms, rUsdt)
                            : Task.FromResult(marketService.Latest);
                        Task<WeatherAqiSnapshot> tWeather = settings.ShowWeatherAqi
                            ? weatherService.RefreshAsync(settings.WeatherCity, rWeather)
                            : Task.FromResult(weatherService.Latest);
                        Task<BargheManSnapshot> tBm = settings.ShowBargheMan
                            ? bargheManService.RefreshAsync(settings.BargheManBillId, settings.BargheManToken, timeIrService.GetCurrentIranTime().Date, rBm, settings.BargheManCustomFeedUrl)
                            : Task.FromResult(bargheManService.Latest);
                        Task<ConnectionPulseSnapshot> tPulse = settings.ShowConnectionPulse
                            ? pulseService.ProbeAsync(settings)
                            : Task.FromResult(pulseService.Latest);
                        Task tFx = settings.ClipboardLensEnabled
                            ? clipboardLens.RefreshCrossRatesAsync(rUsdt)
                            : Task.FromResult(0);

                        await Task.WhenAll(tTime, tMarket, tWeather, tBm, tPulse, tFx);

                        bool needAutoOtp = (tBm.Result != null && tBm.Result.State == BargheManState.AuthError &&
                                            settings.BargheManAutoOtp && !string.IsNullOrEmpty(settings.BargheManMobile) &&
                                            !autoOtpAlreadySentThisSession);
                        OtpResult autoOtpRes = null;
                        if (needAutoOtp)
                        {
                            autoOtpAlreadySentThisSession = true;
                            autoOtpRes = await bargheManService.SendOtpAsync(settings.BargheManMobile, rBm);
                        }

                        await app.Dispatcher.InvokeAsync(new Action(delegate
                        {
                            popup.ApplyTimeIrSnapshot(tTime.Result);
                            popup.ApplyMarketBundleSnapshot(tMarket.Result);
                            popup.ApplyWeatherSnapshot(tWeather.Result);
                            popup.ApplyBargheManSnapshot(tBm.Result);
                            popup.ApplyConnectionPulseSnapshot(tPulse.Result);
                            popup.SetRefreshingAnimation(false);
                            popup.ShowRefreshReport(tTime.Result, usdtService.Latest, tWeather.Result, tBm.Result);
                            updateTrayTelemetry();
                            alertManager.CheckUpcomingOutages();

                            if (autoOtpRes != null && autoOtpRes.Success)
                            {
                                popup.ShowOtpFeedback("توکن منقضی شد؛ کد پیامکی به‌صورت خودکار ارسال گردید.", true, string.Empty);
                            }
                        }));
                    });
                };

                // Global Keyboard Rescue Hotkey handler (100% async non-blocking — zero UI freeze!)
                kbRescue.HotkeyPressed += async delegate
                {
                    if (!settings.KeyboardRescueEnabled) return;
                    KeyboardRescueResult fixedRes = await kbRescue.RescueActiveSelectionAsync(settings, app.Dispatcher);
                    if (fixedRes != null && fixedRes.Changed)
                    {
                        try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
                        if (fixedRes.ShouldShowInAppCard)
                        {
                            popup.ShowKeyboardRescueResult(fixedRes);
                            updateTrayTelemetry();
                            if (settings.KeyboardRescueShowToast && !popup.IsVisible)
                            {
                                KeyboardRescueToastWindow.ShowForResult(fixedRes, settings.FontFamilyName, delegate
                                {
                                    popup.ShowNearClock(watcher.GetPrimaryClockRect());
                                    popup.HighlightKeyboardRescueCard();
                                    updateTrayTelemetry();
                                });
                            }
                        }
                    }
                };

                // Register global hotkeys immediately on dedicated hidden message windows (zero popup interference!)
                kbRescue.AttachAndRegisterHotkey(popup, settings);
                portalManager.RegisterHotkey(settings);

                Action startPortalCapture = delegate
                {
                    if (!settings.PortalEnabled) return;
                    if (popup.IsVisible && !popup.IsSettingsOpen) popup.HideSmoothly();
                    portalManager.StartRegionSelection(settings.FontFamilyName);
                };

                Action<string[]> openWormhole = delegate (string[] initialFiles)
                {
                    if (!settings.WormholeEnabled) return;
                    if (activeWormhole != null && activeWormhole.IsVisible)
                    {
                        activeWormhole.AddFiles(initialFiles);
                        activeWormhole.Activate();
                        return;
                    }
                    activeWormhole = new LanWormholeWindow(initialFiles, settings);
                    activeWormhole.Closed += delegate { activeWormhole = null; };
                    activeWormhole.Show();
                    activeWormhole.Activate();
                };

                portalManager.HotkeyPressed += startPortalCapture;
                portalManager.ActiveCountChanged += delegate (int cnt)
                {
                    popup.SetActivePortalsCount(cnt);
                    trayIcon.SetActivePortalsCount(cnt);
                };
                popup.PortalCaptureRequested += startPortalCapture;
                popup.PortalCloseAllRequested += delegate { portalManager.CloseAll(); };
                popup.WormholeRequested += openWormhole;
                trayIcon.PortalCaptureRequested += startPortalCapture;
                trayIcon.PortalCloseAllRequested += delegate { portalManager.CloseAll(); };
                trayIcon.WormholeRequested += delegate { openWormhole(null); };

                popup.SetKeyboardRescueState(kbRescue.AutoWatchActive, settings.KeyboardRescueHotkey);
                popup.KeyboardRescueToggled += delegate
                {
                    kbRescue.AutoWatchActive = !kbRescue.AutoWatchActive;
                    settings.KeyboardRescueAutoWatch = kbRescue.AutoWatchActive;
                    settings.Save();
                    popup.SetKeyboardRescueState(kbRescue.AutoWatchActive, settings.KeyboardRescueHotkey);
                    evaluateClipboardOnUi();
                };

                popup.BargheManDiagnosticsRequested += delegate (string billId, string rawTok)
                {
                    Task.Run(async delegate
                    {
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.Direct);
                        string report = await bargheManService.RunDiagnosticsAsync(billId, rawTok, timeIrService.GetCurrentIranTime().Date, rBm);
                        await app.Dispatcher.InvokeAsync(new Action(delegate
                        {
                            popup.ShowOtpFeedback(report, report.IndexOf("معتبر") >= 0 || report.IndexOf("متصل") >= 0, string.Empty);
                        }));
                    });
                };

                popup.BargheManSmartConnectRequested += delegate (string curBill, string curTok, string clipText)
                {
                    Task.Run(async delegate
                    {
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.Direct);
                        SmartConnectPreview preview = await bargheManService.RunSmartAutoConnectAsync(
                            curBill, curTok, clipText, timeIrService.GetCurrentIranTime().Date, rBm);
                        await app.Dispatcher.InvokeAsync(new Action(delegate
                        {
                            popup.ApplyBargheManSmartPreview(preview);
                        }));
                    });
                };

                popup.BargheManQuickConfirmRequested += delegate (string confirmedBillId, string confirmedToken, BargheManSnapshot verifiedSnap)
                {
                    settings.BargheManBillId = (confirmedBillId ?? string.Empty).Trim();
                    settings.BargheManToken = BargheManService.ExtractSmartToken(confirmedToken);
                    settings.ShowBargheMan = true;
                    settings.Save();
                    autoOtpAlreadySentThisSession = false;
                    popup.ApplySettings(settings);
                    if (verifiedSnap != null)
                    {
                        popup.ApplyBargheManSnapshot(verifiedSnap);
                        updateTrayTelemetry();
                        alertManager.CheckUpcomingOutages();
                    }
                    else
                    {
                        refreshAll();
                    }
                };

                popup.BargheManRetryRequested += delegate
                {
                    Task.Run(async delegate
                    {
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.Direct);
                        BargheManSnapshot bmSnap = await bargheManService.RefreshAsync(
                            settings.BargheManBillId, settings.BargheManToken, timeIrService.GetCurrentIranTime().Date, rBm, settings.BargheManCustomFeedUrl);
                        await app.Dispatcher.InvokeAsync(new Action(delegate
                        {
                            popup.ApplyBargheManSnapshot(bmSnap);
                            updateTrayTelemetry();
                            alertManager.CheckUpcomingOutages();
                        }));
                    });
                };

                updateTrayTelemetry();

                watcher.HoverEnterClock += delegate (TaskbarClockWatcher.RECT clockRect)
                {
                    if (popup.HasPendingKeyboardRescue) popup.HighlightKeyboardRescueCard();
                    else evaluateClipboardOnUi();
                    updateTrayTelemetry();
                    popup.ShowNearClock(clockRect);
                };

                watcher.HoverLeaveAll += delegate { if (!popup.IsSettingsOpen) popup.HideSmoothly(); };

                trayIcon.TogglePopupRequested += delegate
                {
                    if (popup.IsVisible && !popup.IsSettingsOpen)
                    {
                        popup.HideSmoothly();
                    }
                    else
                    {
                        if (popup.HasPendingKeyboardRescue) popup.HighlightKeyboardRescueCard();
                        else evaluateClipboardOnUi();
                        updateTrayTelemetry();
                        popup.ShowNearClock(watcher.GetPrimaryClockRect());
                    }
                };

                popup.ClipboardLensDismissed += delegate (string raw)
                {
                    clipboardLens.DismissCurrent(raw);
                    kbRescue.DismissRaw(raw);
                    popup.ClearPendingKeyboardRescue();
                    popup.ApplyClipboardLensResult(null);
                    updateTrayTelemetry();
                };

                popup.PulseRefreshRequested += refreshPulseOnly;

                trayIcon.OpenSettingsRequested += delegate { popup.OpenSettingsView(watcher.GetPrimaryClockRect(), 0); };
                trayIcon.RefreshRequested += refreshAll;
                popup.ManualRefreshRequested += refreshAll;

                popup.SendOtpRequested += delegate (string mobile)
                {
                    Task.Run(async delegate
                    {
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.Direct);
                        OtpResult res = await bargheManService.SendOtpAsync(mobile, rBm);
                        await app.Dispatcher.InvokeAsync(new Action(delegate { popup.ShowOtpFeedback(res.Message, res.Success, string.Empty); }));
                    });
                };

                popup.VerifyOtpRequested += delegate (string mobile, string code)
                {
                    Task.Run(async delegate
                    {
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.Direct);
                        OtpResult res = await bargheManService.VerifyOtpAsync(mobile, code, rBm);
                        await app.Dispatcher.InvokeAsync(new Action(delegate
                        {
                            if (res.Success) autoOtpAlreadySentThisSession = false;
                            popup.ShowOtpFeedback(res.Message, res.Success, res.Token);
                        }));
                    });
                };

                popup.TestAlertRequested += delegate
                {
                    alertManager.UpdateSettings(settings);
                    alertManager.TriggerTestAlert();
                };

                popup.TestHibernateRequested += delegate
                {
                    alertManager.UpdateSettings(settings);
                    alertManager.TriggerTestHibernatePreview();
                };

                DispatcherTimer pulseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(15, settings.PulseIntervalSeconds)) };
                pulseTimer.Tick += delegate { refreshPulseOnly(); };
                pulseTimer.Start();

                Action<DispatcherTimer, int> configureMinuteTimer = delegate (DispatcherTimer t, int mins)
                {
                    if (mins <= 0) { t.Stop(); return; }
                    t.Interval = TimeSpan.FromMinutes(mins);
                    if (!t.IsEnabled) t.Start();
                };

                Action syncMarketLiveStream = delegate
                {
                    if (popup.IsVisible && !popup.IsSettingsOpen && settings.ShowUsdtPrice && settings.MarketLiveTickSeconds > 0)
                    {
                        RouteMode rMkt = NetworkClientFactory.ParseMode(settings.RouteUsdt, RouteMode.System);
                        marketService.StartOrUpdateLiveStream(popup.ActiveMarketSymbol, settings.MarketLiveTickSeconds, rMkt, delegate (MarketAssetSnapshot liveSnap)
                        {
                            app.Dispatcher.InvokeAsync(new Action(delegate { popup.ApplyLiveMarketTick(liveSnap); }));
                        });
                    }
                    else
                    {
                        marketService.StopLiveStream();
                    }
                };

                popup.ActiveMarketSymbolChanged += delegate { syncMarketLiveStream(); };
                popup.IsVisibleChanged += delegate { syncMarketLiveStream(); };

                DispatcherTimer marketTimer = new DispatcherTimer();
                marketTimer.Tick += delegate { refreshMarketOnly(); };
                configureMinuteTimer(marketTimer, settings.RefreshIntervalMarketMinutes);

                DispatcherTimer weatherTimer = new DispatcherTimer();
                weatherTimer.Tick += delegate
                {
                    if (!settings.ShowWeatherAqi) return;
                    Task.Run(async delegate
                    {
                        RouteMode rW = NetworkClientFactory.ParseMode(settings.RouteWeather, RouteMode.System);
                        WeatherAqiSnapshot wSnap = await weatherService.RefreshAsync(settings.WeatherCity, rW);
                        await app.Dispatcher.InvokeAsync(new Action(delegate { popup.ApplyWeatherSnapshot(wSnap); updateTrayTelemetry(); }));
                    });
                };
                configureMinuteTimer(weatherTimer, settings.RefreshIntervalWeatherMinutes);

                DispatcherTimer bmTimer = new DispatcherTimer();
                bmTimer.Tick += delegate
                {
                    if (!settings.ShowBargheMan) return;
                    Task.Run(async delegate
                    {
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.Direct);
                        BargheManSnapshot bmSnap = await bargheManService.RefreshAsync(settings.BargheManBillId, settings.BargheManToken, timeIrService.GetCurrentIranTime().Date, rBm, settings.BargheManCustomFeedUrl);
                        await app.Dispatcher.InvokeAsync(new Action(delegate { popup.ApplyBargheManSnapshot(bmSnap); updateTrayTelemetry(); alertManager.CheckUpcomingOutages(); }));
                    });
                };
                configureMinuteTimer(bmTimer, settings.RefreshIntervalBargheManMinutes);

                DispatcherTimer timeIrTimer = new DispatcherTimer();
                timeIrTimer.Tick += delegate
                {
                    Task.Run(async delegate
                    {
                        RouteMode rT = NetworkClientFactory.ParseMode(settings.RouteTimeIr, RouteMode.System);
                        TimeIrSnapshot tSnap = await timeIrService.RefreshAsync(rT);
                        await app.Dispatcher.InvokeAsync(new Action(delegate { popup.ApplyTimeIrSnapshot(tSnap); }));
                    });
                };
                configureMinuteTimer(timeIrTimer, settings.RefreshIntervalTimeIrMinutes);

                popup.SettingsSaved += delegate (AppSettings updated)
                {
                    settings = updated;
                    netFactory.UpdateSettings(settings);
                    autoOtpAlreadySentThisSession = false;
                    alertManager.UpdateSettings(settings);
                    kbRescue.AutoWatchActive = settings.KeyboardRescueAutoWatch;
                    kbRescue.AttachAndRegisterHotkey(popup, settings);
                    portalManager.RegisterHotkey(settings);
                    popup.SetKeyboardRescueState(kbRescue.AutoWatchActive, settings.KeyboardRescueHotkey);
                    pulseTimer.Interval = TimeSpan.FromSeconds(Math.Max(15, settings.PulseIntervalSeconds));
                    configureMinuteTimer(marketTimer, settings.RefreshIntervalMarketMinutes);
                    configureMinuteTimer(weatherTimer, settings.RefreshIntervalWeatherMinutes);
                    configureMinuteTimer(bmTimer, settings.RefreshIntervalBargheManMinutes);
                    configureMinuteTimer(timeIrTimer, settings.RefreshIntervalTimeIrMinutes);
                    syncMarketLiveStream();
                    updateTrayTelemetry();
                    refreshAll();
                };

                trayIcon.HijriAdjustmentChanged += delegate (int newOffset)
                {
                    settings.HijriAdjustment = newOffset;
                    settings.Save();
                    popup.ApplySettings(settings);
                    updateTrayTelemetry();
                };

                trayIcon.ExitRequested += delegate
                {
                    marketService.Dispose();
                    if (activeWormhole != null) { try { activeWormhole.Close(); } catch { } }
                    portalManager.Dispose();
                    kbRescue.Dispose();
                    alertManager.Dispose();
                    watcher.Dispose();
                    trayIcon.Dispose();
                    popup.Close();
                    app.Shutdown();
                };



                DateTime lastDay = timeIrService.GetCurrentIranTime().Date;
                DispatcherTimer minuteTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
                minuteTimer.Tick += delegate
                {
                    updateTrayTelemetry();
                    DateTime currentDay = timeIrService.GetCurrentIranTime().Date;
                    if (currentDay != lastDay)
                    {
                        lastDay = currentDay;
                        refreshAll();
                    }
                };
                minuteTimer.Start();

                watcher.Start();
                alertManager.Start();
                refreshAll();

                app.Run();
            }
            finally
            {
                if (_singleInstanceMutex != null)
                {
                    _singleInstanceMutex.ReleaseMutex();
                    _singleInstanceMutex.Dispose();
                }
            }
        }
    }
}
