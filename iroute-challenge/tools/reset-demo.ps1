[CmdletBinding()]
param(
    [switch]$DryRunOnly
)

$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)
[Console]::OutputEncoding = $utf8
$OutputEncoding = $utf8

$TargetFileName = 'transactions_31072026.csv'
$ExpectedTransactionCount = 9960
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$MaintenanceProject = Join-Path $ProjectRoot 'tools\iRouteMaintenance\iRouteMaintenance.csproj'
$InputFile = Join-Path $ProjectRoot "input\$TargetFileName"
$BackendUrl = 'http://localhost:5000'

function Invoke-Maintenance {
    param([string[]]$Arguments)

    $output = & dotnet run --configuration Release --project $MaintenanceProject -- @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "iRouteMaintenance finalizó con código $LASTEXITCODE.`n$($output -join [Environment]::NewLine)"
    }

    return @($output)
}

function Get-DatabaseCounts {
    $settingsPath = Join-Path $ProjectRoot 'backend\iRouteApi\appsettings.json'
    if (-not (Test-Path -LiteralPath $settingsPath)) {
        throw 'No se encontró la configuración local del backend para realizar la verificación de solo lectura.'
    }

    $settings = Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
    $parts = @{}
    foreach ($segment in ($settings.ConnectionStrings.DefaultConnection -split ';')) {
        $pair = $segment -split '=', 2
        if ($pair.Count -eq 2) {
            $parts[$pair[0].Trim()] = $pair[1].Trim()
        }
    }

    $server = $parts['Server']
    $database = $parts['Database']
    $user = if ($parts.ContainsKey('User')) { $parts['User'] } else { $parts['User Id'] }
    $password = if ($parts.ContainsKey('Password')) { $parts['Password'] } else { $parts['Pwd'] }
    if ([string]::IsNullOrWhiteSpace($server) -or [string]::IsNullOrWhiteSpace($database) -or [string]::IsNullOrWhiteSpace($user) -or [string]::IsNullOrWhiteSpace($password)) {
        throw 'La configuración local de MySQL está incompleta.'
    }

    $mysql = 'C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe'
    if (-not (Test-Path -LiteralPath $mysql)) {
        $mysqlCommand = Get-Command mysql.exe -ErrorAction SilentlyContinue
        if ($null -eq $mysqlCommand) {
            throw 'No se encontró el cliente local de MySQL para la verificación de solo lectura.'
        }
        $mysql = $mysqlCommand.Source
    }

    $previousPassword = $env:MYSQL_PWD
    try {
        $env:MYSQL_PWD = $password
        $sql = 'SELECT CONCAT((SELECT COUNT(*) FROM ProcessedFiles), ''|'', (SELECT COUNT(*) FROM Transactions), ''|'', (SELECT COUNT(*) FROM __EFMigrationsHistory));'
        $output = & $mysql --batch --skip-column-names --host=$server --user=$user --database=$database --execute=$sql 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw 'No se pudieron consultar los conteos de MySQL.'
        }
    }
    finally {
        if ($null -eq $previousPassword) {
            Remove-Item Env:MYSQL_PWD -ErrorAction SilentlyContinue
        }
        else {
            $env:MYSQL_PWD = $previousPassword
        }
    }

    $values = ($output | Select-Object -Last 1).Split('|')
    if ($values.Count -ne 3) {
        throw 'La verificación de MySQL devolvió un formato inesperado.'
    }

    return [pscustomobject]@{
        ProcessedFiles = [int]$values[0]
        Transactions = [int]$values[1]
        Migrations = [int]$values[2]
    }
}

function Get-GitStatusSnapshot {
    return ((& git -C $ProjectRoot status --porcelain) -join "`n")
}

function Assert-BackendAvailable {
    try {
        $null = Invoke-RestMethod -Uri "$BackendUrl/files" -Method Get -TimeoutSec 10
    }
    catch {
        throw 'El backend no está disponible en http://localhost:5000. Inícialo antes de reiniciar la demostración.'
    }
}

function Assert-PostResetState {
    param(
        [string]$ExpectedHash,
        [int]$ExpectedMigrations,
        [string]$ExpectedGitStatus
    )

    $counts = Get-DatabaseCounts
    if ($counts.ProcessedFiles -ne 0 -or $counts.Transactions -ne 0) {
        throw "La base no quedó vacía. ProcessedFiles=$($counts.ProcessedFiles), Transactions=$($counts.Transactions)."
    }
    if ($counts.Migrations -ne $ExpectedMigrations) {
        throw 'El historial de migraciones cambió inesperadamente.'
    }
    if (-not (Test-Path -LiteralPath $InputFile)) {
        throw 'El CSV físico ya no existe en input.'
    }
    if ((Get-FileHash -LiteralPath $InputFile -Algorithm SHA256).Hash -ne $ExpectedHash) {
        throw 'El CSV físico cambió inesperadamente.'
    }

    $history = @(Invoke-RestMethod -Uri "$BackendUrl/files" -Method Get -TimeoutSec 10)
    if ($history.Count -ne 0) {
        throw 'GET /files no devolvió una lista vacía después del reinicio.'
    }
    $available = @(Invoke-RestMethod -Uri "$BackendUrl/files/available" -Method Get -TimeoutSec 10)
    if (@($available | Where-Object { $_.fileName -eq $TargetFileName }).Count -ne 1) {
        throw "GET /files/available no contiene $TargetFileName."
    }
    if ((Get-GitStatusSnapshot) -ne $ExpectedGitStatus) {
        throw 'El estado de Git cambió durante el reinicio.'
    }
}

