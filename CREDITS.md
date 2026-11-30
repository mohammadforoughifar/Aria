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

# 3D Hand Models & Graphics Libraries Attribution

برای بخش کاور موشنی ویدیوی معرفی محصولات (`ProductVideoCover.razor` و `wwwroot/js/product-video-cover.js`) از فایل‌های محلی با مجوز تجاری آزاد زیر استفاده شده است (بدون وابستگی به CDN):

| منبع / فایل | مجوز | صاحب اثر / مرجع | حجم | توضیح کاربرد |
| --- | --- | --- | --- | --- |
| `Client/Northwind.Client/wwwroot/models/hands/left.glb`<br>`Client/Northwind.Client/wwwroot/models/hands/right.glb` | **MIT License** (Commercial-friendly, `LICENSE.txt`) | `@webxr-input-profiles/assets@1.0.20` (`generic-hand`) — Copyright (c) 2019 Amazon / Immersive Web | 93 KB + 92 KB | مدل‌های سه‌بعدی اسکلت‌دارِ دست چپ و راست (`SkinnedMesh`) برای رندر سیمی/سایه‌روشن در کاور ویدیوی محصول |
| `Client/Northwind.Client/wwwroot/lib/three/three.cover.min.js` | **MIT License** (`LICENSE.txt`) | `three@0.187.0` (`Three.js` + `GLTFLoader`) | 609 KB (≈157 KB gzip) | موتور رندر WebGL2 و بارگذار glTF/GLB به‌صورت باندل محلی و lazy-loaded |
| `Client/Northwind.Client/wwwroot/lib/gsap/gsap.min.js` | **GSAP Standard License** | GreenSock `GSAP 3.15.1` | 72 KB | زمان‌بندی سینمایی چرخهٔ ورود، تعلیق، لمس و عقب‌نشینی دست‌ها |

