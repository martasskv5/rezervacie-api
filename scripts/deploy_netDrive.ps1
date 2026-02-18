# --- Konfigurácia ---
$sourcePath = ".\bin\Release\net10.0\publish"  # Cesta k vášmu publish výstupu
$destinationPath = "W:\rezervacie-api"
$logPath = "$env:TEMP\rezervacie-api_deploy_log.txt"

$SSH_HOST = "ubuntu-server-24"
$remoteUser = $Env:UserName
# Check if pageant is running and assume keys are loaded
$pageantProcess = Get-Process -Name "pageant" -ErrorAction SilentlyContinue
if ($null -eq $pageantProcess) {
    Write-Host "Pageant is not running. Starting pageant..."
    # Start-Process "C:\Path\To\pageant.exe"
    # Start-Sleep -Seconds 5 # Wait for pageant to start
    return
} else {
    Write-Host "Pageant is already running."
}

$pscpPath = where.exe pscp.exe
$plinkPath = where.exe plink.exe

if ($null -eq $pscpPath) {
    Write-Host "pscp.exe not found in PATH. Please install PuTTY and ensure pscp.exe is accessible."
    return
}

if ($null -eq $plinkPath) {
    Write-Host "plink.exe not found in PATH. Please install PuTTY and ensure plink.exe is accessible."
    return
}

# 1. Spustenie Publish procesu
Write-Host "Vytváram publish balík..." -ForegroundColor Cyan
dotnet publish --configuration Release

# 2. Inteligentné kopírovanie pomocou Robocopy s filtrami
# /XO  - Exclude Older: Preskočí súbory, ktoré sú na serveri novšie (ochrana)
# /FFT - Používa 2-sekundovú toleranciu (kritické pre sieťové disky W:)
# /R:0 - Žiadne retries (ak je súbor zamknutý aplikáciou, hneď zlyhá, čo je správne)
Write-Host "Nasadzujem zmenené súbory na server..." -ForegroundColor Cyan

# Robocopy s prepínačom /XO a /FFT zvyčajne stačí, 
# ak build server nemení časovú pečiatku u nezmenených DLL.
robocopy $sourcePath $destinationPath /E /XO /FFT /R:2 /W:5 /NP /TEE /LOG:$logPath

& $plinkPath -batch ${remoteUser}@${SSH_HOST} "sudo systemctl restart rezervacie-api.service"

# 3. Kontrola zamknutých súborov
if ($LASTEXITCODE -ge 8) {
    Write-Error "Niektoré súbory (pravdepodobne DLL) sú zamknuté bežiacim procesom na serveri."
    Write-Host "TIP: Pred nasadením zastavte App Pool alebo použite app_offline.htm" -ForegroundColor Yellow
} else {
    Write-Host "Nasadenie dokončené úspešne!" -ForegroundColor Green
}