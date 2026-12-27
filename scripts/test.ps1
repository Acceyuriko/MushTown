# Build and run all tests with low memory and controlled 3-lane parallelism:  pwsh scripts/test.ps1
# Lanes:
#   1) Server:  MushTown.Tests (single process, ~300 MB)
#   2) Heavy:   ZakumHostedTests (per-method), BossSpineSceneTests (6/batch), ZakumExplosionTests (3/batch), CashShopCosmeticsTests
#   3) Client:  2 concurrent workers running remaining boot classes, batched doll classes, heavy (12/batch), MAIN pure tests, and --list-tests
# Every batch logs [elapsed s / peak MB]. No MSBuild or compiler server stays behind.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$env:DOTNET_CLI_UI_LANGUAGE = 'en' # the lines read below are the English ones
$env:DOTNET_GCConserveMemory = '9' # the .NET GC gives memory back sooner

$totalSw = [System.Diagnostics.Stopwatch]::StartNew()
dotnet build MushTown.sln -nodeReuse:false -p:UseSharedCompilation=false
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$buildSec = [Math]::Round($totalSw.Elapsed.TotalSeconds, 2)
Write-Host ("build: {0:F2}s" -f $buildSec)

$client = 'MushTown.Client.Tests'
$files = Get-ChildItem $client -Filter *.cs
$boot = @($files | Where-Object { Select-String -Path $_ -Pattern 'RunOneFrame\(' -Quiet } | ForEach-Object BaseName | Sort-Object)
$doll = @($files | Where-Object { $_.BaseName -notin $boot -and (Select-String -Path $_ -Pattern 'LoadDollAssets' -Quiet) } | ForEach-Object BaseName | Sort-Object)
$heavy = @($files | Where-Object {
    $_.BaseName -notin $boot -and $_.BaseName -notin $doll -and
    $_.BaseName -ne 'TestGame' -and
    (Select-String -Path $_ -Pattern 'TestGame\.Loaded\(|new MushTownGame\(' -Quiet)
} | ForEach-Object BaseName | Sort-Object)

$isolated = @($boot + $doll + $heavy)

function Get-Methods($className) {
    $source = Get-Content "$client/$className.cs" -Raw
    @([regex]::Matches($source, '\[TestMethod\](?:\s*\[[^\]]+\])*\s*public (?:void|async Task) (\w+)') | ForEach-Object { $_.Groups[1].Value })
}

# Build job queues for the 3 controlled lanes
$serverQueue = [System.Collections.Generic.Queue[hashtable]]::new()
$serverQueue.Enqueue(@{ Name = 'MushTown.Tests'; Project = 'MushTown.Tests'; Filter = $null; IsList = $false })

$heavyQueue = [System.Collections.Generic.Queue[hashtable]]::new()
$heavySpecial = @('ZakumHostedTests', 'BossSpineSceneTests', 'ZakumExplosionTests', 'CashShopCosmeticsTests')
if ('ZakumHostedTests' -in $boot) {
    foreach ($m in Get-Methods 'ZakumHostedTests') {
        $heavyQueue.Enqueue(@{ Name = "ZakumHosted.$m"; Project = $client; Filter = "FullyQualifiedName=$client.ZakumHostedTests.$m"; IsList = $false })
    }
}
if ('BossSpineSceneTests' -in $boot) {
    $ms = Get-Methods 'BossSpineSceneTests'
    for ($i = 0; $i -lt $ms.Count; $i += 6) {
        $end = [Math]::Min($i + 5, $ms.Count - 1)
        $chunk = $ms[$i..$end]
        $idx = [Math]::Floor($i / 6) + 1
        $heavyQueue.Enqueue(@{ Name = "BossSpineScene#$idx($($chunk.Count))"; Project = $client; Filter = ($chunk | ForEach-Object { "FullyQualifiedName=$client.BossSpineSceneTests.$_" }) -join '|'; IsList = $false })
    }
}
if ('ZakumExplosionTests' -in $boot) {
    $ms = Get-Methods 'ZakumExplosionTests'
    for ($i = 0; $i -lt $ms.Count; $i += 3) {
        $end = [Math]::Min($i + 2, $ms.Count - 1)
        $chunk = $ms[$i..$end]
        $idx = [Math]::Floor($i / 3) + 1
        $heavyQueue.Enqueue(@{ Name = "ZakumExplosion#$idx($($chunk.Count))"; Project = $client; Filter = ($chunk | ForEach-Object { "FullyQualifiedName=$client.ZakumExplosionTests.$_" }) -join '|'; IsList = $false })
    }
}
if ('CashShopCosmeticsTests' -in $boot) {
    $heavyQueue.Enqueue(@{ Name = 'CashShopCosmetics'; Project = $client; Filter = "FullyQualifiedName~$client.CashShopCosmeticsTests."; IsList = $false })
}

