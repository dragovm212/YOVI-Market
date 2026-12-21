param(
    [string]$Dotnet = 'dotnet',
    [string]$InnoCompiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    [string]$WebViewInstaller,
    [string]$Version = '2.4.0',
    [switch]$IncludeReactPreview,
    [string]$LocalDotnetRuntime,
    [string]$RestoredArtifactsPath
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (!(Test-Path -LiteralPath $InnoCompiler -PathType Leaf)) { throw 'Instala Inno Setup 6 o proporciona la ruta de ISCC.exe.' }
$compilerOptions = @("/DAppVersion=$Version")
if ($WebViewInstaller) {
    $bootstrapper = (Resolve-Path -LiteralPath $WebViewInstaller).Path
    $signature = Get-AuthenticodeSignature -LiteralPath $bootstrapper
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation(?:,|$)') {
        throw 'Se requiere un instalador de WebView2 firmado por Microsoft.'
    }
    $compilerOptions += "/DWebViewInstaller=$bootstrapper"
}
$build = Join-Path $root "work/release-$([Guid]::NewGuid().ToString('N'))"
$publish = Join-Path $build 'app'
if ($IncludeReactPreview) {
    Push-Location (Join-Path $root 'frontend')
    try {
        $npm = (Get-Command npm.cmd -ErrorAction Stop).Source
        if (Test-Path package-lock.json) { & $npm ci } else { & $npm install }
        if ($LASTEXITCODE) { throw 'No se pudieron instalar las dependencias de React.' }
        & $npm run build
        if ($LASTEXITCODE) { throw 'No se pudo compilar la interfaz React.' }
    } finally { Pop-Location }
}
$project = Join-Path $root 'src/MiniMarket.Desktop/MiniMarket.Desktop.csproj'
$publishOptions = @('--self-contained', 'true', '-r', 'win-x64')
if ($LocalDotnetRuntime) {
    $runtime = (Resolve-Path -LiteralPath $LocalDotnetRuntime).Path
    $frameworks = 'Microsoft.NETCore.App', 'Microsoft.AspNetCore.App', 'Microsoft.WindowsDesktop.App'
    $fxr = Get-ChildItem (Join-Path $runtime 'host/fxr') -Directory |
        Where-Object Name -match '^10\.0\.\d+$' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    if (!$fxr -or ($frameworks | Where-Object { !(Test-Path (Join-Path $runtime "shared/$_/$($fxr.Name)")) })) {
        throw 'La instalación local debe incluir los tres runtimes .NET 10 x64 de la misma versión.'
    }
    $publishOptions = @('--self-contained', 'false', '-p:AppHostDotNetSearch=AppRelative', '-p:AppHostRelativeDotNet=dotnet')
}
$artifactsPath = Join-Path $build 'artifacts'
if ($RestoredArtifactsPath) {
    $artifactsPath = (Resolve-Path -LiteralPath $RestoredArtifactsPath).Path
    $publishOptions += '--no-restore'
}
& $Dotnet publish $project -c Release @publishOptions --artifacts-path $artifactsPath -m:1 -p:UseSharedCompilation=false "-p:Version=$Version" -o $publish
if ($LASTEXITCODE) { throw 'No se pudo publicar la aplicación de escritorio.' }

if ($LocalDotnetRuntime) {
    $privateRuntime = Join-Path $publish 'dotnet'
    New-Item (Join-Path $privateRuntime 'host/fxr') -ItemType Directory -Force | Out-Null
    Copy-Item -LiteralPath $fxr.FullName -Destination (Join-Path $privateRuntime 'host/fxr') -Recurse
    foreach ($framework in $frameworks) {
        $destination = Join-Path $privateRuntime "shared/$framework"
        New-Item $destination -ItemType Directory -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $runtime "shared/$framework/$($fxr.Name)") -Destination $destination -Recurse
    }
    foreach ($notice in 'LICENSE.txt', 'ThirdPartyNotices.txt') {
        Copy-Item -LiteralPath (Join-Path $runtime $notice) -Destination $privateRuntime
    }
}

& $InnoCompiler "/DPublishDir=$publish" @compilerOptions (Join-Path $PSScriptRoot 'MiniMarket.iss')
if ($LASTEXITCODE) { throw 'No se pudo generar el instalador de Windows.' }
