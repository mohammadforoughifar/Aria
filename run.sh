#!/usr/bin/env bash
# ─────────────────────────────────────────────────────────────────────────────
#  اجرایِ آریا با یک دستور (لینوکس / مک)
#
#  چه کاری می‌کند؟
#    ۱) کلاینت را می‌سازد
#    ۲) API را روی http://localhost:5182 بالا می‌آورد و همان API سایت را هم سرو
#       می‌کند (یک پورت، یک پروسه، بدونِ CORS)
#    ۳) آدرس را چاپ می‌کند (و اگر ممکن باشد مرورگر را باز می‌کند)
#
#  پایگاه‌داده: اگر SQL Server روشن باشد از آن استفاده می‌شود؛ وگرنه برنامه رویِ
#  پایگاه‌دادهٔ نمایشیِ درون‌حافظه بالا می‌آید تا اجرا نشکند.
#  برایِ دادهٔ ماندگار: docker compose up -d
# ─────────────────────────────────────────────────────────────────────────────
set -euo pipefail
cd "$(dirname "$0")"

PORT=${PORT:-5182}
CONFIG=${CONFIG:-Debug}

if ! command -v dotnet >/dev/null 2>&1; then
  echo "✗ dotnet پیدا نشد. .NET 9 SDK را نصب کنید: https://dot.net" >&2
  exit 1
fi

echo "▸ ساختِ کلاینت…"
dotnet build Client/Northwind.Client -c "$CONFIG" --nologo -v q

echo "▸ اجرا روی http://localhost:$PORT  (برایِ توقف Ctrl+C)"
export ASPNETCORE_ENVIRONMENT=${ASPNETCORE_ENVIRONMENT:-Development}
# پیش‌نمایش توسعه: دادهٔ نمایشی صریحاً روشن (پیش‌فرض امن appsettings خاموش است)
export Database__SeedDemoData=true

# بازکردنِ مرورگر اگر ابزارش هست (در سرورِ بی‌رابط بی‌صدا رد می‌شود)
( sleep 4
  if command -v xdg-open >/dev/null 2>&1; then xdg-open "http://localhost:$PORT" >/dev/null 2>&1 || true
  elif command -v open >/dev/null 2>&1; then open "http://localhost:$PORT" >/dev/null 2>&1 || true
  fi ) &

exec dotnet run --project Server/Northwind.Api --no-build --urls "http://0.0.0.0:$PORT"
