# Audio Credits & Attribution

تمام فایل‌های صوتیِ بخش اینترو در پوشهٔ `Client/Northwind.Client/wwwroot/audio/` به‌صورت اختصاصی و بدون حق‌کپی (Original Procedural Synthesis — **CC0 1.0 / Royalty-Free**) با پایتون (`numpy`، `scipy` و `soundfile`) برای پروژهٔ **فروغ آریا پارسیان** تولید و در سطح **-16 تا -14 LUFS** (بر اساس استاندارد K-weighted ITU-R BS.1770-4) نرمال‌سازی شده‌اند. هیچ فایلِ دارای کپی‌رایت یا نمونهٔ شخص ثالثی استفاده نشده است.

| فایل | نوع | مدت | تراز صدا | حجم | کاربرد در اینترو |
| --- | --- | --- | --- | --- | --- |
| `Client/Northwind.Client/wwwroot/audio/intro-bed.mp3` | موسیقی زمینه (MP3 32kHz Stereo) | 12.60s | -15.5 LUFS | 53,712 B | زمینهٔ ambient سازمانی در گام Dmaj9 همگام با کل اینترو |
| `Client/Northwind.Client/wwwroot/audio/intro-bed.ogg` | موسیقی زمینه (Ogg Vorbis Stereo) | 12.60s | -15.5 LUFS | 66,534 B | نسخهٔ Ogg برای مرورگرهای پشتیبان با fallback به MP3 |
| `Client/Northwind.Client/wwwroot/audio/sfx/pulse.mp3` | SFX (MP3) | 0.72s | -15.0 LUFS | 4,032 B | صحنه ۱: پالس ضربان‌دار هم‌زمان با تپش نقطهٔ زرد |
| `Client/Northwind.Client/wwwroot/audio/sfx/whoosh-rise.mp3` | SFX (MP3) | 0.82s | -15.0 LUFS | 8,532 B | صحنه ۲: whoosh سینمایی و riser کوتاه همراه با موج نور |
| `Client/Northwind.Client/wwwroot/audio/sfx/soft-impact.mp3` | SFX (MP3) | 0.78s | -15.0 LUFS | 4,500 B | صحنه ۳: ضربهٔ نرم هنگام ورود تایتل برند |
| `Client/Northwind.Client/wwwroot/audio/sfx/word-tick.mp3` | SFX (MP3) | 0.14s | -16.0 LUFS | 1,836 B | صحنه ۳: tick ظریف هم‌زمان با نمایان شدن هر کلمهٔ تایتل |
| `Client/Northwind.Client/wwwroot/audio/sfx/riser-up.mp3` | SFX (MP3) | 1.05s | -15.0 LUFS | 10,116 B | صحنه ۷: riser رو به بالا هم‌زمان با همگرایی ذرات |
| `Client/Northwind.Client/wwwroot/audio/sfx/chime.mp3` | SFX (MP3) | 1.35s | -14.8 LUFS | 7,560 B | صحنه ۷: chime روشن هنگام ظاهر شدن لوگوی شرکت |
| `Client/Northwind.Client/wwwroot/audio/sfx/glass-glide.mp3` | SFX (MP3) | 1.35s | -15.0 LUFS | 6,552 B | صحنه ۸: گذار نرم به صحنهٔ تیره و جایگاه پوشه |
| `Client/Northwind.Client/wwwroot/audio/sfx/folder-click.mp3` | SFX (MP3) | 0.26s | -15.2 LUFS | 2,556 B | صحنه ۹: ضربهٔ نرم کلیک روی پوشهٔ شیشه‌ای |
| `Client/Northwind.Client/wwwroot/audio/sfx/folder-spill.mp3` | SFX (MP3) | 1.90s | -15.4 LUFS | 15,300 B | صحنه ۹: whoosh بلند ریزش آبشاری کارت‌ها به پایین |
| `Client/Northwind.Client/wwwroot/audio/sfx/ui-pop.mp3` | SFX (MP3) | 0.16s | -15.2 LUFS | 1,872 B | صحنه ۹: pop نرم همراه با پراکندگی کارت‌های ماژول |
| `Client/Northwind.Client/wwwroot/audio/sfx/swell-tail.mp3` | SFX (MP3) | 1.60s | -15.5 LUFS | 15,120 B | صحنه ۹: swell نرم و دم آرام ریورب در پایان موشن |

**مجموع حجم کل فایل‌های صوتی (۱۳ فایل فعال):** `198,222` بایت (**۱۹۳٫۶ کیلوبایت** — زیر سقف ۴۰۰ کیلوبایت).

---

# Auth Background Assets, Map Data & Libraries

- **Earth Land Mask (`Client/Northwind.Client/wwwroot/media/earth-land-mask.png`)**
  - اندازه: `2048×1024` (تصویر باینری equirectangular با حجم حدود `20.8 KB`).
  - منبع داده: داده‌های برداری **Natural Earth** (`ne_50m_land.geojson`, نسخهٔ ۱:۵۰ میلیون — `https://www.naturalearthdata.com/`).
  - مجوز: **Public Domain (CC0 / بدون محدودیت استفاده و انتشار)** — *"Made with Natural Earth. Free vector and raster map data @ naturalearthdata.com."*
- **Auth Background Static Poster (`Client/Northwind.Client/wwwroot/media/auth-bg-poster.jpg`)**
  - تولیدشده به‌صورت رویه‌ای (Original Procedural Render — **CC0 1.0**) با پایتون (`numpy` / `opencv` / `Pillow`) از روی ماسک دامنه‌ی عمومی Natural Earth برای مسیر پشتیبان ایستا و پیش‌بارگذاری صفحه‌های احراز هویت.
- **Three.js (`Client/Northwind.Client/wwwroot/lib/three/three.auth.min.js`)**
  - نسخه: `three@0.174.0` (باندل اختصاصی و درخت‌تکان‌خورده فقط برای پس‌زمینهٔ صفحات احراز هویت).
  - مجوز: **MIT License** — متن کامل در `Client/Northwind.Client/wwwroot/lib/three/LICENSE.txt`.


