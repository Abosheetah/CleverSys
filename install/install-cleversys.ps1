<#
.SYNOPSIS
  تنصيب كليفر على جهاز عميل ويندوز في خطوة واحدة:
  - ينزّل آخر نسخة جاهزة (برنامج الكمبيوتر + خدمة الموبايل) ويفكّها في مجلد ثابت
  - يسجّل خدمة الموبايل تشتغل تلقائي مع دخول ويندوز (Task Scheduler بحساب المستخدم)
  - يفتح المنفذ 5080 في الفايروول للشبكة المحلية والتايل سكال
  - يطبع عنوان الشبكة المحلية وعنوان تايل سكال وخطوات أول دخول من الموبايل

.PARAMETER ZipPath
  ملف زيب محلي فيه app\ و api\. لو مش موجود بينزّل آخر نسخة من GitHub.

.PARAMETER InstallDir
  مجلد التنصيب. الافتراضي C:\CleverSys

.PARAMETER Port
  منفذ خدمة الموبايل. الافتراضي 5080

.PARAMETER Uninstall
  يشيل المهمة والقاعدة والفايروول (مش بيمسح قاعدة البيانات).

.EXAMPLE
  .\install-cleversys.ps1
  .\install-cleversys.ps1 -ZipPath D:\CleverSys-client-win-x64.zip
