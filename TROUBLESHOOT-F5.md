# چرا بعد از F5 سایت بالا نمی‌آید؟

این برنامه **یک پیش‌نیازِ سخت** دارد:

1. **.NET 9 SDK** (پروژه `net9.0` را هدف گرفته است).

SQL Server **اجباری نیست**: اگر نباشد، برنامه رویِ پایگاه‌دادهٔ نمایشیِ درون‌حافظه
بالا می‌آید و نوارِ زردِ `▸ پایگاه‌داده: حالتِ نمایشیِ درون‌حافظه — …` را در کنسول
نشان می‌دهد. فقط اگر `Database:Provider = sqlserver` باشد (پیش‌فرضِ `Production`)
یا `Database:AllowMemoryFallback = false` گذاشته باشید، نبودنِ SQL Server برنامه را
با پیامِ روشن متوقف می‌کند.

بیشترِ «بالا نیامدن»ها یا نبودنِ SDK است، یا بیلدِ کلاینت، یا اجرایِ فقط یک نیمه
(کلاینت بدونِ API).

**نخست این را اجرا کنید تا در یک نگاه معلوم شود کدام مورد است:**

```powershell
powershell -ExecutionPolicy Bypass -File tools\check-env.ps1     # ویندوز
bash tools/check-env.sh                                           # لینوکس/مک
```

---

## راه‌اندازیِ درست، از صفر (ویندوز)

```powershell
git clone https://github.com/mohammadforoughifar/Aria.git
cd Aria

docker compose up -d          # SQL Server روی 1433؛ بارِ اول ۲۰ تا ۴۰ ثانیه
docker compose logs -f sqlserver   # تا «ready for client connections» صبر کنید (Ctrl+C)

dotnet build Aria.sln         # بارِ اول ۲ تا ۵ دقیقه (بازیابیِ NuGet)
run-api.cmd                   # http://localhost:5182  ← همین آدرس خودش سایت را هم نشان می‌دهد
```

باز شدنِ درست را از یکی از این دو سطر در کنسول می‌شناسید:

```
▸ پایگاه‌داده: SQL Server — .,1433/NorthwindStorefront (از Database:ConnectionString)   ← دادهٔ ماندگار
▸ پایگاه‌داده: حالتِ نمایشیِ درون‌حافظه — SQL Server در دسترس نبود (…)                  ← فقط اجرا شود
```

اگر این سطر آمد، API و پایگاه‌داده سالم‌اند و سایت روی `http://localhost:5182` می‌آید.
برایِ توسعهٔ جدا-جدا (کلاینت با hot reload): `dotnet run --project Client/Northwind.Client`
→ `http://localhost:5212` و API در پنجرهٔ دوم روی `5182`.

---

## نشانه ← دلیل ← درمان

### ۰. صفحه رویِ «در حال آماده‌سازی فروشگاه…» می‌ماند و بالا نمی‌آید

دقیق‌ترین نشانه: اسپینرِ بارگذاری دیده می‌شود ولی صفحهٔ اصلی نمی‌آید.
از دورِ ۵۴ به بعد این حالت **هرگز بی‌صدا نمی‌مانَد**: پس از چند ثانیه کارتِ
«صفحه بالا نیامد» با دلیل و دکمهٔ تلاشِ مجدد جای اسپینر را می‌گیرد. اگر آن کارت
را دیدید، متنش را بخوانید؛ ولی رویهٔ عیب‌یابی همین است:

| بررسی | دستور | اگر جواب این بود |
|---|---|---|
| بیلدِ کلاینت هست؟ | `http://localhost:5182/_framework/blazor.boot.json` را در مرورگر باز کنید | **۴۰۴** یعنی کلاینت بیلد نشده |
| صفحهٔ راهنما آمده؟ | `http://localhost:5182/` | کدِ ۵۰۳ و پیامِ «فایل‌هایِ اجراییِ رابط پیدا نشد» = همان مشکلِ بالا |
| نسخهٔ کهنه؟ | `Ctrl+Shift+R` یا پنجرهٔ ناشناس | اگر حل شد، حافظهٔ مرورگر مقصر بود |

