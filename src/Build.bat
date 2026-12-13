@echo off
setlocal EnableExtensions EnableDelayedExpansion

:: Safe VT100 ANSI colors for Windows 10/11 Command Prompt & Windows Terminal
set "ESC="
for /f "delims=" %%A in ('echo prompt $E^| cmd') do set "ESC=%%A"
set "C_RST=%ESC%[0m"
set "C_BLD=%ESC%[1m"
set "C_DIM=%ESC%[90m"
set "C_CYN=%ESC%[96m"
set "C_GRN=%ESC%[92m"
set "C_YLW=%ESC%[93m"
set "C_RED=%ESC%[91m"
set "C_WHT=%ESC%[97m"

set "APP_VER=2.0.0"
if exist "%~dp0..\VERSION" (
    set /p APP_VER=<"%~dp0..\VERSION"
)

title TimeHover v%APP_VER% - Native Zero-Dependency Builder
cls

echo.
echo %C_GRN%  +==============================================================+%C_RST%
echo %C_GRN%  ^|%C_RST%  %C_BLD%%C_WHT%TimeHover v%APP_VER%%C_RST%  %C_DIM%^|%C_RST%  %C_CYN%Native WPF .NET 4.8 Zero-Dep Builder%C_RST%    %C_GRN%^|%C_RST%
echo %C_GRN%  +==============================================================+%C_RST%
echo.

:: [1/5] Compiler Discovery
echo %C_CYN%[1/5]%C_RST% %C_BLD%Discovering .NET Framework 4.x Compiler...%C_RST%
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "ARCH=x64"
if not exist "%FW%\csc.exe" (
    set "FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
    set "ARCH=x86"
)
if not exist "%FW%\csc.exe" (
    echo.
    echo %C_RED%  [ERROR] .NET Framework 4.x compiler ^(csc.exe^) was not found.%C_RST%
    echo %C_YLW%  Hint: Enable .NET Framework 4.8 in Windows Features.%C_RST%
    echo.
    pause
    exit /b 1
)
echo %C_DIM%      [OK] Compiler :%C_RST% %FW%\csc.exe %C_GRN%^(%ARCH%^)%C_RST%
echo %C_DIM%      [OK] CPU Cores:%C_RST% %NUMBER_OF_PROCESSORS%  %C_DIM%^|  OS:%C_RST% %OS%

:: [2/5] Assets & Running-Instance Guard
echo %C_CYN%[2/5]%C_RST% %C_BLD%Checking assets ^& stopping running instance...%C_RST%
set "MISSING_ASSET=0"
for %%F in (TimeHover.ico app.manifest creator.jpg) do (
    if not exist "%~dp0%%F" (
        echo %C_RED%      [X] Missing required asset: src\%%F%C_RST%
        set "MISSING_ASSET=1"
    )
)
if "!MISSING_ASSET!"=="1" (
    echo %C_RED%  [ABORTED] Required build assets are missing.%C_RST%
    pause
    exit /b 1
)

tasklist /FI "IMAGENAME eq TimeHover.exe" 2>nul | find /I "TimeHover.exe" >nul
if not errorlevel 1 (
    echo %C_YLW%      [..] Closing running TimeHover.exe...%C_RST%
    taskkill /F /IM TimeHover.exe >nul 2>&1
    timeout /t 1 /nobreak >nul
)

if exist "%~dp0TimeHover.exe" (
    del /F /Q "%~dp0TimeHover.exe" >nul 2>&1
    if exist "%~dp0TimeHover.exe" (
        echo %C_YLW%      [..] Waiting for file lock release...%C_RST%
        timeout /t 2 /nobreak >nul
        del /F /Q "%~dp0TimeHover.exe" >nul 2>&1
    )
)
echo %C_DIM%      [OK] Assets verified ^& output path unlocked.%C_RST%

