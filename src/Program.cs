using System;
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
        public static void Main()
        {
            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "Global\\TimeHoverPersianCalendarMutex", out createdNew);
            if (!createdNew) return;

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                AppSettings settings = AppSettings.Load();
                NetworkClientFactory netFactory = new NetworkClientFactory(settings);

                TimeIrService timeIrService = new TimeIrService(netFactory);
                UsdtPriceService usdtService = new UsdtPriceService(netFactory);
                WeatherAqiService weatherService = new WeatherAqiService(netFactory);
                BargheManService bargheManService = new BargheManService(netFactory);
                OutageAlertManager alertManager = new OutageAlertManager(timeIrService, bargheManService, settings);

                CalendarPopupWindow popup = new CalendarPopupWindow(timeIrService, netFactory, settings);
                TrayIconManager trayIcon = new TrayIconManager(settings.HijriAdjustment);

                TaskbarClockWatcher watcher = new TaskbarClockWatcher(
                    delegate { return popup.GetScreenBoundsPixels(); },
                    delegate { return popup.IsVisible; });

                bool autoOtpAlreadySentThisSession = false;

                Action updateTray = delegate
                {
                    DateTime iranNow = timeIrService.GetCurrentIranTime();
                    CalendarDateInfo todayInfo = CalendarEngine.FromGregorian(iranNow, iranNow, settings.HijriAdjustment);
                    trayIcon.UpdateDayIcon(todayInfo);
                };
                updateTray();

                Action refreshAll = delegate
                {
                    popup.SetRefreshingAnimation(true);
                    Task.Run(async delegate
                    {
                        RouteMode rTime = NetworkClientFactory.ParseMode(settings.RouteTimeIr, RouteMode.System);
                        RouteMode rUsdt = NetworkClientFactory.ParseMode(settings.RouteUsdt, RouteMode.System);
                        RouteMode rWeather = NetworkClientFactory.ParseMode(settings.RouteWeather, RouteMode.System);
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.System);

                        Task<TimeIrSnapshot> tTime = timeIrService.RefreshAsync(rTime);
                        Task<UsdtPriceSnapshot> tUsdt = settings.ShowUsdtPrice
                            ? usdtService.RefreshAsync(rUsdt)
                            : Task.FromResult(usdtService.Latest);
                        Task<WeatherAqiSnapshot> tWeather = settings.ShowWeatherAqi
                            ? weatherService.RefreshAsync(settings.WeatherCity, rWeather)
                            : Task.FromResult(weatherService.Latest);
                        Task<BargheManSnapshot> tBm = settings.ShowBargheMan
                            ? bargheManService.RefreshAsync(settings.BargheManBillId, settings.BargheManToken, timeIrService.GetCurrentIranTime().Date, rBm)
                            : Task.FromResult(bargheManService.Latest);

                        await Task.WhenAll(tTime, tUsdt, tWeather, tBm);

                        bool needAutoOtp = (tBm.Result != null && tBm.Result.State == BargheManState.AuthError &&
                                            settings.BargheManAutoOtp && !string.IsNullOrEmpty(settings.BargheManMobile) &&
                                            !autoOtpAlreadySentThisSession);
                        OtpResult autoOtpRes = null;
                        if (needAutoOtp)
                        {
                            autoOtpAlreadySentThisSession = true;
                            autoOtpRes = await bargheManService.SendOtpAsync(settings.BargheManMobile, rBm);
                        }

                        app.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            popup.ApplyTimeIrSnapshot(tTime.Result);
                            popup.ApplyUsdtSnapshot(tUsdt.Result);
                            popup.ApplyWeatherSnapshot(tWeather.Result);
                            popup.ApplyBargheManSnapshot(tBm.Result);
                            popup.SetRefreshingAnimation(false);
                            popup.ShowRefreshReport(tTime.Result, tUsdt.Result, tWeather.Result, tBm.Result);
                            updateTray();
                            alertManager.CheckUpcomingOutages();

                            if (autoOtpRes != null && autoOtpRes.Success)
                            {
                                popup.ShowOtpFeedback("توکن منقضی شد؛ کد پیامکی به‌صورت خودکار ارسال گردید.", true, string.Empty);
                            }
                        }));
                    });
                };

                Action refreshUsdtOnly = delegate
                {
                    if (!settings.ShowUsdtPrice) return;
                    Task.Run(async delegate
                    {
                        RouteMode rUsdt = NetworkClientFactory.ParseMode(settings.RouteUsdt, RouteMode.System);
                        UsdtPriceSnapshot snapshot = await usdtService.RefreshAsync(rUsdt);
                        app.Dispatcher.BeginInvoke(new Action(delegate { popup.ApplyUsdtSnapshot(snapshot); }));
                    });
                };

                watcher.HoverEnterClock += delegate (TaskbarClockWatcher.RECT clockRect) { popup.ShowNearClock(clockRect); };
                watcher.HoverLeaveAll += delegate { if (!popup.IsSettingsOpen) popup.HideSmoothly(); };

                trayIcon.TogglePopupRequested += delegate
                {
                    if (popup.IsVisible && !popup.IsSettingsOpen) popup.HideSmoothly();
                    else popup.ShowNearClock(watcher.GetPrimaryClockRect());
                };

                trayIcon.OpenSettingsRequested += delegate { popup.OpenSettingsView(watcher.GetPrimaryClockRect(), 0); };
                trayIcon.RefreshRequested += refreshAll;
                popup.ManualRefreshRequested += refreshAll;

                popup.SendOtpRequested += delegate (string mobile)
                {
                    Task.Run(async delegate
                    {
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.System);
                        OtpResult res = await bargheManService.SendOtpAsync(mobile, rBm);
                        app.Dispatcher.BeginInvoke(new Action(delegate { popup.ShowOtpFeedback(res.Message, res.Success, string.Empty); }));
                    });
                };

                popup.VerifyOtpRequested += delegate (string mobile, string code)
                {
                    Task.Run(async delegate
                    {
                        RouteMode rBm = NetworkClientFactory.ParseMode(settings.RouteBargheMan, RouteMode.System);
                        OtpResult res = await bargheManService.VerifyOtpAsync(mobile, code, rBm);
                        app.Dispatcher.BeginInvoke(new Action(delegate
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

                popup.SettingsSaved += delegate (AppSettings updated)
                {
                    settings = updated;
                    netFactory.UpdateSettings(settings);
                    autoOtpAlreadySentThisSession = false;
                    alertManager.UpdateSettings(settings);
                    updateTray();
                    refreshAll();
                };

                trayIcon.HijriAdjustmentChanged += delegate (int newOffset)
                {
                    settings.HijriAdjustment = newOffset;
                    settings.Save();
                    popup.ApplySettings(settings);
                    updateTray();
                };

                trayIcon.ExitRequested += delegate
                {
                    alertManager.Dispose();
                    watcher.Dispose();
                    trayIcon.Dispose();
                    popup.Close();
                    app.Shutdown();
                };

                DispatcherTimer usdtTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
                usdtTimer.Tick += delegate { refreshUsdtOnly(); };
                usdtTimer.Start();

                DispatcherTimer syncTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
                syncTimer.Tick += delegate { refreshAll(); };
                syncTimer.Start();

                DateTime lastDay = timeIrService.GetCurrentIranTime().Date;
                DispatcherTimer dayRolloverTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
                dayRolloverTimer.Tick += delegate
                {
                    DateTime currentDay = timeIrService.GetCurrentIranTime().Date;
                    if (currentDay != lastDay)
                    {
                        lastDay = currentDay;
                        updateTray();
                        refreshAll();
                    }
                };
                dayRolloverTimer.Start();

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
