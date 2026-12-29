# سخت‌گیری تولید (فاز ۵)

اصل: **هیچ سکرت واقعی در ریپو نیست.** فایل‌های `appsettings*.json` فقط placeholder دارند و همهٔ
مقادیر حساس در تولید از متغیر محیطی خوانده می‌شوند. کلاس `ProductionHardening`
(`Server/Northwind.Api/ProductionHardening.cs`) در شروعِ اجرا، در محیط Production،
پیکربندی را می‌سنجد: موارد مهلک برنامه را همان اول متوقف می‌کنند و موارد غیرمهلک هشدار لاگ می‌دهند.

## متغیرهای محیطی لازم در تولید

| متغیر | کاربرد | نکته |
|---|---|---|
| `Jwt__Key` | کلید امضای توکن‌های ورود | حداقل ۳۲ نویسه، تصادفی. بسازید با: `openssl rand -base64 48`. کلید پیش‌فرض توسعه در تولید **رد** می‌شود. |
| `Auth__SetupToken` | توکن فرم راه‌اندازی اولین ادمین (اختیاری، توصیه‌شده) | اگر ست شود، ساخت اولین مدیر از صفحه ورود بدون این توکن ممکن نیست. |
| `Database__ConnectionString` یا `ConnectionStrings__DefaultConnection` | اتصال SQL Server | رمز واقعی دیتابیس. وجود `Admin@123` یا `CHANGE_ME` رد می‌شود. |
| `Payments__Zarinpal__MerchantId` | شناسه پذیرنده زرین‌پال | خالی باشد تسویه با 503 (`payment_gateway_unavailable`) برمی‌گردد؛ فروشگاه بالا می‌آید ولی پرداخت ندارد. |
| `Payments__Zarinpal__CallbackUrl` | آدرس برگشت از درگاه | باید `https://DOMAIN/api/v1/checkout/callback` باشد و از اینترنت در دسترس باشد. |
| `Payments__Zarinpal__ClientBaseUrl` | مبدأ فروشگاه برای صفحه نتیجه | مثلاً `https://DOMAIN`. |
| `Payments__Zarinpal__Sandbox` | درگاه آزمایشی | در پذیرش نهایی `false`. |
| `KavenegarSms__ApiKey` | کلید پیامک (اختیاری) | خالی = ارسال پیامک رد می‌شود (بدون خطای fatal). `KavenegarSms__SdkSendEnabled=true` فقط با کلید واقعی معنی دارد. |
| `AllowedHosts` | محدودسازی هاست | دامنه واقعی، مثلاً `example.com`. پیش‌فرض فایل Production مقدار نمونه دارد و باید با متغیر محیطی یا ویرایش فایل، دامنه واقعی شود. |
| `Seo__PublicBaseUrl` | مبدأ عمومی برای URLهای کانونی/اشتراک | مثلاً `https://example.com` (بدون مسیر). |
| `ASPNETCORE_ENVIRONMENT=Production` | فعال‌سازی همهٔ سخت‌گیری‌ها | بدون آن، گاردها اجرا نمی‌شوند. |
| `ASPNETCORE_WEBROOT` | ریشه فایل‌های کلاینت منتشرشده | در استقرار نهایی (فاز ۷). |

## چه چیزی برنامه را در Production متوقف می‌کند (fatal)

- `Jwt:Key` خالی، برابر کلید پیش‌فرض توسعه، یا کوتاه‌تر از ۳۲ نویسه.
- `Database:SeedDemoData=true` (داده و حساب‌های نمایشی DemoSeeder هرگز در تولید ساخته نمی‌شوند؛
  حتی اگر به‌اشتباه روشن بماند، شرط seed در `Program.cs` در Production ردش می‌کند).
- رشته اتصال خالی، یا حاوی رمز نمونه (`Admin@123` / `CHANGE_ME` / رمز خالی).
- `Payments:AllowDevelopmentMockCheckout=true` (پرداخت Mock فقط Development است و OrderService هم جداگانه همین را گارد می‌کند).

## هشدارهای غیرمهلک (برنامه بالا می‌آید، در لاگ دیده می‌شود)

- `AllowedHosts` محدود نشده (`*` یا خالی).
- `Seo:PublicBaseUrl` روی دامنه واقعی تنظیم نشده.
- زرین‌پال: MerchantId یا CallbackUrl خالی، یا `Sandbox=true`.
- پیامک SDK فعال ولی ApiKey خالی.

## توسعه محلی و پیش‌نمایش

- پیش‌فرض امن در `appsettings.json`: `SeedDemoData=false` و رمز نمونه `CHANGE_ME`.
- اسکریپت‌های توسعه (`start-preview.sh`، `run-dev.sh`، `run.sh`، `run.cmd`، `start-windows.cmd`)
  صریحاً `Database__SeedDemoData=true` می‌گذارند تا پیش‌نمایش با داده نمایشی مثل قبل کار کند.
- SQL Server لوکال با `docker compose up -d`: رمز کانتینر همان `Admin@123` است و **فقط برای
  همان کانتینر لوکال** است. وقتی API را روی هاست اجرا می‌کنید، یا در تنظیمات محلی‌تان
  (که کامیت نمی‌شود) همان رشته را بگذارید، یا `Database__ConnectionString` را در محیط ست کنید.
- کلید JWT پیش‌فرض (`JwtOptions.DevelopmentDefaultKey`) فقط در Development استفاده می‌شود.

## چک‌لیست قبل از deploy

1. همه متغیرهای جدول بالا در محیط مقصد ست شده‌اند و هیچ‌کدام مقدار نمونه ندارند.
2. `AllowedHosts` و `Seo__PublicBaseUrl` دامنه واقعی‌اند.
3. زرین‌پال: `Sandbox=false`، CallbackUrl روی `https://DOMAIN/api/v1/checkout/callback` و از بیرون قابل دسترس.
4. مطمئن شوید بکاپ/ریستور دیتابیس و انتشار (فاز ۷) انجام شده؛ این سند جایگزین آن‌ها نیست.
