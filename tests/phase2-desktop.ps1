param(
    [string]$Executable = 'work/phase2-publish/MiniMarket.Desktop.exe',
    [string]$DotnetRoot = "$env:USERPROFILE/.dotnet",
    [switch]$VerifyDevices
)

$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path $Executable).Path
$folder = (New-Item -ItemType Directory -Path "work/desktop-smoke-$([guid]::NewGuid().ToString('N'))").FullName
$database = Join-Path $folder 'test.db'
$oldSettings = $env:StorageSettingsFile
$oldDotnet = $env:DOTNET_ROOT
$env:StorageSettingsFile = Join-Path $folder 'settings.json'
[IO.File]::WriteAllBytes($database, [byte[]]@())
@{ databasePath = $database } | ConvertTo-Json | Set-Content $env:StorageSettingsFile -Encoding utf8
$env:DOTNET_ROOT = $DotnetRoot
$app = $null
try {
    $app = Start-Process $exe -PassThru
    $windowOpened = $false
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        $app.Refresh()
        if ($app.HasExited) { break }
        if ($app.MainWindowTitle -eq 'YOVI Market') {
            try {
                $response = Invoke-WebRequest 'http://127.0.0.1:17836/api/health' -SkipHttpErrorCheck -TimeoutSec 1
                if ($response.StatusCode -eq 403 -and ((Get-Item $database).Length -gt 0)) {
                    Add-Type -AssemblyName UIAutomationClient
                    $window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
                    $document = [Windows.Automation.PropertyCondition]::new(
                        [Windows.Automation.AutomationElement]::ControlTypeProperty,
                        [Windows.Automation.ControlType]::Document)
                    $webContents = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $document)
                    if ($webContents -and $webContents.Current.Name -match 'Punto de venta') {
                        if ($VerifyDevices) {
                            $elements = $webContents.FindAll([Windows.Automation.TreeScope]::Descendants,
                                [Windows.Automation.Condition]::TrueCondition)
                            $names = @($elements | ForEach-Object { $_.Current.Name })
                            $scanner = $names | Where-Object { $_ -match '^Escáner: (Registra|Windows)' }
                            $printer = $names | Where-Object { $_ -match '^Impresora: ' -and $_ -notmatch 'no respondió' }
                            if (!$scanner -or !$printer) {
                                Start-Sleep -Milliseconds 250
                                continue
                            }
                        }
                        $windowOpened = $true
                        break
                    }
                }
            } catch { }
        }
        Start-Sleep -Milliseconds 250
    }
    if (!$windowOpened) { throw 'No se confirmó la ventana con el POS cargado y la API protegida.' }

    $second = Start-Process $exe -PassThru
    if (!$second.WaitForExit(5000) -or $app.HasExited) {
        if (!$second.HasExited) { Stop-Process -Id $second.Id }
        throw 'La segunda instancia debía devolver el foco a la primera.'
    }
    'Correcto: ventana WinForms, POS en WebView2, API protegida, SQLite aislado e instancia única.'
    if ($VerifyDevices) { 'Correcto: WebView2 recibió el estado local de impresora y escáner.' }
} finally {
    if ($app -and !$app.HasExited) {
        $null = $app.CloseMainWindow()
        if (!$app.WaitForExit(6000)) { Stop-Process -Id $app.Id }
    }
    $env:DOTNET_ROOT = $oldDotnet
    $env:StorageSettingsFile = $oldSettings
}