درمانِ قطعی، همیشه همین یک دستور است:

```bat
run.cmd          :: ویندوز
```
```bash
./run.sh         # لینوکس/مک
```

اگر دستی اجرا می‌کنید، **پیش از** `dotnet run --project Server/Northwind.Api`
یک بار `dotnet build Client/Northwind.Client` بزنید. `dotnet run`ِ تنها، کلاینت را
بیلد نمی‌کند و در نتیجه `_framework` ساخته نمی‌شود.

**اگر همه‌چیز رویِ سرور سالم است** (لاگ می‌گوید `▸ پایگاه‌داده: SQL Server …` و
`Now listening on: http://localhost:5182` و هیچ هشداری دربارهٔ بیلدِ کلاینت نیست)
ولی صفحه هنوز رویِ بارگذاری است، مشکل از **کشِ مرورگر** است نه از کد. تا دورِ ۵۴،
`_framework/blazor.boot.json` با `Cache-Control: immutable` (یک سال) سرو می‌شد؛
این فایل نام ندارد، پس بعد از هر بیلدِ تازه، مرورگر نسخهٔ کهنه را نگه می‌داشت،
نامِ فایل‌هایِ حذف‌شده را می‌خواست، ۴۰۴ می‌گرفت و هرگز بالا نمی‌آمد — حتی با
`Ctrl+Shift+R`. اکنون فقط فایل‌هایِ اثرانگشت‌دارِ `_framework` کشِ بلندمدت دارند و
`blazor.boot.json`/`blazor.webassembly.js` همیشه اعتبارسنجی می‌شوند.

**آزمونِ خودکارِ مرورگر:** `http://localhost:5182/_selftest` را باز کنید. همان
کاری را می‌کند که مرورگر برایِ بالا آوردنِ برنامه می‌کند (`blazor.boot.json` و
نمونه‌ای از فایل‌هایِ `_framework` را می‌گیرد) و جدولِ ✔/✖ با گزارشِ قابلِ کپی
می‌دهد. اگر همه ✔ بود، سرور سالم است و مشکل فقط کش است.

پاک‌کردنِ کشِ کهنه (یک‌بار):

1. `F12` → تبِ **Application** → **Storage** → **Clear site data** → سپس رفرش، **یا**
2. با DevTools باز، رویِ دکمهٔ رفرش راست‌کلیک → **Empty Cache and Hard Reload**، **یا**
3. ساده‌ترین: همان سایت را با `http://127.0.0.1:5182` باز کنید (مبدأیی دیگر با کشِ خالی).

> چرا این اتفاق می‌افتد؟ رابط این پروژه **WebAssembly** است: کدِ کلاینت پیش از
> اجرا کامپایل و در `bin/<Config>/net9.0/wwwroot/_framework` تولید می‌شود. سورسِ
> `wwwroot` تنها فایل‌هایِ ایستا (HTML/CSS/فونت) را دارد. اگر آن پوشهٔ تولیدشده
> نباشد، مرورگر `blazor.webassembly.js` را ۴۰۴ می‌گیرد و موتورِ بلیزر هرگز
> شروع نمی‌شود.

### ۱. «This site can't be reached» / `ERR_CONNECTION_REFUSED` روی ۵۱۸۲

یعنی **API بالا نیامده**. از دورِ ۵۴ این حالت فقط وقتی رخ می‌دهد که
`Database:Provider = sqlserver` باشد و SQL Server هم جواب ندهد (حالتِ تولید).
اگر مقدار `auto` باشد (پیش‌فرض)، برنامه به‌جایِ خطا رویِ پایگاه‌دادهٔ نمایشی بالا
می‌آید و این را در کنسول می‌بینید:

```
▸ پایگاه‌داده: حالتِ نمایشیِ درون‌حافظه — SQL Server در دسترس نبود (…)
  یعنی: سایت کامل بالا می‌آید و با دادهٔ نمایشی پر می‌شود، ولی تغییرات با
  بستنِ برنامه پاک می‌شوند.
```

اگر به‌جایِ این پیام، این خط آمد، یعنی تنظیمات عمداً سخت‌گیر است:

```
✖ اتصال به SQL Server برقرار نشد — برنامه بدونِ پایگاه‌داده بالا نمی‌آید.
  هدف: .,1433/NorthwindStorefront
```

| دلیل | درمان |
|---|---|
| SQL Server نصب نیست | یا `docker compose up -d` (دادهٔ ماندگار)، یا `Database:Provider` را `auto` بگذارید تا درون‌حافظه اجرا شود |
| Docker Desktop نصب است ولی موتور خاموش | Docker Desktop را باز کنید تا «Engine running»؛ بعد `docker compose up -d` |
| SQL نصب است ولی سرویس خاموش | سرویسِ `SQL Server (MSSQLSERVER)` را در Services روشن کنید |
| نمونهٔ Express نصب است (`.\SQLEXPRESS`) | رشتهٔ اتصال را عوض کنید: `Server=.\SQLEXPRESS;Database=NorthwindStorefront;Trusted_Connection=True;TrustServerCertificate=True;` |
| TCP/IP بسته | SQL Server Configuration Manager ← Protocols for … ← TCP/IP = Enabled، پورت 1433، بعد ری‌استارتِ سرویس |
| داکر بالا است ولی ۳۰ ثانیه صبر نکردید | `docker compose logs -f sqlserver` تا «ready for client connections» |

> از ویندوز به کانتینر: `Server=.,1433` یا `Server=127.0.0.1,1433` هر دوکار می‌کنند؛ `host.docker.internal` فقط برایِ *از درونِ* کانتینر است.

### ۲. صفحه می‌آید ولی **خالی/سفید** است، یا محصولات «دریافت نشد»

یعنی کلاینت بالا آمده و **API نیست** (یا نشانی‌اش غلط است). این حالت با
F5 فقط رویِ `Northwind.Client` رخ می‌دهد — `START-HERE.md` هم همین را می‌گوید، ولی
کلاینت بدونِ سرور داده‌ای ندارد.

- یا API را هم اجرا کنید (`run-api.cmd`) — یا ساده‌تر: **فقط** `run-api.cmd` را اجرا کنید و
  `http://localhost:5182` را باز کنید (API خودش `wwwroot` کلاینت را سرو می‌کند).
- اگر پورتِ API را عوض کردید، `Client/Northwind.Client/wwwroot/appsettings.json` → `ApiBaseUrl` را هم‌خوان کنید.
- در کنسولِ مرورگر (F12) اگر `Connecting to http://localhost:5182/…` خطا داد، همان مورد است؛
  اگر `blazor.webassembly.js` 404 داد، یک‌بار `dotnet build` بزنید تا `_framework` ساخته شود.

### ۳. «صفحه باز نمی‌شود» ولی برنامه روشن است — **پورتِ اشتباه**

پورت‌ها در این پروژه:

| چه چیزی | نشانی |
|---|---|
| کلاینت به‌تنهایی (`dotnet run --project Client/Northwind.Client`) | **http://localhost:5212** (https: 7253) |
| API به‌تنهایی یا هر دو با هم | **http://localhost:5182** (https: 7272) |

پورتِ ۵۲۱۰ فقط در `start-preview.sh` (محیطِ ابری) استفاده می‌شود. اگر ۵۲۱۰ را باز کنید،
هیچ‌چیز آن‌جا گوش نمی‌دهد. پورتِ درست در پنجرهٔ Output/کنسول نوشته می‌شود:
`Now listening on: http://localhost:5212`.

### ۴. فقط یک پروژه اجرا شده (F5 روی Solution)