if (-not (Test-Path -LiteralPath $MaintenanceProject)) {
    throw 'No se encontró tools/iRouteMaintenance. No se realizará ninguna acción.'
}
if (-not (Test-Path -LiteralPath $InputFile)) {
    throw "No existe el CSV físico esperado: $TargetFileName."
}

Assert-BackendAvailable
$initialHash = (Get-FileHash -LiteralPath $InputFile -Algorithm SHA256).Hash
$initialCounts = Get-DatabaseCounts
$initialGitStatus = Get-GitStatusSnapshot

Write-Host "`niRoute: reinicio seguro de demostración" -ForegroundColor Cyan
Write-Host "Proyecto: $ProjectRoot"
Write-Host "CSV conservado: $TargetFileName" -ForegroundColor Green

$listOutput = Invoke-Maintenance @('list')
Write-Host "`nProcesamientos registrados:"
$listOutput | ForEach-Object { Write-Host $_ }

$records = @()
foreach ($line in $listOutput) {
    if ($line -match '^ID:\s*(\d+)\s*\|\s*Archivo:\s*([^|]+)\|.*Transacciones:\s*(\d+)\s*\|') {
        $records += [pscustomobject]@{
            Id = [int]$matches[1]
            FileName = $matches[2].Trim()
            RelatedTransactions = [int]$matches[3]
        }
    }
}

$otherRecords = @($records | Where-Object { $_.FileName -ne $TargetFileName })
if ($otherRecords.Count -gt 0) {
    throw 'Se encontraron procesamientos de otros archivos. Se cancela el reinicio para protegerlos.'
}

$targetRecords = @($records | Where-Object { $_.FileName -eq $TargetFileName })
if ($targetRecords.Count -ne 1) {
    throw "Se esperaba exactamente un procesamiento para $TargetFileName y se encontraron $($targetRecords.Count)."
}
if ($targetRecords[0].RelatedTransactions -ne $ExpectedTransactionCount) {
    throw "El procesamiento encontrado no tiene las $ExpectedTransactionCount transacciones esperadas."
}

Write-Host "`nVerificación previa:" -ForegroundColor Cyan
Write-Host "ID encontrado: $($targetRecords[0].Id)"
Write-Host "Archivo: $($targetRecords[0].FileName)"
Write-Host "Transacciones relacionadas: $($targetRecords[0].RelatedTransactions)"
Write-Host 'CSV físico: existe en input y se conservará.' -ForegroundColor Green
Write-Host "Cambios previstos: se eliminarían ProcessedFiles.Id=$($targetRecords[0].Id) y sus $ExpectedTransactionCount transacciones; no se eliminará ningún archivo físico."

Write-Host "`nDry-run obligatorio:" -ForegroundColor Yellow
$dryRunOutput = Invoke-Maintenance @('reset-file', '--file', $TargetFileName)
$dryRunOutput | ForEach-Object { Write-Host $_ }

if ($DryRunOnly) {
    $finalCounts = Get-DatabaseCounts
    if ($finalCounts.ProcessedFiles -ne $initialCounts.ProcessedFiles -or $finalCounts.Transactions -ne $initialCounts.Transactions -or $finalCounts.Migrations -ne $initialCounts.Migrations) {
        throw 'El modo DryRunOnly detectó un cambio inesperado en MySQL.'
    }
    if ((Get-FileHash -LiteralPath $InputFile -Algorithm SHA256).Hash -ne $initialHash) {
        throw 'El modo DryRunOnly detectó un cambio inesperado en el CSV.'
    }
    if ((Get-GitStatusSnapshot) -ne $initialGitStatus) {
        throw 'El modo DryRunOnly detectó un cambio inesperado en Git.'
    }

    Write-Host "`nDry-run completado: no se ejecutó --execute ni se modificó ningún dato." -ForegroundColor Green
    exit 0
}

Write-Host "`nSe eliminarán únicamente el procesamiento indicado y sus $ExpectedTransactionCount transacciones. El CSV físico se conservará." -ForegroundColor Yellow
$confirmation = Read-Host "Escriba exactamente CONFIRMAR $TargetFileName para continuar"
if ($confirmation -cne "CONFIRMAR $TargetFileName") {
    throw 'Confirmación incorrecta. No se realizó ningún cambio.'
}

Write-Host 'La herramienta solicitará una segunda confirmación independiente antes de eliminar.' -ForegroundColor Yellow
& dotnet run --configuration Release --project $MaintenanceProject -- reset-file --file $TargetFileName --execute
if ($LASTEXITCODE -ne 0) {
    throw "iRouteMaintenance no completó el reinicio (código $LASTEXITCODE)."
}

Assert-PostResetState -ExpectedHash $initialHash -ExpectedMigrations $initialCounts.Migrations -ExpectedGitStatus $initialGitStatus
Write-Host "`niRoute quedó listo para una nueva demostración." -ForegroundColor Green
Write-Host 'No pulses Procesar hasta comenzar la presentación.' -ForegroundColor Yellow