$clientQueue = [System.Collections.Generic.Queue[hashtable]]::new()
$clientQueue.Enqueue(@{ Name = 'ListTests'; Project = $client; Filter = $null; IsList = $true })
foreach ($class in ($boot | Where-Object { $_ -notin $heavySpecial })) {
    $clientQueue.Enqueue(@{ Name = $class; Project = $client; Filter = "FullyQualifiedName~$client.$class."; IsList = $false })
}
# Group small CashShopRoyal*/SetsBatch* doll classes into batches of 3, BossRoomClientTests solo, remaining doll classes together
$dollSmall = @($doll | Where-Object { $_ -like 'CashShopRoyal*' -or $_ -like 'CashShopSets*' })
$dollOther = @($doll | Where-Object { $_ -ne 'BossRoomClientTests' -and $_ -notin $dollSmall })
if ('BossRoomClientTests' -in $doll) {
    $clientQueue.Enqueue(@{ Name = 'BossRoomClientTests'; Project = $client; Filter = "FullyQualifiedName~$client.BossRoomClientTests."; IsList = $false })
}
for ($i = 0; $i -lt $dollSmall.Count; $i += 3) {
    $end = [Math]::Min($i + 2, $dollSmall.Count - 1)
    $chunk = $dollSmall[$i..$end]
    $idx = [Math]::Floor($i / 3) + 1
    $clientQueue.Enqueue(@{ Name = "DollCash#$idx($($chunk.Count))"; Project = $client; Filter = ($chunk | ForEach-Object { "FullyQualifiedName~$client.$_." }) -join '|'; IsList = $false })
}
if ($dollOther.Count -gt 0) {
    $clientQueue.Enqueue(@{ Name = "DollOther($($dollOther.Count))"; Project = $client; Filter = ($dollOther | ForEach-Object { "FullyQualifiedName~$client.$_." }) -join '|'; IsList = $false })
}
$heavyBatchSize = 12
for ($i = 0; $i -lt $heavy.Count; $i += $heavyBatchSize) {
    $end = [Math]::Min($i + $heavyBatchSize - 1, $heavy.Count - 1)
    $batch = $heavy[$i..$end]
    $idx = [Math]::Floor($i / $heavyBatchSize) + 1
    $clientQueue.Enqueue(@{ Name = "Heavy#$idx($($batch.Count))"; Project = $client; Filter = ($batch | ForEach-Object { "FullyQualifiedName~$client.$_." }) -join '|'; IsList = $false })
}
$clientQueue.Enqueue(@{ Name = 'MAIN-Pure'; Project = $client; Filter = (($isolated | ForEach-Object { "FullyQualifiedName!~$client.$_." }) -join '&'); IsList = $false })

$totalJobs = $serverQueue.Count + $heavyQueue.Count + $clientQueue.Count
Write-Host "planned dotnet test invocations: $totalJobs (server=$($serverQueue.Count), heavy=$($heavyQueue.Count), client=$($clientQueue.Count))"

function Start-DotnetJob($spec, $lane) {
    $psi = [System.Diagnostics.ProcessStartInfo]::new('dotnet')
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $psi.ArgumentList.Add('test')
    $psi.ArgumentList.Add($spec.Project)
    $psi.ArgumentList.Add('--no-build')
    $psi.ArgumentList.Add('-nodeReuse:false')
    if ($spec.IsList) {
        $psi.ArgumentList.Add('--list-tests')
    }
    elseif ($spec.Filter) {
        $psi.ArgumentList.Add('--filter')
        $psi.ArgumentList.Add($spec.Filter)
    }
    $proc = [System.Diagnostics.Process]::Start($psi)
    return @{
        Spec = $spec
        Lane = $lane
        Proc = $proc
        OutTask = $proc.StandardOutput.ReadToEndAsync()
        ErrTask = $proc.StandardError.ReadToEndAsync()
        Sw = [System.Diagnostics.Stopwatch]::StartNew()
        PeakMB = 0.0
    }
}

