@echo off
setlocal
set "YOVI_SETUP_LOCAL=%~dp0YOVI-Market-2.1.0-Setup.exe"
powershell.exe -NoLogo -NoProfile -Command ^
 "$ErrorActionPreference = 'Stop';" ^
 "$release = 'https://github.com/dragovm212/YOVI-Market/releases/download/v2.1.0/YOVI-Market-2.1.0-Setup.exe';" ^
 "$info = Invoke-RestMethod -Uri 'https://api.github.com/repos/dragovm212/YOVI-Market/releases/tags/v2.1.0';" ^
 "$asset = $info.assets | Where-Object { $_.name -eq 'YOVI-Market-2.1.0-Setup.exe' } | Select-Object -First 1;" ^
 "if ($asset.digest -notmatch '^sha256:[0-9a-f]{64}
 "$temp = Join-Path ([IO.Path]::GetTempPath()) ('YOVI-Market-' + [guid]::NewGuid());" ^
 "try {" ^
 "  [void](New-Item -ItemType Directory -Path $temp);" ^
 "  $setup = Join-Path $temp 'YOVI-Market-2.1.0-Setup.exe';" ^
 "  if (Test-Path -LiteralPath $env:YOVI_SETUP_LOCAL -PathType Leaf) { Copy-Item -LiteralPath $env:YOVI_SETUP_LOCAL -Destination $setup } else { Write-Host 'Descargando YOVI Market...'; Invoke-WebRequest -UseBasicParsing -Uri $release -OutFile $setup };" ^
 "  $sha = [Security.Cryptography.SHA256]::Create();" ^
 "  $stream = [IO.File]::OpenRead($setup);" ^
 "  try { $hash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') } finally { $stream.Dispose(); $sha.Dispose() };" ^
 "  if ($hash -ne $expectedHash) { throw 'El instalador no coincide con la version 2.1.0 publicada.' };" ^
 "  $key = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';" ^
 "  $paths = @(('HKLM:\' + $key), ('HKLM:\' + $key.Replace('SOFTWARE\', 'SOFTWARE\WOW6432Node\')), ('HKCU:\' + $key));" ^
 "  $runtime = Get-ItemProperty -LiteralPath $paths -Name pv -ErrorAction SilentlyContinue | Where-Object { $_.pv -and $_.pv -ne '0.0.0.0' };" ^
 "  if (-not $runtime) {" ^
 "    Write-Host 'Instalando Microsoft Edge WebView2 Runtime...';" ^
 "    $webview = Join-Path $temp 'MicrosoftEdgeWebview2Setup.exe';" ^
 "    Invoke-WebRequest -UseBasicParsing -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $webview;" ^
 "    $signature = Get-AuthenticodeSignature -LiteralPath $webview;" ^
 "    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation(?:,|$)') { throw 'La firma del instalador de WebView2 no es valida.' };" ^
 "    $process = Start-Process -FilePath $webview -ArgumentList '/silent', '/install' -Wait -PassThru;" ^
 "    if ($process.ExitCode -ne 0) { throw ('Error al instalar WebView2. Codigo: ' + $process.ExitCode) };" ^
 "  };" ^
 "  Write-Host 'Abriendo el asistente de YOVI Market...';" ^
 "  $process = Start-Process -FilePath $setup -Wait -PassThru;" ^
 "  exit $process.ExitCode;" ^
 "} catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }" ^
 "finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue } }"
set "YOVI_RESULT=%ERRORLEVEL%"
if not "%YOVI_RESULT%"=="0" (
    echo La instalacion no termino. Codigo: %YOVI_RESULT%
    pause
)
exit /b %YOVI_RESULT%
) { throw 'No se pudo verificar la publicacion oficial de YOVI Market 2.1.0.' };" ^
 "$expectedHash = $asset.digest.Substring(7);" ^
 "$temp = Join-Path ([IO.Path]::GetTempPath()) ('YOVI-Market-' + [guid]::NewGuid());" ^
 "try {" ^
 "  [void](New-Item -ItemType Directory -Path $temp);" ^
 "  $setup = Join-Path $temp 'YOVI-Market-2.1.0-Setup.exe';" ^
 "  if (Test-Path -LiteralPath $env:YOVI_SETUP_LOCAL -PathType Leaf) { Copy-Item -LiteralPath $env:YOVI_SETUP_LOCAL -Destination $setup } else { Write-Host 'Descargando YOVI Market...'; Invoke-WebRequest -UseBasicParsing -Uri $release -OutFile $setup };" ^
 "  $sha = [Security.Cryptography.SHA256]::Create();" ^
 "  $stream = [IO.File]::OpenRead($setup);" ^
 "  try { $hash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') } finally { $stream.Dispose(); $sha.Dispose() };" ^
 "  if ($hash -ne $expectedHash) { throw 'El instalador no coincide con la version 2.1.0 publicada.' };" ^
 "  $key = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';" ^
 "  $paths = @(('HKLM:\' + $key), ('HKLM:\' + $key.Replace('SOFTWARE\', 'SOFTWARE\WOW6432Node\')), ('HKCU:\' + $key));" ^
 "  $runtime = Get-ItemProperty -LiteralPath $paths -Name pv -ErrorAction SilentlyContinue | Where-Object { $_.pv -and $_.pv -ne '0.0.0.0' };" ^
 "  if (-not $runtime) {" ^
 "    Write-Host 'Instalando Microsoft Edge WebView2 Runtime...';" ^
 "    $webview = Join-Path $temp 'MicrosoftEdgeWebview2Setup.exe';" ^
 "    Invoke-WebRequest -UseBasicParsing -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $webview;" ^
 "    $signature = Get-AuthenticodeSignature -LiteralPath $webview;" ^
 "    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation(?:,|$)') { throw 'La firma del instalador de WebView2 no es valida.' };" ^
 "    $process = Start-Process -FilePath $webview -ArgumentList '/silent', '/install' -Wait -PassThru;" ^
 "    if ($process.ExitCode -ne 0) { throw ('Error al instalar WebView2. Codigo: ' + $process.ExitCode) };" ^
 "  };" ^
 "  Write-Host 'Abriendo el asistente de YOVI Market...';" ^
 "  $process = Start-Process -FilePath $setup -Wait -PassThru;" ^
 "  exit $process.ExitCode;" ^
 "} catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }" ^
 "finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue } }"
set "YOVI_RESULT=%ERRORLEVEL%"
if not "%YOVI_RESULT%"=="0" (
    echo La instalacion no termino. Codigo: %YOVI_RESULT%
    pause
)
exit /b %YOVI_RESULT%
