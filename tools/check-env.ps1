<#
═══════════════════════════════════════════════════════════════════════════
  دکترِ محیط (ویندوز) — چرا F5 سایت را بالا نمی‌آورد؟

  اجرا از ریشهٔ مخزن، در PowerShell:

      powershell -ExecutionPolicy Bypass -File tools\check-env.ps1

  یا: راست‌کلیک ← Run with PowerShell

  هیچ‌چیزی را تغییر نمی‌دهد؛ فقط می‌سنجد و می‌گوید چه کاری لازم است.
═══════════════════════════════════════════════════════════════════════════
#>

$ErrorActionPreference = 'Continue'
Set-Location (Split-Path -Parent $PSScriptRoot)

$ok = 0; $warn = 0; $bad = 0
function Pass($m) { Write-Host "  [OK]   $m" -ForegroundColor Green;  $script:ok++ }
function Fail($m, $fix) { Write-Host "  [X]    $m" -ForegroundColor Red; Write-Host "         -> $fix" -ForegroundColor Yellow; $script:bad++ }
function Note($m) { Write-Host "  [...]  $m" -ForegroundColor Gray; $script:warn++ }
function Line($m) { Write-Host ""; Write-Host "--- $m" -ForegroundColor Cyan }

function Test-Port([string]$ComputerName, [int]$Port, [int]$TimeoutMs = 1200) {
    try {
        $client = New-Object System.Net.Sockets.TcpClient
        $task = $client.ConnectAsync($ComputerName, $Port)
        if ($task.Wait($TimeoutMs) -and $client.Connected) { $client.Close(); return $true }
        $client.Close(); return $false
    } catch { return $false }
}

Line '1) .NET SDK (پروژه net9.0 است)'
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    Fail 'دستورِ dotnet پیدا نشد' 'SDK 9 را از https://dotnet.microsoft.com/download/dotnet/9.0 نصب کنید و PowerShell را ببندید/باز کنید.'
} else {
    $sdks = (& dotnet --list-sdks) 2>$null
    if ($sdks -match '^9\.') { Pass "dotnet $(($sdks | Select-Object -Last 1))" }
    else { Fail 'SDK 9 نصب نیست' 'بدونِ SDK 9 بیلد با NETSDK1045 شکست می‌خورد؛ نسخهٔ 9 را نصب کنید.' }
}

Line '2) پایگاه‌داده (SQL Server اختیاری است — بدونِ آن هم برنامه اجرا می‌شود)'
$cfgs = @(
    'Server\Northwind.Api\appsettings.json',
    'Server\Northwind.Api\appsettings.Development.json'
) | Where-Object { Test-Path $_ }

$cs = $null
foreach ($c in $cfgs) {
    $m = Select-String -Path $c -Pattern '"ConnectionString"\s*:\s*"([^"]*)"' -AllMatches
    if ($m) { $cs = $m.Matches[-1].Groups[1].Value }
}

if (-not $cs) {
    Note 'رشتهٔ اتصالِ SQL Server در appsettings.json نیست — برنامه رویِ پایگاه‌دادهٔ نمایشیِ درون‌حافظه اجرا می‌شود (داده ماندگار نیست). برایِ دادهٔ ماندگار بخشِ «Database:ConnectionString» را پر کنید.'
} else {
    $server = ($cs -split ';' | Where-Object { $_ -match '^\s*Server\s*=' }) -replace '^\s*Server\s*=\s*', ''
    $hostPart = ($server -split ',')[0]; $port = 1433
    if ($server -match ',\s*(\d+)\s*$') { $port = [int]$Matches[1] }
    if ([string]::IsNullOrWhiteSpace($hostPart) -or $hostPart -eq '.') { $hostPart = '127.0.0.1' }

    Note "رشتهٔ اتصال: $server  (آزمایش روی ${hostPart}:$port)"

    if (Test-Port $hostPart $port) {
        Pass "SQL Server روی ${hostPart}:$port جواب می‌دهد — اگر باز هم خطا بود، پیامِ کاملِ کنسولِ API دلیل (کاربری/رمز/مجوز) را می‌گوید."
    } else {
        Note "هیچ چیز روی ${hostPart}:$port گوش نمی‌دهد — بدونِ SQL Server هم برنامه اجرا می‌شود، اما رویِ پایگاه‌دادهٔ نمایشیِ درون‌حافظه (داده ماندگار نیست)." 
        $docker = Get-Command docker -ErrorAction SilentlyContinue
        if ($docker) {
            & docker info *> $null
            if ($LASTEXITCODE -eq 0) { Note 'داکر روشن است — docker compose up -d بزنید و ۳۰ ثانیه صبر کنید تا SQL آماده شود.' }
            else { Note 'داکر نصب است ولی موتورِ آن روشن نیست — Docker Desktop را باز کنید.' }
        } else {
            Note 'داکر نصب نیست — یا SQL Server را نصب/روشن کنید، یا Docker Desktop را نصب و docker compose up -d بزنید.'
        }
        Note 'اگر SQL Server Express نصب دارید، رشتهٔ اتصال معمولاً این است: Server=.\SQLEXPRESS;Database=NorthwindStorefront;Trusted_Connection=True;TrustServerCertificate=True;'
    }
}

Line '3) پورت‌ها'
foreach ($p in 5182, 5212) {
    if (Test-Port '127.0.0.1' $p) { Note "پورتِ $p اشغال است — اگر آریا از قبل باز است همان را ببینید، وگرنه پروسهٔ دیگری آن را گرفته." }
    else { Pass "پورتِ $p آزاد است" }
}

Line '4) گواهیِ HTTPS توسعه (فقط با پروفایلِ https)'
if ($dotnet) {
    & dotnet dev-certs https --check *> $null
    if ($LASTEXITCODE -eq 0) { Pass 'گواهیِ توسعه معتبر است' }
    else { Note 'گواهیِ توسعه معتبر نیست — با پروفایلِ http اجرا کنید، یا: dotnet dev-certs https --trust' }
}

Line '5) فایل‌هایِ لازم در مخزن'
if (Test-Path 'Client\Northwind.Client\wwwroot\index.html') { Pass 'wwwroot کلاینت موجود است' }
else { Fail 'wwwroot کلاینت نیست' 'کلون/دانلود ناقص است — دوباره git clone کنید.' }
if (Test-Path 'Client\Northwind.Client\obj\Debug\net9.0\scopedcss\bundle\Northwind.Client.styles.css') {
    Note 'باندلِ استایل ساخته شده است.'
} else {
    Note 'باندلِ استایل هنوز ساخته نشده — یک‌بار بیلد لازم است (F5 خودش می‌سازد).'
}

Line 'نتیجه'
Write-Host "  OK: $ok   ...: $warn   X: $bad"
if ($bad -eq 0) {
    Write-Host ''
    Write-Host '  همهٔ پیش‌نیازها سرِ جایِ خود هستند. نشانیِ درست را چک کنید:' -ForegroundColor Green
    Write-Host '     · کلاینت به‌تنهایی (F5 رویِ Northwind.Client):  http://localhost:5212'
    Write-Host '     · API یا هر دو با هم:                        http://localhost:5182   (همان‌جا سایت هم می‌آید)'
} else {
    Write-Host ''
    Write-Host '  ابتدا مواردِ [X] را حل کنید؛ جزئیاتِ هر نشانه در TROUBLESHOOT-F5.md است.' -ForegroundColor Yellow
}
