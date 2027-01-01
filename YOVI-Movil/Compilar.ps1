[CmdletBinding()]
param(
    [string]$Studio="$env:ProgramFiles\Android\Android Studio",
    [string]$Sdk="$env:USERPROFILE\AppData\Local\Android\Sdk",
    [string]$Destino="$PSScriptRoot\build\local"
)
$ErrorActionPreference='Stop'
$java="$Studio\jbr\bin"
$tools="$Sdk\build-tools\36.0.0"
$platform="$Sdk\platforms\android-37.0\android.jar"
$src="$PSScriptRoot\app\src\main"
$build=Join-Path $Destino ("android-"+[Guid]::NewGuid().ToString("N").Substring(0,8))
$seal="$PSScriptRoot\.firma"
$null=New-Item -ItemType Directory -Path "$build\classes","$build\gen","$build\dex",$seal -Force
$env:ANDROID_USER_HOME="$build\.android"
$env:TEMP=$build
$env:TMP=$build
$flags=@('-Xmx768m','-XX:ActiveProcessorCount=3','-Dfile.encoding=UTF-8','--enable-native-access=ALL-UNNAMED')
function Assert-BuildStep([string]$name){
    if ($LASTEXITCODE -ne 0) { throw "Falló $name ($LASTEXITCODE)" }
}
$manifest=[IO.File]::ReadAllText("$src\AndroidManifest.xml").Replace('<manifest xmlns:android=', '<manifest package="pe.yovi.market" xmlns:android=')
[IO.File]::WriteAllText("$build\AndroidManifest.xml",$manifest,[Text.UTF8Encoding]::new($false))
& "$tools\aapt2.exe" compile --dir "$src\res" -o "$build\res.zip"
Assert-BuildStep 'recursos'
& "$tools\aapt2.exe" link -o "$build\base.apk" --manifest "$build\AndroidManifest.xml" --min-sdk-version 26 --target-sdk-version 36 --version-name 0.1.0 --version-code 1 --java "$build\gen" -I $platform "$build\res.zip"
Assert-BuildStep 'manifiesto'
$files=(Get-ChildItem "$src\java" -Filter '*.java' -Recurse).FullName
& "$java\javac.exe" -J-XX:ActiveProcessorCount=2 -encoding UTF-8 --release 17 -cp $platform -d "$build\classes" "$build\gen\pe\yovi\market\R.java" @files
Assert-BuildStep 'Java'
& "$java\jar.exe" cf "$build\app.jar" -C "$build\classes" pe
Assert-BuildStep 'jar'
& "$java\java.exe" @flags -cp "$Studio\plugins\android\lib\r8.jar" com.android.tools.r8.D8 --release --min-api 26 --lib $platform --output "$build\dex" "$build\app.jar"
Assert-BuildStep 'D8'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::Open("$build\base.apk",[IO.Compression.ZipArchiveMode]::Update)
try {
    foreach($dex in (Get-ChildItem "$build\dex\classes*.dex")){
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$dex.FullName,$dex.Name,[IO.Compression.CompressionLevel]::Optimal)|Out-Null
    }
} finally {$zip.Dispose()}
& "$tools\zipalign.exe" -f 4 "$build\base.apk" "$build\aligned.apk"
Assert-BuildStep 'alineación'
$ks="$seal\yovi-owner.p12"
$pf="$seal\clave.dpapi"
if (!(Test-Path -LiteralPath $pf)) {
    if (Test-Path -LiteralPath $ks) {throw 'Falta la contraseña de la firma local.'}
    $random=([guid]::NewGuid().ToString('N')+[guid]::NewGuid().ToString('N')) | ConvertTo-SecureString -AsPlainText -Force
    $random | ConvertFrom-SecureString | Set-Content -LiteralPath $pf -Encoding ASCII
}
$protected=Get-Content -LiteralPath $pf |ConvertTo-SecureString
$out="$Destino\YOVI-Dueno-0.1.0.apk"
try {
    $env:YOVI_SIGN_TEMP=([System.Net.NetworkCredential]::new('', $protected)).Password
    if(!(Test-Path -LiteralPath $ks)){
        & "$java\keytool.exe" -genkeypair -alias owner -keystore $ks -storetype PKCS12 -keyalg RSA -keysize 3072 -validity 10000 -dname 'CN=YOVI Market Android' -storepass:env YOVI_SIGN_TEMP -keypass:env YOVI_SIGN_TEMP
        Assert-BuildStep 'firma local'
    }
    & "$java\java.exe" @flags -jar "$tools\lib\apksigner.jar" sign --ks $ks --ks-key-alias owner --ks-pass env:YOVI_SIGN_TEMP --out $out "$build\aligned.apk"
    Assert-BuildStep 'firma de la aplicación'
}finally{$env:YOVI_SIGN_TEMP=$null}
& "$java\java.exe" @flags -jar "$tools\lib\apksigner.jar" verify --verbose $out
Assert-BuildStep 'verificación de la firma'
& "$tools\zipalign.exe" -c 4 $out
Assert-BuildStep 'alineación del APK'
& "$tools\aapt2.exe" dump badging $out | Select-Object -First 10
Get-Item -LiteralPath $out | Select-Object Name,Length