:: [3/5] Optional Repository Integrity Audit
echo %C_CYN%[3/5]%C_RST% %C_BLD%Running Repository Integrity Audit...%C_RST%
where python >nul 2>&1
if not errorlevel 1 (
    if exist "%~dp0..\scripts\sync_repo.py" (
        python "%~dp0..\scripts\sync_repo.py" --check >"%TEMP%\th_audit.log" 2>&1
        if errorlevel 1 (
            echo %C_YLW%      [!] Integrity note ^(continuing build^):%C_RST%
            type "%TEMP%\th_audit.log"
        ) else (
            echo %C_GRN%      [OK] 7-Layer Integrity Audit PASSED ^(Version + C#5 + CI synced^)%C_RST%
        )
        del /F /Q "%TEMP%\th_audit.log" >nul 2>&1
    ) else (
        echo %C_DIM%      [--] Skipped ^(standalone src folder^)%C_RST%
    )
) else (
    echo %C_DIM%      [--] Skipped ^(Python not installed - optional^)%C_RST%
)

:: [4/5] Compiling Native Standalone TimeHover.exe
echo %C_CYN%[4/5]%C_RST% %C_BLD%Compiling 25 C# modules into standalone TimeHover.exe...%C_RST%
set "BUILD_LOG=%TEMP%\timehover_csc.log"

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
    "%~dp0AppVersion.cs" ^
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
    "%~dp0ClipboardLensService.cs" ^
    "%~dp0ConnectionPulseService.cs" ^
    "%~dp0LivePortalService.cs" ^
    "%~dp0LanWormholeService.cs" ^
    "%~dp0KeyboardRescueService.cs" ^
    "%~dp0MarketAssetsService.cs" ^
    "%~dp0AboutCreatorBuilder.cs" ^
    "%~dp0TaskbarClockWatcher.cs" ^
    "%~dp0WindowBlurHelper.cs" ^
    "%~dp0CalendarPopupWindow.cs" ^
    "%~dp0TrayIconManager.cs" ^
    "%~dp0PhoneRemoteMirrorEngine.cs" >"%BUILD_LOG%" 2>&1

set "CSC_ERR=%ERRORLEVEL%"

if not "%CSC_ERR%"=="0" (
    echo.
    echo %C_RED%  +==============================================================+%C_RST%
    echo %C_RED%  ^|  [FAILED] Compilation failed with exit code %CSC_ERR%                ^|%C_RST%
    echo %C_RED%  +==============================================================+%C_RST%
    echo.
    type "%BUILD_LOG%"
    del /F /Q "%BUILD_LOG%" >nul 2>&1
    echo.
    pause
    exit /b %CSC_ERR%
)

findstr /I "warning" "%BUILD_LOG%" >nul 2>&1
if not errorlevel 1 (
    echo %C_YLW%      [!] Compiled with warnings:%C_RST%
    type "%BUILD_LOG%"
) else (
    echo %C_GRN%      [OK] Zero errors, zero warnings!%C_RST%
)
del /F /Q "%BUILD_LOG%" >nul 2>&1

:: [5/5] Binary Telemetry, SHA-256 Hash & Launch
echo %C_CYN%[5/5]%C_RST% %C_BLD%Binary Telemetry ^& Launch...%C_RST%
set "EXE_BYTES=0"
for %%I in ("%~dp0TimeHover.exe") do set "EXE_BYTES=%%~zI"
set /a "EXE_KB=!EXE_BYTES! / 1024"

set "EXE_HASH=unavailable"
for /f "skip=1 tokens=1" %%H in ('certutil -hashfile "%~dp0TimeHover.exe" SHA256 2^>nul') do (
    if "!EXE_HASH!"=="unavailable" set "EXE_HASH=%%H"
)

echo.
echo %C_GRN%  +--------------------------------------------------------------+%C_RST%
echo %C_GRN%  ^|%C_RST%  %C_GRN%%C_BLD%[SUCCESS] TimeHover v%APP_VER% Built Ready for Launch%C_RST%           %C_GRN%^|%C_RST%
echo %C_GRN%  +--------------------------------------------------------------+%C_RST%
echo %C_GRN%  ^|%C_RST%  %C_DIM%Output :%C_RST% src\TimeHover.exe
echo %C_GRN%  ^|%C_RST%  %C_DIM%Size   :%C_RST% %C_WHT%~%EXE_KB% KB%C_RST% %C_DIM%^(%EXE_BYTES% bytes - Portable Single-File^)%C_RST%
echo %C_GRN%  ^|%C_RST%  %C_DIM%SHA256 :%C_RST% %C_CYN%!EXE_HASH!%C_RST%
echo %C_GRN%  +--------------------------------------------------------------+%C_RST%
echo.
echo %C_GRN%  ^>^> Launching TimeHover v%APP_VER%...%C_RST%
start "" "%~dp0TimeHover.exe"
timeout /t 4 /nobreak >nul
endlocal
