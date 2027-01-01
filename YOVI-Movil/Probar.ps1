param(
    [string]$Studio="$env:ProgramFiles\Android\Android Studio",
    [string]$Sdk="$env:USERPROFILE\AppData\Local\Android\Sdk"
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$folder=Join-Path $root "work\yovi-etapa7"
$null=New-Item -Path $folder -ItemType Directory -Force
$env:JAVA_HOME="$Studio\jbr"
$env:PATH="$env:JAVA_HOME\bin;$env:PATH"
$env:TEMP=$folder
$env:TMP=$folder
$env:YOVI_GEMINI_API_KEY=$null
$dotnet="dotnet.exe"
if (Test-Path "$env:USERPROFILE\.dotnet\dotnet.exe") { $dotnet="$env:USERPROFILE\.dotnet\dotnet.exe" }
& "$PSScriptRoot\pruebas\Preparar.ps1" -Sdk $Sdk -Destino "$folder\phone-tests" -JavaHome $env:JAVA_HOME
$asm="$Studio\plugins\android\lib\asm-9.9.jar"
$platform="$Sdk\platforms\android-37.0\android.jar"
$source="$PSScriptRoot\app\src\main\java\pe\yovi\market"
$null=New-Item -ItemType Directory -Force -Path "$folder\mocks","$folder\screen-app"
$java=(Get-ChildItem $source -Filter "*.java").FullName
# El único identificador de recurso de la pantalla simulada es el logo.
[IO.File]::WriteAllText("$folder\mocks\R.java","package pe.yovi.market; final class R { static class drawable { static final int yovi_logo=1; } }")
& javac -J-XX:ActiveProcessorCount=2 --release 17 -encoding UTF-8 -cp $platform -d "$folder\screen-app" @java "$folder\mocks\R.java"
if($LASTEXITCODE){throw 'No se pudo compilar la interfaz.'}
& javac -J-XX:ActiveProcessorCount=2 --release 17 -encoding UTF-8 -cp $asm -d "$folder\screens" "$PSScriptRoot\pruebas\ScreenTest.java" "$PSScriptRoot\pruebas\OwnerScreenTest.java"
if($LASTEXITCODE){throw 'No se pudieron compilar las pruebas de pantallas.'}
& java -XX:ActiveProcessorCount=2 -cp "$asm;$folder\screens" OwnerScreenTest "$folder\screen-app" "$folder\phone-tests" $platform
if($LASTEXITCODE){throw 'Falló la prueba de pantallas.'}
& $dotnet build "$root\tests\LanSmoke\LanSmoke.csproj" -c Release --artifacts-path "$folder\lanbuild" -m:1 -p:UseSharedCompilation=false -v:q
if($LASTEXITCODE){throw 'No se pudo compilar el servidor temporal.'}
& $dotnet "$folder\lanbuild\bin\LanSmoke\release\MiniMarket.LanSmoke.dll" --mobile "$folder\phone-tests"
if($LASTEXITCODE){throw 'Falló la integración con la principal.'}
