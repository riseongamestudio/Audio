param([switch]$Check, [string]$Dotnet = 'dotnet')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Push-Location "$root/Generator~"
try {
    $version=& $Dotnet --version
    if ($LASTEXITCODE -ne 0 -or $version -ne '8.0.408') { throw 'Audio analyzer builds require .NET SDK 8.0.408.' }
    & $Dotnet build RiseOn.Audio.Generator.csproj -c Release --nologo /p:RestoreLockedMode=true "/p:PathMap=$((Split-Path $root -Parent).Replace('\','/'))=/_/Audio"
    if ($LASTEXITCODE -ne 0) { throw 'Analyzer build failed.' }
    $built="$root/Generator~/bin/Release/netstandard2.0/RiseOnAudioGenerator.dll"
    $output="$root/Analyzer/RiseOnAudioGenerator.dll"
    if ($Check) {
        if (!(Test-Path $output) -or (Get-FileHash $built).Hash -ne (Get-FileHash $output).Hash) { throw 'Shipped Audio analyzer differs from source.' }
    } else { Copy-Item -LiteralPath $built -Destination $output }
    & $Dotnet restore Tests/GeneratorChecks.csproj --locked-mode
    if ($LASTEXITCODE -ne 0) { throw 'Locked test restore failed.' }
    & $Dotnet run --project Tests/GeneratorChecks.csproj -c Release --no-restore -- $output
    if ($LASTEXITCODE -ne 0) { throw 'Audio analyzer/code generation checks failed.' }
} finally { Pop-Location }