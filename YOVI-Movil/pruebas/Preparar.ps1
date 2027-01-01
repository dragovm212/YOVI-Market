param(
    [string]$Sdk="$env:USERPROFILE\AppData\Local\Android\Sdk",
    [string]$Destino="$PSScriptRoot\..\build\tests",
    [string]$JavaHome="$env:ProgramFiles\Android\Android Studio\jbr"
)
$ErrorActionPreference='Stop'
$carpeta=New-Item -ItemType Directory -Force -Path $Destino
$json=New-Item -ItemType Directory -Force -Path "$Destino\json"
# Solo en la JVM de prueba se usan las fuentes de JSON del SDK sin las anotaciones de Android.
Get-ChildItem "$Sdk\sources\android-37.0\org\json" -Filter '*.java' | ForEach-Object {
    $source=[IO.File]::ReadAllText($_.FullName) -replace '(?m)^import (static )?(android|libcore)\..*;','' -replace '@SystemApi\(client = MODULE_LIBRARIES\)|@UnsupportedAppUsage|@NonNull|@Nullable',''
    [IO.File]::WriteAllText((Join-Path $json.FullName $_.Name),$source,[Text.UTF8Encoding]::new($false))
}
$java="$PSScriptRoot\..\app\src\main\java\pe\yovi\market"
$sources=(Get-ChildItem $json.FullName -Filter '*.java').FullName
& "$JavaHome\bin\javac.exe" -J-XX:ActiveProcessorCount=2 --release 17 -encoding UTF-8 -d $carpeta.FullName @sources "$java\LocalApi.java" "$java\Summary.java" "$PSScriptRoot\MobileTest.java"
if ($LASTEXITCODE) { throw 'No se pudo preparar el cliente de prueba.' }
