#Requires -Version 7.0
# 在 Windows x64 上验证实际发布的原生程序和 WPF 的编译后资源。
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Windows is required.' }
$demo = Join-Path $PSScriptRoot '../demo/10/Demo10.Aot/Demo10.Console/Demo10.Console.csproj'
foreach ($framework in 'net10.0', 'net11.0') {
    $output = Join-Path $PSScriptRoot "../artifacts/native-tests/$framework"
    dotnet publish $demo -c Release -f $framework -r win-x64 -o $output -p:GeneratePackageOnBuild=false
    if ($LASTEXITCODE -ne 0) { throw "NativeAOT publish failed for $framework" }
    $lines = & (Join-Path $output 'Demo10.Console.exe')
    if ($LASTEXITCODE -ne 0) { throw "NativeAOT process failed for $framework" }
    $lines
    foreach ($part in 'InfrastructureModule -> ApplicationModule -> RootModule', 'SystemClock (Scoped)',
        'MemoryCacheService (Singleton)', 'IKeyedRepo[mysql] -> mysql', 'IKeyedRepo[redis] -> redis',
        'StorageService，后端 = mysql', 'RegisterFromModuleService', 'RootModule 已从容器解析 -> True') {
        if (-not ($lines -join [Environment]::NewLine).Contains($part)) { throw "$framework missing output: $part" }
    }
}

dotnet run --project (Join-Path $PSScriptRoot 'Maomi.Wpf.Smoke') -c Release -p:GeneratePackageOnBuild=false
if ($LASTEXITCODE -ne 0) { throw 'WPF localization smoke test failed.' }
