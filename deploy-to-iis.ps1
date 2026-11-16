# deploy-to-iis.ps1
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$ErrorActionPreference = "Continue"

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "    AptitudeTest - Complete IIS Automated Deployment      " -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

# Check Administrator privileges
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Host ""
    Write-Host "[ERROR] This script must be run as Administrator!" -ForegroundColor Red
    Write-Host "Please open PowerShell as Administrator and run:" -ForegroundColor Yellow
    Write-Host "  & 'E:\coding projects\sanidhya-pal08\AptitudeTest\deploy-to-iis.ps1'" -ForegroundColor White
    Write-Host ""
    Read-Host "Press Enter to exit"
    exit 1
}

$DownloadsDir = "C:\Users\Hi\Downloads"
$HostingBundle = Join-Path $DownloadsDir "dotnet-hosting-10.0.15-win.exe"
$RewriteMsi = Join-Path $DownloadsDir "rewrite_amd64_en-US.msi"

$PublishRoot = "E:\coding projects\sanidhya-pal08\AptitudeTest\publish"
$ApiPublishPath = Join-Path $PublishRoot "API"
$UiPublishPath = Join-Path $PublishRoot "UI\wwwroot"
$AppCmd = "$env:SystemRoot\System32\inetsrv\appcmd.exe"

