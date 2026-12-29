#!/usr/bin/env bash
# ─────────────────────────────────────────────────────────────────────────────
#  حالتِ توسعه: API و کلاینت در دو پروسه و دو پورت (لینوکس / مک)
#
#    API    : http://localhost:5182   ← داده‌ها و سایت (تک‌مبدأ)
#    کلاینت : http://localhost:5212   ← حالتِ توسعهٔ بلیزر (بارگذاریِ مجدد)
#
#  کلاینت خودش نشانیِ API را پیدا می‌کند (هم‌ریشه، سپس ۵۱۸۲ رویِ همین میزبان)،
#  پس اگر آدرس را از دستگاهِ دیگری در شبکه باز کنید هم کار می‌کند.
# ─────────────────────────────────────────────────────────────────────────────
set -euo pipefail
cd "$(dirname "$0")"

if ! command -v dotnet >/dev/null 2>&1; then
  echo "✗ dotnet پیدا نشد. .NET 9 SDK را نصب کنید: https://dot.net" >&2
  exit 1
fi

export ASPNETCORE_ENVIRONMENT=${ASPNETCORE_ENVIRONMENT:-Development}
# پیش‌نمایش توسعه: دادهٔ نمایشی صریحاً روشن (پیش‌فرض امن appsettings خاموش است)
export Database__SeedDemoData=true

echo "▸ ساخت…"
dotnet build Aria.sln -c Debug --nologo -v q

cleanup() {
  echo
  echo "▸ بستنِ سرورها…"
  kill 0 2>/dev/null || true
}
trap cleanup EXIT INT TERM

echo "▸ API روی http://localhost:5182"
dotnet run --project Server/Northwind.Api --no-build --urls "http://0.0.0.0:5182" &

sleep 6

echo "▸ کلاینت روی http://localhost:5212"
dotnet run --project Client/Northwind.Client --no-build --urls "http://0.0.0.0:5212" &

echo
echo "  هر دو سرور بالا آمدند:"
echo "    سایت (تک‌مبدأ) : http://localhost:5182"
echo "    کلاینتِ توسعه   : http://localhost:5212"
echo "  برایِ توقف: Ctrl+C"
wait
