@echo off
REM ────────────────────────────────────────────────────────────────────────
REM  اجرایِ آریا با یک دستور (ویندوز)
REM
REM  چه کاری می‌کند؟
REM    ۱) کلاینت را می‌سازد
REM    ۲) API را روی http://localhost:5182 بالا می‌آورد و همان API سایت را هم
REM       سرو می‌کند (یک پورت، یک پروسه)
REM    ۳) مرورگر را باز می‌کند
REM
REM  پایگاه‌داده: اگر SQL Server روشن باشد از آن استفاده می‌شود؛ اگر نباشد
REM  برنامه رویِ پایگاه‌دادهٔ نمایشیِ درون‌حافظه بالا می‌آید تا اجرا نشکند.
REM  (دادهٔ نمایشی با بستنِ برنامه پاک می‌شود.)
REM ────────────────────────────────────────────────────────────────────────
chcp 65001 >nul
setlocal
cd /d "%~dp0"
set "PORT=5182"

where dotnet >nul 2>nul
if errorlevel 1 (
  echo.
  echo  ✗ dotnet پیدا نشد. .NET 9 SDK را نصب کنید: https://dot.net
  pause
  exit /b 1
)

echo.
echo  [۱/۲] ساختِ کلاینت…
dotnet build "Client\Northwind.Client" -c Debug --nologo -v q
if errorlevel 1 goto :fail

echo  [۲/۲] اجرا روی http://localhost:%PORT%
echo        (بارِ اول چند ثانیه طول می‌کشد؛ برایِ توقف Ctrl+C)
set "ASPNETCORE_ENVIRONMENT=Development"
set "Database__SeedDemoData=true"
start "" "http://localhost:%PORT%"
dotnet run --project "Server\Northwind.Api" --launch-profile http
goto :eof

:fail
echo.
echo  ✗ ساخت شکست خورد. پیامِ بالا را بخوانید (TROUBLESHOOT-F5.md).
pause