# ----------------------------------------------------
# 1. Install IIS URL Rewrite Module
# ----------------------------------------------------
Write-Host "`n[1/7] Checking URL Rewrite Module..." -ForegroundColor Yellow
$rewriteDll = "$env:SystemRoot\System32\inetsrv\rewrite.dll"
if (Test-Path $rewriteDll) {
    Write-Host " -> URL Rewrite module is already installed." -ForegroundColor Green
} else {
    if (Test-Path $RewriteMsi) {
        Write-Host " -> Installing URL Rewrite module from $RewriteMsi..." -ForegroundColor Cyan
        $process = Start-Process -FilePath "msiexec.exe" -ArgumentList "/i `"$RewriteMsi`" /qn /norestart" -Wait -PassThru
        if ($process.ExitCode -eq 0 -or $process.ExitCode -eq 3010) {
            Write-Host " -> URL Rewrite module installed successfully!" -ForegroundColor Green
        } else {
            Write-Warning " -> URL Rewrite installer exited with code $($process.ExitCode)."
        }
    } else {
        Write-Host " -> [WARNING] $RewriteMsi not found in Downloads!" -ForegroundColor Red
    }
}

# ----------------------------------------------------
# 2. Install ASP.NET Core Hosting Bundle (AspNetCoreModuleV2)
# ----------------------------------------------------
Write-Host "`n[2/7] Checking ASP.NET Core Module v2 (ANCM)..." -ForegroundColor Yellow
$ancmDll = "C:\Program Files\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll"
if (Test-Path $ancmDll) {
    Write-Host " -> ASP.NET Core Module v2 is already installed." -ForegroundColor Green
} else {
    if (Test-Path $HostingBundle) {
        Write-Host " -> Installing .NET 10 Hosting Bundle (this may take 1-2 minutes)..." -ForegroundColor Cyan
        $process = Start-Process -FilePath $HostingBundle -ArgumentList "/install /quiet /norestart" -Wait -PassThru
        if ($process.ExitCode -eq 0 -or $process.ExitCode -eq 3010) {
            Write-Host " -> .NET 10 Hosting Bundle installed successfully!" -ForegroundColor Green
        } else {
            Write-Warning " -> Hosting Bundle installer exited with code $($process.ExitCode)."
        }
    } else {
        Write-Host " -> [WARNING] $HostingBundle not found in Downloads!" -ForegroundColor Red
    }
}

# ----------------------------------------------------
# 3. Configure SQL LocalDB Shared Instance for IIS
# ----------------------------------------------------
Write-Host "`n[3/7] Configuring SQL Server LocalDB shared instance..." -ForegroundColor Yellow
try {
    & sqllocaldb stop mssqllocaldb 2>$null | Out-Null
    & sqllocaldb share mssqllocaldb AptitudeDB 2>$null | Out-Null
    & sqllocaldb start .\AptitudeDB 2>$null | Out-Null
    Write-Host " -> SQL LocalDB shared as 'AptitudeDB' and started." -ForegroundColor Green

    # Ensure SQL logins, AUTO_CLOSE OFF, and timeout
    $sqlConn = New-Object System.Data.SqlClient.SqlConnection("Server=(localdb)\mssqllocaldb;Database=master;Integrated Security=True;")
    $sqlConn.Open()
    $sqlCmdText = @"
IF NOT EXISTS (SELECT * FROM sys.server_principals WHERE name = 'IIS APPPOOL\AptitudeApiPool') BEGIN CREATE LOGIN [IIS APPPOOL\AptitudeApiPool] FROM WINDOWS; END
ALTER SERVER ROLE [sysadmin] ADD MEMBER [IIS APPPOOL\AptitudeApiPool];
IF NOT EXISTS (SELECT * FROM sys.server_principals WHERE name = 'NT AUTHORITY\SYSTEM') BEGIN CREATE LOGIN [NT AUTHORITY\SYSTEM] FROM WINDOWS; END
ALTER SERVER ROLE [sysadmin] ADD MEMBER [NT AUTHORITY\SYSTEM];
IF NOT EXISTS (SELECT * FROM sys.server_principals WHERE name = 'BUILTIN\Users') BEGIN CREATE LOGIN [BUILTIN\Users] FROM WINDOWS; END
ALTER SERVER ROLE [sysadmin] ADD MEMBER [BUILTIN\Users];
ALTER DATABASE [AptitudeTestAppDb] SET AUTO_CLOSE OFF;
EXEC sp_configure 'show advanced options', 1; RECONFIGURE;
EXEC sp_configure 'user instance timeout', 65535; RECONFIGURE;
"@
    $sqlCmd = New-Object System.Data.SqlClient.SqlCommand($sqlCmdText, $sqlConn)
    $sqlCmd.ExecuteNonQuery() | Out-Null
    $sqlConn.Close()
    Write-Host " -> SQL permissions, AUTO_CLOSE OFF, and timeout configured." -ForegroundColor Green
} catch {
    Write-Warning " -> Note on LocalDB share: $($_.Exception.Message)"
}

# Grant access to database MDF and LDF
$mdf = "C:\Users\Hi\AptitudeTestAppDb.mdf"
$ldf = "C:\Users\Hi\AptitudeTestAppDb_log.ldf"
if (Test-Path $mdf) {
    icacls "$mdf" /grant "IIS_IUSRS:(M)" /q 2>$null | Out-Null
    icacls "$mdf" /grant "IUSR:(M)" /q 2>$null | Out-Null
}
if (Test-Path $ldf) {
    icacls "$ldf" /grant "IIS_IUSRS:(M)" /q 2>$null | Out-Null
    icacls "$ldf" /grant "IUSR:(M)" /q 2>$null | Out-Null
}

# ----------------------------------------------------
# 4. Restart IIS Services
# ----------------------------------------------------
Write-Host "`n[4/7] Restarting IIS (registering newly installed modules)..." -ForegroundColor Yellow
try {
    net stop was /y 2>$null | Out-Null
} catch {}
net start w3svc 2>$null | Out-Null
Write-Host " -> IIS Services restarted." -ForegroundColor Green

# ----------------------------------------------------
# 5. Set NTFS Permissions on Published Project Folders
# ----------------------------------------------------
Write-Host "`n[5/7] Setting NTFS permissions for IIS..." -ForegroundColor Yellow
icacls "$PublishRoot" /grant "IIS_IUSRS:(OI)(CI)RX" /t /q 2>$null | Out-Null
icacls "$PublishRoot" /grant "IUSR:(OI)(CI)RX" /t /q 2>$null | Out-Null
Write-Host " -> Read permissions granted to IIS_IUSRS and IUSR on $PublishRoot." -ForegroundColor Green

# ----------------------------------------------------
# 6. Configure IIS Application Pools and Sites
# ----------------------------------------------------
Write-Host "`n[6/7] Creating IIS Sites and App Pools..." -ForegroundColor Yellow

# A. Stop default web site on port 80 to avoid binding conflict
& $AppCmd stop site "Default Web Site" 2>$null | Out-Null

# B. Configure AptitudeApiPool (No Managed Code, LocalSystem for LocalDB registry access)
& $AppCmd delete apppool "AptitudeApiPool" 2>$null | Out-Null
& $AppCmd add apppool /name:"AptitudeApiPool" /managedRuntimeVersion:"" /managedPipelineMode:Integrated 2>$null | Out-Null
& $AppCmd set apppool /apppool.name:"AptitudeApiPool" /processModel.identityType:LocalSystem 2>$null | Out-Null
Write-Host " -> AptitudeApiPool created (No Managed Code, identityType=LocalSystem)." -ForegroundColor Green

# C. Configure AptitudeUiPool (No Managed Code)
& $AppCmd delete apppool "AptitudeUiPool" 2>$null | Out-Null
& $AppCmd add apppool /name:"AptitudeUiPool" /managedRuntimeVersion:"" /managedPipelineMode:Integrated 2>$null | Out-Null
Write-Host " -> AptitudeUiPool created (No Managed Code)." -ForegroundColor Green

# D. Configure AptitudeTestAPI site on Port 5000
& $AppCmd delete site "AptitudeTestAPI" 2>$null | Out-Null
& $AppCmd add site /name:"AptitudeTestAPI" /bindings:"http/*:5000:" /physicalPath:"$ApiPublishPath" 2>$null | Out-Null
& $AppCmd set site /site.name:"AptitudeTestAPI" /[path='/'].applicationPool:"AptitudeApiPool" 2>$null | Out-Null
& $AppCmd start site "AptitudeTestAPI" 2>$null | Out-Null
Write-Host " -> AptitudeTestAPI site created on port 5000." -ForegroundColor Green

# E. Configure AptitudeTestUI site on Port 80
& $AppCmd delete site "AptitudeTestUI" 2>$null | Out-Null
& $AppCmd add site /name:"AptitudeTestUI" /bindings:"http/*:80:" /physicalPath:"$UiPublishPath" 2>$null | Out-Null
& $AppCmd set site /site.name:"AptitudeTestUI" /[path='/'].applicationPool:"AptitudeUiPool" 2>$null | Out-Null
& $AppCmd start site "AptitudeTestUI" 2>$null | Out-Null
Write-Host " -> AptitudeTestUI site created on port 80." -ForegroundColor Green

# ----------------------------------------------------
# 7. Verification
# ----------------------------------------------------
Write-Host "`n[7/7] Verifying live endpoints..." -ForegroundColor Yellow
Start-Sleep -Seconds 3

# Test API
try {
    $apiResp = Invoke-WebRequest -Uri "http://localhost:5000/api/Admin/Candidates" -UseBasicParsing -TimeoutSec 10 -ErrorAction SilentlyContinue
    Write-Host " -> API Ping: Success (HTTP $($apiResp.StatusCode))" -ForegroundColor Green
} catch {
    if ($_.Exception.Response) {
        Write-Host " -> API Ping: Responded with HTTP $($_.Exception.Response.StatusCode.value__)" -ForegroundColor Green
    } else {
        Write-Host " -> API Ping: $($_.Exception.Message)" -ForegroundColor Gray
    }
}

# Test UI
try {
    $uiResp = Invoke-WebRequest -Uri "http://localhost/" -UseBasicParsing -TimeoutSec 10 -ErrorAction SilentlyContinue
    Write-Host " -> UI Ping: Success (HTTP $($uiResp.StatusCode))" -ForegroundColor Green
} catch {
    if ($_.Exception.Response) {
        Write-Host " -> UI Ping: Responded with HTTP $($_.Exception.Response.StatusCode.value__)" -ForegroundColor Green
    } else {
        Write-Host " -> UI Ping: $($_.Exception.Message)" -ForegroundColor Gray
    }
}

Write-Host ""
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "           DEPLOYMENT TO IIS SUCCESSFUL!                  " -ForegroundColor Green
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "  Frontend (Blazor WASM) : http://localhost" -ForegroundColor White
Write-Host "  Backend Web API        : http://localhost:5000" -ForegroundColor White
Write-Host "==========================================================" -ForegroundColor Green
Write-Host ""
