@echo off
setlocal
title YOVI Market - Prueba local de ventas, caja, combos y devoluciones
cd /d "%~dp0.."
set "BUILD=%CD%\work\yovi-etapa6\build"
set "DEMO=%BUILD%\bin\PresentationDemo\release\PresentationDemo.dll"
set "DOTNET=dotnet.exe"
if exist "%USERPROFILE%\.dotnet\dotnet.exe" set "DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
if not exist "%DEMO%" (
  "%DOTNET%" build tests\PresentationDemo\PresentationDemo.csproj -c Release --artifacts-path "%BUILD%" -m:1
  if errorlevel 1 goto failed
)
"%DOTNET%" "%DEMO%" %*
if errorlevel 1 (
  goto failed
)
exit /b 0
:failed
echo No se pudo abrir la prueba. Revisa el mensaje anterior.
pause
exit /b 1
