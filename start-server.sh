#!/usr/bin/env bash
# اجرای سرورِ API روی پورت ۵۲۱۱ (پایگاه‌دادهٔ SQLite داخلِ workspace می‌ماند)
set -euo pipefail

ROOT=${HOME:-/home/user}
CACHE="$ROOT/.cache"
BUILD_DIR="$CACHE/build"

export PATH="$PATH:$CACHE/dotnet"
export NUGET_PACKAGES="$CACHE/nuget"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export ASPNETCORE_ENVIRONMENT=Development
export ARIA_SANDBOX=true
export ARIA_BUILD_DIR="$BUILD_DIR/"

# ---------- پایگاه‌داده: همیشه همان فایلِ مخزن ----------
# استنتاجِ خودکارِ مسیر به پوشهٔ بیلد وابسته است؛ اگر خروجیِ بیلد جابه‌جا شود
# (مثلِ همین اسکریپت که آن را به ~/.cache می‌بَرد) یک فایلِ تازه ساخته می‌شد و
# شناسهٔ کاربرهایِ قبلی از بین می‌رفت → «کاربر پیدا نشد». اینجا مسیر صریح است.
export ARIA_DB_PATH="${ARIA_DB_PATH:-$ROOT/Aria/Server/Northwind.Api/data/northwind-api.db}"
mkdir -p "$(dirname "$ARIA_DB_PATH")"

# ---------- ۱. SDK ----------
if ! command -v dotnet >/dev/null 2>&1 || [ -z "$(dotnet --list-sdks 2>/dev/null)" ]; then
  echo "▸ نصبِ SDK…"
  mkdir -p "$CACHE/dotnet" "$CACHE/nuget" "$BUILD_DIR"
  curl -sSL -o /tmp/dotnet-sdk.tar.gz \
    https://builds.dotnet.microsoft.com/dotnet/Sdk/9.0.320/dotnet-sdk-9.0.320-linux-x64.tar.gz
  tar -xzf /tmp/dotnet-sdk.tar.gz -C "$CACHE/dotnet"
  chmod +x "$CACHE/dotnet/dotnet"
fi
echo "▸ dotnet $(dotnet --version)"

# ---------- ۲. بیلد و اجرا ----------
cd "$ROOT/Aria"
echo "▸ بیلدِ سرور…"
dotnet build Server/Northwind.Api --nologo -v q

echo "▸ اجرا روی http://0.0.0.0:5211"
exec dotnet run --no-build --no-launch-profile --project Server/Northwind.Api \
  --urls http://0.0.0.0:5211
