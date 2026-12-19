@echo off
setlocal
powershell.exe -NoProfile -Command ^
 "$ErrorActionPreference = 'Stop';" ^
 "$key = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';" ^
 "$paths = @(('HKLM:\' + $key), ('HKLM:\' + $key.Replace('SOFTWARE\', 'SOFTWARE\WOW6432Node\')), ('HKCU:\' + $key));" ^
 "$runtime = Get-ItemProperty -LiteralPath $paths -Name pv -ErrorAction SilentlyContinue | Where-Object { $_.pv -and $_.pv -ne '0.0.0.0' };" ^
 "if ($runtime) { Write-Host 'WebView2 Evergreen ya esta instalado.'; exit 0 };" ^
 "$installer = Join-Path ([IO.Path]::GetTempPath()) ('WebView2-' + [guid]::NewGuid() + '.exe');" ^
 "try {" ^
 "  Write-Host 'Descargando WebView2 Evergreen desde Microsoft...';" ^
 "  Invoke-WebRequest -UseBasicParsing -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $installer;" ^
 "  $signature = Get-AuthenticodeSignature -LiteralPath $installer;" ^
 "  if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation(?:,|$)') { throw 'La firma del instalador de Microsoft no es valida.' };" ^
 "  Write-Host 'Instalando WebView2 Evergreen...';" ^
 "  $process = Start-Process -FilePath $installer -ArgumentList '/silent', '/install' -Wait -PassThru;" ^
 "  if ($process.ExitCode -ne 0) { throw ('WebView2 devolvio el codigo ' + $process.ExitCode) };" ^
 "  Write-Host 'WebView2 Evergreen instalado.';" ^
 "} catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }" ^
 "finally { Remove-Item -LiteralPath $installer -Force -ErrorAction SilentlyContinue }"
set "YOVI_RESULT=%ERRORLEVEL%"
pause
exit /b %YOVI_RESULT%
