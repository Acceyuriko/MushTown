# Build and run all tests with little memory:  pwsh scripts/test.ps1
# The two test projects run one after the other. A client test that boots a whole game (RunOneFrame) leaves about 110 MB of
# native memory behind in its process, so each class that does it runs in a process of its own (BossSpineSceneTests: each test) and all the others share one.
# No MSBuild or compiler server stays behind.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$env:DOTNET_CLI_UI_LANGUAGE = 'en' # the lines read below are the English ones
$env:DOTNET_GCConserveMemory = '9' # the .NET GC gives memory back sooner: the server tests peak near 300 MB with it, 555 MB without

dotnet build MushTown.sln -nodeReuse:false -p:UseSharedCompilation=false
if ($LASTEXITCODE) { exit $LASTEXITCODE }

$client = 'MushTown.Client.Tests'
# the class of such a test has the name of its file
$boot = Get-ChildItem $client -Filter *.cs | Where-Object { Select-String -Path $_ -Pattern 'RunOneFrame\(' -Quiet } | ForEach-Object BaseName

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
    # this class passes 2 GB even alone, so each of its tests gets a process of its own
    if ($class -eq 'BossSpineSceneTests') {
        $source = Get-Content "$client/$class.cs" -Raw
        foreach ($test in [regex]::Matches($source, '\[TestMethod\]\s*public void (\w+)')) { Invoke-Tests $client "FullyQualifiedName~$client.$class.$($test.Groups[1].Value)" }
    }
    else { Invoke-Tests $client "FullyQualifiedName~$client.$class." }
}
Invoke-Tests $client (($boot | ForEach-Object { "FullyQualifiedName!~$client.$_." }) -join '&')

$listed = @(dotnet test $client --no-build -nodeReuse:false --list-tests | Where-Object { $_ -match '^    \S' }).Count
Write-Host "client tests run: $script:ran, listed: $listed"
if ($script:failed -or $script:ran -ne $listed) { Write-Host 'TESTS FAILED'; exit 1 }
Write-Host 'all tests passed'
