@echo off
setlocal
title YOVI Market - Prueba de red local
cd /d "%~dp0.."
set "DOTNET=dotnet.exe"
if exist "%USERPROFILE%\.dotnet\dotnet.exe" set "DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
set "BUILD=%CD%\work\yovi-etapa6\lanbuild"
set "YOVI_GEMINI_API_KEY="
echo Probando cajas con datos ficticios en esta PC. No se usa la impresora.
"%DOTNET%" build tests\LanSmoke\LanSmoke.csproj -c Release --artifacts-path "%BUILD%" -m:1 -v:q
if errorlevel 1 goto failed
"%DOTNET%" "%BUILD%\bin\LanSmoke\release\MiniMarket.LanSmoke.dll"
if errorlevel 1 goto failed
echo Prueba completada correctamente.
if /i not "%~1"=="-Comprobar" pause
exit /b 0
:failed
echo La prueba no termino. Revisa el mensaje anterior.
if /i not "%~1"=="-Comprobar" pause
exit /b 1
