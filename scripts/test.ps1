# Build and run all tests with little memory:  pwsh scripts/test.ps1
# The two test projects run one after the other. Client tests that boot a game (RunOneFrame) or load the full doll JSON set (LoadDollAssets)
# each run in their own process (heavy multi-instance / Zakum Spine classes: each test method); remaining TestGame.Loaded / new MushTownGame classes run in small batches;
# pure unit tests share one process. No MSBuild or compiler server stays behind.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$env:DOTNET_CLI_UI_LANGUAGE = 'en' # the lines read below are the English ones
$env:DOTNET_GCConserveMemory = '9' # the .NET GC gives memory back sooner: the server tests peak near 300 MB with it, 555 MB without

dotnet build MushTown.sln -nodeReuse:false -p:UseSharedCompilation=false
if ($LASTEXITCODE) { exit $LASTEXITCODE }

$client = 'MushTown.Client.Tests'
$files = Get-ChildItem $client -Filter *.cs
# the class of such a test has the name of its file
$boot = @($files | Where-Object { Select-String -Path $_ -Pattern 'RunOneFrame\(' -Quiet } | ForEach-Object BaseName)
$perTest = @('BossSpineSceneTests', 'ZakumHostedTests', 'ScreenShakeTests', 'ZakumExplosionTests', 'LentoShopTests')
$doll = @($files | Where-Object { $_.BaseName -notin $boot -and (Select-String -Path $_ -Pattern 'LoadDollAssets' -Quiet) } | ForEach-Object BaseName)
$heavy = @($files | Where-Object {
    $_.BaseName -notin $boot -and $_.BaseName -notin $doll -and
    $_.BaseName -ne 'TestGame' -and
    (Select-String -Path $_ -Pattern 'TestGame\.Loaded\(|new MushTownGame\(' -Quiet)
} | ForEach-Object BaseName)

$isolated = @($boot + $doll + $heavy)

$script:failed = $false
$script:ran = 0
function Invoke-Tests($project, $filter) {
    $extra = if ($filter) { '--filter', $filter } else { @() }
    dotnet test $project --no-build -nodeReuse:false @extra | Tee-Object -Variable output | Out-Host
    if ($LASTEXITCODE) { $script:failed = $true }
    if ("$output" -match 'Total:\s*(\d+)') { $script:ran += [int]$Matches[1] }
}

Invoke-Tests 'MushTown.Tests'
$script:ran = 0 # from here on: the client tests only
foreach ($class in $boot) {
    # these classes exceed 1.5 GB together (Zakum Spine rigs / repeated GraphicsDevice), so each test method gets its own process
    if ($class -in $perTest) {
        $source = Get-Content "$client/$class.cs" -Raw
        foreach ($test in [regex]::Matches($source, '\[TestMethod\](?:\s*\[[^\]]+\])*\s*public (?:void|async Task) (\w+)')) { Invoke-Tests $client "FullyQualifiedName=$client.$class.$($test.Groups[1].Value)" }
    }
    else { Invoke-Tests $client "FullyQualifiedName~$client.$class." }
}
foreach ($class in $doll) {
    Invoke-Tests $client "FullyQualifiedName~$client.$class."
}
$batchSize = 5
for ($i = 0; $i -lt $heavy.Count; $i += $batchSize) {
    $end = [Math]::Min($i + $batchSize - 1, $heavy.Count - 1)
    $batch = $heavy[$i..$end]
    Invoke-Tests $client (($batch | ForEach-Object { "FullyQualifiedName~$client.$_." }) -join '|')
}
Invoke-Tests $client (($isolated | ForEach-Object { "FullyQualifiedName!~$client.$_." }) -join '&')

$listed = @(dotnet test $client --no-build -nodeReuse:false --list-tests | Where-Object { $_ -match '^    \S' }).Count
Write-Host "client tests run: $script:ran, listed: $listed"
if ($script:failed -or $script:ran -ne $listed) { Write-Host 'TESTS FAILED'; exit 1 }
Write-Host 'all tests passed'
