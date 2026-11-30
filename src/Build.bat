@echo off
chcp 65001 >nul
setlocal

echo ==================================================
echo   Building TimeHover v1.0.0 (Windows 10 / 11)
echo ==================================================

set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FW%\csc.exe" set "FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"

if not exist "%FW%\csc.exe" (
    echo [ERROR] .NET Framework 4.x compiler ^(csc.exe^) not found.
    pause
    exit /b 1
)

taskkill /F /IM TimeHover.exe >nul 2>&1

"%FW%\csc.exe" /nologo /target:winexe /optimize+ /utf8output ^
    /win32icon:"%~dp0TimeHover.ico" ^
    /win32manifest:"%~dp0app.manifest" ^
    /resource:"%~dp0creator.jpg",TimeHover.creator.jpg ^
    /out:"%~dp0TimeHover.exe" ^
    /r:"%FW%\WPF\PresentationCore.dll" ^
    /r:"%FW%\WPF\PresentationFramework.dll" ^
    /r:"%FW%\WPF\WindowsBase.dll" ^
    /r:"%FW%\System.Xaml.dll" ^
    /r:"%FW%\System.Net.Http.dll" ^
    /r:"%FW%\System.Drawing.dll" ^
    /r:"%FW%\System.Windows.Forms.dll" ^
    /r:"%FW%\System.Security.dll" ^
    "%~dp0AssemblyInfo.cs" ^
    "%~dp0Program.cs" ^
    "%~dp0AppSettings.cs" ^
    "%~dp0NetworkClientFactory.cs" ^
    "%~dp0ThemePalette.cs" ^
    "%~dp0CalendarEngine.cs" ^
    "%~dp0TimeIrService.cs" ^
    "%~dp0UsdtPriceService.cs" ^
    "%~dp0WeatherAqiService.cs" ^
    "%~dp0HolidayPlannerService.cs" ^
    "%~dp0BargheManService.cs" ^
    "%~dp0OutageAlertManager.cs" ^
    "%~dp0AboutCreatorBuilder.cs" ^
    "%~dp0TaskbarClockWatcher.cs" ^
    "%~dp0WindowBlurHelper.cs" ^
    "%~dp0CalendarPopupWindow.cs" ^
    "%~dp0TrayIconManager.cs"

if errorlevel 1 (
    echo.
    echo [FAILED] Compilation failed. See errors above.
    pause
    exit /b 1
)

echo.
echo [SUCCESS] Built standalone: %~dp0TimeHover.exe
echo Launching TimeHover v1.0.0...
start "" "%~dp0TimeHover.exe"
endlocal
