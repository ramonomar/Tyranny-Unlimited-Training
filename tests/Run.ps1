param([string]$GameDir)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$projectFile = Join-Path $project 'UnlimitedTraining.csproj'
if (-not $GameDir) {
    $GameDir = & dotnet msbuild $projectFile -nologo -getProperty:GameDir
    if ($LASTEXITCODE -ne 0 -or -not $GameDir) { throw 'Could not resolve GameDir from the project.' }
}
$GameDir = (Resolve-Path -LiteralPath $GameDir).Path
$managed = Join-Path $GameDir 'Data\Managed'
$core = Join-Path $GameDir 'BepInEx\core'
$bin = Join-Path $project 'bin\Release\net35'
$work = Join-Path $project 'obj\tests'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

& dotnet build $projectFile -c Release "-p:GameDir=$GameDir" --nologo
if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed.' }

# The host runs on Windows .NET Framework. The test assembly runs on the game's Mono.
New-Item -ItemType Directory -Path $work -Force | Out-Null
Push-Location -LiteralPath $work
try {
    & $csc /nologo /platform:x64 /target:exe /out:MonoHost.exe "$PSScriptRoot\MonoHost.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Mono host build failed.' }

    $references = @(
        "$managed\mscorlib.dll", "$managed\System.dll", "$managed\System.Core.dll",
        "$managed\UnityEngine.dll", "$managed\Assembly-CSharp.dll",
        "$managed\Assembly-CSharp-firstpass.dll", "$core\0Harmony.dll",
        "$core\BepInEx.dll", "$bin\UnlimitedTraining.dll"
    ) | ForEach-Object { "/reference:$_" }

    & $csc /nologo /target:exe /noconfig /nostdlib /out:TrainingTests.exe @references "$PSScriptRoot\TrainingTests.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }

    & "$work\MonoHost.exe" $GameDir $bin "$work\TrainingTests.exe"
    if ($LASTEXITCODE -ne 0) { throw "Training tests failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}