function Sample-TreeMemory($activeJobs) {
    if ($activeJobs.Count -eq 0) { return }
    try {
        $procs = Get-CimInstance Win32_Process -Filter "Name='dotnet.exe' OR Name='testhost.exe'" -Property ProcessId, ParentProcessId, WorkingSetSize -ErrorAction SilentlyContinue
        if (-not $procs) { return }
        $byParent = @{}
        $byPid = @{}
        foreach ($p in $procs) {
            $pidInt = [int]$p.ProcessId
            $ppidInt = [int]$p.ParentProcessId
            $byPid[$pidInt] = [double]$p.WorkingSetSize
            if (-not $byParent.ContainsKey($ppidInt)) { $byParent[$ppidInt] = [System.Collections.Generic.List[int]]::new() }
            $byParent[$ppidInt].Add($pidInt)
        }
        foreach ($job in $activeJobs) {
            $sum = 0.0
            $stack = [System.Collections.Generic.Stack[int]]::new()
            $stack.Push([int]$job.Proc.Id)
            $seen = [System.Collections.Generic.HashSet[int]]::new()
            while ($stack.Count -gt 0) {
                $cur = $stack.Pop()
                if (-not $seen.Add($cur)) { continue }
                if ($byPid.ContainsKey($cur)) { $sum += $byPid[$cur] }
                if ($byParent.ContainsKey($cur)) {
                    foreach ($child in $byParent[$cur]) { $stack.Push($child) }
                }
            }
            $mb = $sum / 1MB
            if ($mb -gt $job.PeakMB) { $job.PeakMB = $mb }
        }
    } catch { }
}

$active = [System.Collections.Generic.List[hashtable]]::new()
$results = [System.Collections.Generic.List[hashtable]]::new()
$failed = $false
$clientRan = 0
$listed = -1
$lastSample = [DateTime]::UtcNow

function Lane-Count($lane) { @($active | Where-Object { $_.Lane -eq $lane }).Count }

while ($serverQueue.Count -gt 0 -or $heavyQueue.Count -gt 0 -or $clientQueue.Count -gt 0 -or $active.Count -gt 0) {
    if ($serverQueue.Count -gt 0 -and (Lane-Count 'server') -lt 1) {
        $active.Add((Start-DotnetJob $serverQueue.Dequeue() 'server'))
    }
    if ($heavyQueue.Count -gt 0 -and (Lane-Count 'heavy') -lt 1) {
        $active.Add((Start-DotnetJob $heavyQueue.Dequeue() 'heavy'))
    }
    while ($clientQueue.Count -gt 0 -and (Lane-Count 'client') -lt 2) {
        $active.Add((Start-DotnetJob $clientQueue.Dequeue() 'client'))
    }

    if (([DateTime]::UtcNow - $lastSample).TotalSeconds -ge 1.0) {
        Sample-TreeMemory $active
        $lastSample = [DateTime]::UtcNow
    }

    for ($i = $active.Count - 1; $i -ge 0; $i--) {
        $job = $active[$i]
        if (-not $job.Proc.HasExited) { continue }
        $job.Proc.WaitForExit()
        $job.Sw.Stop()
        $out = $job.OutTask.GetAwaiter().GetResult()
        $err = $job.ErrTask.GetAwaiter().GetResult()
        $exit = $job.Proc.ExitCode
        $sec = [Math]::Round($job.Sw.Elapsed.TotalSeconds, 1)
        $peak = [Math]::Round($job.PeakMB, 0)
        $summary = ''
        if ($job.Spec.IsList) {
            $listed = @($out -split "`r?`n" | Where-Object { $_ -match '^    \S' }).Count
            $summary = "listed=$listed"
        }
        else {
            if ($out -match '(Passed!|Failed!)[^\r\n]*') { $summary = $Matches[0] }
            if ($job.Spec.Project -eq $client -and $out -match 'Total:\s*(\d+)') { $clientRan += [int]$Matches[1] }
        }
        if ($exit -ne 0) {
            $failed = $true
            Write-Host ("[FAIL] [{0}] {1} [{2:F1}s / {3}MB] exit={4}" -f $job.Lane, $job.Spec.Name, $sec, $peak, $exit)
            if ($out) { Write-Host $out }
            if ($err) { Write-Host $err }
        }
        else {
            Write-Host ("[ OK ] [{0}] {1} [{2:F1}s / {3}MB] {4}" -f $job.Lane, $job.Spec.Name, $sec, $peak, $summary)
        }
        $results.Add(@{ Name = $job.Spec.Name; Lane = $job.Lane; Sec = $sec; PeakMB = $peak; Exit = $exit; Summary = $summary })
        $job.Proc.Dispose()
        $active.RemoveAt($i)
    }
    if ($active.Count -gt 0) { Start-Sleep -Milliseconds 150 }
}

$totalSw.Stop()
$totalSec = [Math]::Round($totalSw.Elapsed.TotalSeconds, 1)
$maxPeak = ($results | Measure-Object -Property PeakMB -Maximum).Maximum
Write-Host ("client tests run: {0}, listed: {1}, invocations: {2}, max batch peak: {3}MB, total: {4:F1}s ({5}m {6:00}s)" -f $clientRan, $listed, $results.Count, $maxPeak, $totalSec, [Math]::Floor($totalSec / 60), [int]($totalSec % 60))
if ($failed -or $clientRan -ne $listed) { Write-Host 'TESTS FAILED'; exit 1 }
Write-Host 'all tests passed'
