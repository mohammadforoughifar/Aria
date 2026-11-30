#!/usr/bin/env bash
# ═══════════════════════════════════════════════════════════════════════════
#  دکترِ محیط — چرا F5 سایت را بالا نمی‌آورد؟
#
#  اجرا (از ریشهٔ مخزن):
#      bash tools/check-env.sh
#
#  هر پیش‌نیازی را جدا می‌سنجد و در پایان می‌گوید کدام یکی مشکل است.
#  هیچ‌چیز را تغییر نمی‌دهد، فقط می‌خوانَد و می‌گوید.
# ═══════════════════════════════════════════════════════════════════════════
set -uo pipefail

cd "$(dirname "$0")/.." || exit 1

ok=0; bad=0; warn=0
pass() { printf '  ✔ %s\n' "$1"; ok=$((ok+1)); }
fail() { printf '  ✖ %s\n     → %s\n' "$1" "$2"; bad=$((bad+1)); }
note() { printf '  • %s\n' "$1"; warn=$((warn+1)); }

line() { printf '\n─── %s\n' "$1"; }

# پورتِ باز؟ (بدونِ nc؛ فقط bash)
port_open() {
  ( exec 3<>"/dev/tcp/$1/$2" ) >/dev/null 2>&1 && return 0 || return 1
}

line "۱) .NET SDK (پروژه net9.0 است)"
if command -v dotnet >/dev/null 2>&1; then
  ver=$(dotnet --version 2>/dev/null || echo "?")
  if dotnet --list-sdks 2>/dev/null | grep -q '^9\.'; then
    pass "dotnet $ver  (SDK 9 نصب است)"
  else
    fail "SDK 9 نصب نیست (نسخهٔ فعلی: $ver)" \
         "از https://dotnet.microsoft.com/download/dotnet/9.0 نصب کنید؛ بدونِ آن بیلد با NETSDK1045 شکست می‌خورد."
  fi
else
  fail "دستورِ dotnet پیدا نشد" \
       "SDK 9 را نصب کنید و ترمینال را ببندید/باز کنید تا PATH تازه شود."
fi

line "۲) پایگاه‌دادهٔ SQL Server — شایع‌ترین دلیلِ بالا نیامدن"
cs=$(grep -ho '"ConnectionString"[[:space:]]*:[[:space:]]*"[^"]*"' \
       Server/Northwind.Api/appsettings.json \
       Server/Northwind.Api/appsettings.Development.json 2>/dev/null | tail -1 \
     | sed 's/.*"\(Server=[^"]*\)"/\1/')

if [ -z "${cs:-}" ]; then
  fail "رشتهٔ اتصال در appsettings.json نیست" \
       "بخشِ «Database:ConnectionString» را پر کنید؛ نمونه: Server/Northwind.Api/appsettings.SqlServer.Example.json"
else
  target=$(printf '%s' "$cs" | sed 's/^Server=//; s/;.*//')
  host=${target%%,*}; port=1433
  case "$target" in *,*) port=${target##*,} ;; esac
  if [ "$host" = "." ] || [ -z "$host" ]; then host=127.0.0.1; fi

  note "رشتهٔ اتصال: $target  (آزمایش روی $host:$port)"

  if port_open "$host" "$port"; then
    pass "SQL Server روی $host:$port جواب می‌دهد"
    note "اگر باز هم خطا داد، یعنی نامِ کاربری/رمز یا مجوزِ ساختِ پایگاه‌داده مشکل دارد؛ پیامِ کاملِ کنسولِ API دلیلِ دقیق را می‌گوید."
  else
    fail "هیچ چیز روی $host:$port گوش نمی‌دهد" \
         "یا سرویسِ SQL Server خاموش است، یا پورت/فایروال بسته، یا تنظیمات با نمونهٔ نصب‌شده نمی‌خوانَد. سریع‌ترین راه: docker compose up -d"
    if command -v docker >/dev/null 2>&1; then
      if docker info >/dev/null 2>&1; then
        note "داکر نصب و روشن است — می‌توانید docker compose up -d بزنید و ۳۰ ثانیه صبر کنید."
      else
        fail "داکر نصب است ولی موتورِ آن روشن نیست" "Docker Desktop را باز کنید و تا «Engine running» صبر کنید، بعد docker compose up -d"
      fi
    else
      note "داکر نصب نیست — یا SQL Server را نصب/روشن کنید، یا Docker Desktop را نصب و docker compose up -d بزنید."
    fi
  fi
fi

line "۳) پورت‌ها"
for p in 5182 5212; do
  if port_open 127.0.0.1 "$p"; then
    note "پورتِ $p همین حالا اشغال است — اگر برنامهٔ آریا از قبل باز است، همان را در مرورگر ببینید؛ وگرنه برنامهٔ دیگری آن را گرفته و پورتِ پروژه را عوض کنید."
  else
    pass "پورتِ $p آزاد است"
  fi
done

line "۴) گواهیِ HTTPS توسعه (فقط اگر پروفایلِ https را انتخاب کرده‌اید)"
if command -v dotnet >/dev/null 2>&1; then
  if dotnet dev-certs https --check >/dev/null 2>&1; then
    pass "گواهیِ توسعه معتبر است"
  else
    note "گواهیِ توسعه ساخته/موردِ اعتماد نیست — با پروفایلِ «http» اجرا کنید (پیشنهادِ ما) یا: dotnet dev-certs https --trust"
  fi
fi

line "۵) فایل‌هایِ لازم در مخزن"
if [ -f Client/Northwind.Client/wwwroot/index.html ]; then
  pass "wwwroot کلاینت موجود است"
else
  fail "wwwroot کلاینت نیست" "کلون/دانلود ناقص است: dll? دوباره git clone کنید."
fi
if [ -f Client/Northwind.Client/wwwroot/Northwind.Client.styles.css ] || ls Client/Northwind.Client/obj/Debug/net9.0/scopedcss/bundle/Northwind.Client.styles.css >/dev/null 2>&1; then
  note "باندلِ استایلِ کامپوننت‌ها با نخستین بیلد ساخته می‌شود؛ پیش از نخستین بیلد نبودنش طبیعی است."
else
  note "باندلِ استایل هنوز ساخته نشده — یک‌بار dotnet build بزنید (F5 خودش می‌سازد)."
fi

line "نتیجه"
printf '  ✔ %d   • %d   ✖ %d\n' "$ok" "$warn" "$bad"
if [ "$bad" -eq 0 ]; then
  printf '\n  همهٔ پیش‌نیازها سرِ جایِ خود هستند. اگر صفحه باز نمی‌شود، نشانی را چک کنید:\n'
  printf '     · کلاینت به‌تنهایی (F5 رویِ Northwind.Client):  http://localhost:5212\n'
  printf '     · API به‌تنهایی یا هر دو با هم:              http://localhost:5182   (همان‌جا سایت هم می‌آید)\n'
else
  printf '\n  ابتدا مواردِ ✖ بالا را حل کنید؛ جزئیاتِ هر نشانه در TROUBLESHOOT-F5.md است.\n'
fi
exit 0