#>
[CmdletBinding()]
param(
    [string]$ZipPath = '',
    [string]$InstallDir = 'C:\CleverSys',
    [int]$Port = 5080,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$taskName = 'CleverSys API'
$firewallName = "CleverSys API ($Port)"
$releaseZipUrl = 'https://github.com/Abosheetah/CleverSys/releases/download/client-build/CleverSys-client-win-x64.zip'

function Write-Step([string]$text) { Write-Host "`n==> $text" -ForegroundColor Cyan }
function Write-Ok([string]$text) { Write-Host "    $text" -ForegroundColor Green }
function Write-Warn2([string]$text) { Write-Host "    $text" -ForegroundColor Yellow }
function Write-Fail([string]$text) { Write-Host "    $text" -ForegroundColor Red }

function Test-Admin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

# ── إزالة التنصيب ─────────────────────────────────────────────────────────
if ($Uninstall) {
    Write-Step 'إزالة خدمة الموبايل'
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue
    Get-NetFirewallRule -DisplayName $firewallName -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue
    Get-Process -Name 'CleverSys.Api' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Write-Ok 'اتشالت المهمة وقاعدة الفايروول. مجلد التنصيب وقاعدة البيانات زي ما هما.'
    return
}

if (-not (Test-Admin)) {
    Write-Fail 'السكربت محتاج صلاحيات مدير (فايروول + مهمة التشغيل).'
    Write-Host '    اقفل الشاشة، وافتح PowerShell كـ Run as administrator، وشغّله تاني.' -ForegroundColor Yellow
    exit 1
}

Write-Host 'كليفر — تنصيب جهاز العميل' -ForegroundColor White
Write-Host "المجلد: $InstallDir | المنفذ: $Port"

# ── ١) الملفات ────────────────────────────────────────────────────────────
Write-Step 'تحضير ملفات البرنامج'
$work = Join-Path $env:TEMP ("cleversys-install-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work -Force | Out-Null

try {
    if ([string]::IsNullOrWhiteSpace($ZipPath)) {
        $ZipPath = Join-Path $work 'CleverSys-client-win-x64.zip'
        Write-Ok "بينزّل آخر نسخة من: $releaseZipUrl"
        try {
            Invoke-WebRequest -Uri $releaseZipUrl -OutFile $ZipPath -UseBasicParsing
        } catch {
            Write-Fail "مش قادر ينزّل النسخة: $($_.Exception.Message)"
            Write-Host '    نزّل الزيب بنفسك وشغّل: install-cleversys.ps1 -ZipPath <مسار الملف>' -ForegroundColor Yellow
            exit 1
        }
    } elseif (-not (Test-Path $ZipPath)) {
        Write-Fail "الملف مش موجود: $ZipPath"
        exit 1
    }

    $sizeMb = [math]::Round((Get-Item $ZipPath).Length / 1MB, 1)
    Write-Ok "الملف جاهز ($sizeMb ميجا)"

    Write-Step "فك الملفات في $InstallDir"
    if (Test-Path $InstallDir) {
        # قفل الخدمة القديمة قبل الاستبدال
        Get-Process -Name 'CleverSys.Api', 'CleverSys.App' -ErrorAction SilentlyContinue |
            Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 2
    }
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    Expand-Archive -Path $ZipPath -DestinationPath $InstallDir -Force
    Write-Ok 'اتفكّت'

    $appExe = Join-Path $InstallDir 'app\CleverSys.App.exe'
    $apiExe = Join-Path $InstallDir 'api\CleverSys.Api.exe'
    if (-not (Test-Path $apiExe)) {
        # نسخة مفكوكة بشكل مختلف: بندوّر على أي CleverSys.Api.exe جوه المجلد
        $found = Get-ChildItem -Path $InstallDir -Filter 'CleverSys.Api.exe' -Recurse -ErrorAction SilentlyContinue |
            Select-Object -First 1
        if ($null -eq $found) {
            Write-Fail 'مفيش CleverSys.Api.exe جوه الملف — الزيب غلط.'
            exit 1
        }
        $apiExe = $found.FullName
    }
    $apiDir = Split-Path -Parent $apiExe
    Write-Ok "برنامج الكمبيوتر: $(if (Test-Path $appExe) { $appExe } else { 'مش موجود في الزيب' })"
    Write-Ok "خدمة الموبايل: $apiExe"

    # ── ٢) مهمة التشغيل التلقائي ──────────────────────────────────────────
    Write-Step 'تسجيل تشغيل خدمة الموبايل مع دخول ويندوز'
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue

    $action = New-ScheduledTaskAction -Execute $apiExe -WorkingDirectory $apiDir
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
    $settings = New-ScheduledTaskSettingsSet `
        -AllowStartIfOnBatteries `
        -DontStopIfGoingOnBatteries `
        -StartWhenAvailable `
        -RestartCount 3 `
        -RestartInterval (New-TimeSpan -Minutes 1) `
        -ExecutionTimeLimit (New-TimeSpan -Days 0)
    # بحساب المستخدم الحالي (مش SYSTEM) عشان الاتصال بقاعدة البيانات Trusted_Connection
    $principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Limited

    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger `
        -Settings $settings -Principal $principal -Description 'خدمة كليفر للموبايل (API) — بتشتغل مع دخول ويندوز' | Out-Null
    Write-Ok "المهمة اتسجلت: $taskName"

    # ── ٣) الفايروول ─────────────────────────────────────────────────────
    Write-Step "فتح المنفذ $Port في الفايروول (شبكة محلية + تايل سكال)"
    Get-NetFirewallRule -DisplayName $firewallName -ErrorAction SilentlyContinue |
        Remove-NetFirewallRule -ErrorAction SilentlyContinue
    New-NetFirewallRule -DisplayName $firewallName -Direction Inbound -Action Allow `
        -Protocol TCP -LocalPort $Port -Profile Private, Domain `
        -Description 'كليفر — خدمة الموبايل' | Out-Null
    Write-Ok "قاعدة الفايروول اتضافت (Private + Domain)"

    # ── ٤) تشغيل الخدمة والتحقق ──────────────────────────────────────────
    Write-Step 'تشغيل الخدمة والتأكد إنها بترد'
    Start-ScheduledTask -TaskName $taskName
    $healthy = $false
    for ($i = 0; $i -lt 20; $i++) {
        Start-Sleep -Seconds 2
        try {
            $resp = Invoke-WebRequest -Uri "http://127.0.0.1:$Port/api/health" -UseBasicParsing -TimeoutSec 3
            if ($resp.StatusCode -ge 200 -and $resp.StatusCode -lt 500) { $healthy = $true; break }
        } catch {
            if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -lt 500) { $healthy = $true; break }
        }
    }
    if ($healthy) {
        Write-Ok 'الخدمة ردّت على /api/health'
    } else {
        Write-Warn2 'الخدمة لسه ما ردّتش. شوف سجل المهمة في Task Scheduler، أو شغّل الخدمة يدويًا للتشخيص.'
    }

    # ── ٥) العناوين وخطوات أول دخول ──────────────────────────────────────
    Write-Step 'العناوين اللي تتكتب في التطبيق'
    $addresses = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' }

    $tailscale = $addresses | Where-Object { $_.IPAddress -match '^100\.(6[4-9]|[7-9][0-9]|1[01][0-9]|12[0-7])\.' }
    $lan = $addresses | Where-Object { $_.IPAddress -notmatch '^100\.(6[4-9]|[7-9][0-9]|1[01][0-9]|12[0-7])\.' }

    if ($tailscale) {
        foreach ($a in $tailscale) { Write-Host "    تايل سكال: http://$($a.IPAddress):$Port" -ForegroundColor Green }
    } else {
        Write-Warn2 'مفيش عنوان تايل سكال — لو عايز الموبايل يوصل من بره المحل، نزّل Tailscale على الجهاز وسجّل الدخول.'
    }
    if ($lan) {
        foreach ($a in $lan) { Write-Host "    الشبكة المحلية: http://$($a.IPAddress):$Port" -ForegroundColor Green }
    } else {
        Write-Warn2 'مفيش عنوان شبكة محلية — الجهاز مش متصل بشبكة.'
    }

    Write-Step 'خطوات أول دخول من الموبايل'
    Write-Host '    1) نزّل تطبيق كليفر وثبّته.'
    Write-Host "    2) اكتب العنوان من اللي فوق (مثال: http://<العنوان>:$Port) واضغط «اختبار الاتصال»."
    Write-Host '    3) اختار اسمك واكتب الرقم السري/كلمة المرور، واضغط «دخول».'
    Write-Host '    4) لو الموبايل مش على نفس الواي فاي، استخدم عنوان تايل سكال.'
    Write-Host ''
    Write-Host '    ملاحظة: قاعدة البيانات لازم تكون متصلة من برنامج الكمبيوتر (SQL Server).' -ForegroundColor Yellow
    Write-Host '    أول تشغيل لبرنامج الكمبيوتر هو اللي بيطبّق تحديثات قاعدة البيانات.' -ForegroundColor Yellow
}
finally {
    if (Test-Path $work) { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
}

Write-Host "`nتم التنصيب." -ForegroundColor Green