`Aria.slnLaunch` پروفایلِ «کلاینت + API» را تعریف می‌کند، ولی **VS 2022 نسخهٔ 17.11+** آن را
می‌خوانَد. اگر نسخهٔ قدیمی‌تر دارید، VS فقط یک پروژه را Start می‌کند:

> راست‌کلیک روی Solution ← Properties ← Startup Project ← **Multiple startup projects** ←
> `Northwind.Api` = Start، `Northwind.Client` = Start.

یا کلاً از پروفایلِ سادهٔ `Aria.slnLaunch` دوم استفاده کنید: «فقط API» و سایت را روی ۵۱۸۲ ببینید.

### ۵. خطایِ گواهی: `ERR_CERT_AUTHORITY_INVALID` / `NET::ERR_CERT_AUTHORITY_INVALID`

پروفایلِ `https` را انتخاب کرده‌اید و گواهیِ توسعه موردِ اعتماد نیست:

```powershell
dotnet dev-certs https --trust      # یک‌بار، با تأییدِ پنجرهٔ ویندوز
```

یا پروفایلِ `http` را انتخاب کنید (پیشنهادِ ما برایِ توسعهٔ محلی؛ نیازی به گواهی نیست).

### ۶. بیلد شکست می‌خورد

| خطا | معنا | درمان |
|---|---|---|
| `NETSDK1045: The current .NET SDK does not support targeting .NET 9.0` | SDK 9 نیست (یا SDK قدیمی‌تر پیش‌فرض است) | SDK 9 را نصب کنید؛ `dotnet --list-sdks` باید خطِ `9.x` داشته باشد |
| `NU1301` / `Unable to load the service index for source https://api.nuget.org/` | اینترنت/پروکسی/VPN | پروکسیِ NuGet را ست کنید یا از شبکهٔ بدونِ محدودیت استفاده کنید؛ `dotnet nuget locals all --clear` هم کمک می‌کند |
| `MSB3021 / file is being used by another process` | نسخهٔ قبلی هنوز باز است | همهٔ پنجره‌هایِ `dotnet`/مرورگرِ دیباگ را ببندید، `bin`/`obj` را پاک کنید، دوباره F5 |
| `Failed to bind to address http://localhost:5182: address already in use` | پورت اشغال است | `netstat -ano \| findstr :5182` → پروسه را ببندید، یا پروفایل را روی پورتِ دیگر بگذارید و `ApiBaseUrl` را هم‌خوان کنید |

### ۷. «بارِ اول طولانی است» — طبیعی است

نخستین `dotnet build` باید بسته‌ها را از NuGet بگیرد (۲ تا ۵ دقیقه) و کلاینتِ
Blazor WebAssembly هم چند ثانیه بیلد می‌شود. اگر پنجره «فریز» به‌نظر می‌رسد،
در کنسول منتظرِ `Build succeeded` بمانید؛ F5 در VS هم تا پایانِ بیلد مرورگر را باز نمی‌کند.

---

## چه چیزی را برایِ من بفرستید تا سریع‌تر تشخیص بدهم

1. خروجیِ `tools\check-env.ps1`
2. **متنِ کاملِ کنسولِ API** از لحظهٔ F5 (مهم‌ترین بخش؛ همان سطرِ `✖ …` دلیل را می‌گوید)
3. نشانی‌ای که در مرورگر باز کرده‌اید و متنِ خطایِ صفحه/Console (F12) ← Network

## قواعدِ کوچک برایِ اینکه دوباره پیش نیاید

- `appsettings.json` (رشتهٔ اتصال) در مخزن هست؛ رمز پیش‌فرض همان `docker-compose.yml` است.
  روی سیستمِ همکار اگر SQL Server با رمزِ دیگری است، **فقط همان فایل** را عوض کند، نه کد را.
- اگر پورت‌ها را عوض کردید، `ApiBaseUrl` در `wwwroot/appsettings.json` را هم عوض کنید.
- `bin/`, `obj/`, `*.db` در `.gitignore` هستند؛ **نبودنشان در مخزن طبیعی است** و با بیلد ساخته می‌شوند.
