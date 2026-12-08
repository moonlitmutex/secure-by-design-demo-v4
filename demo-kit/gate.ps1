# Security gate: the same checks for every change, whoever wrote it.
# Run from anywhere:  demo-kit\gate.cmd      Exit code 0 = GREEN, 1 = RED.
# The console shows one line per check. Full tool output goes to demo-kit\out\gate-report.txt,
# raw results to demo-kit\out\*.json, and the image SBOM to demo-kit\out\sbom.cdx.json.
param([switch]$SkipImage)

$root   = Split-Path -Parent $PSScriptRoot
$out    = Join-Path $PSScriptRoot 'out'
$report = Join-Path $out 'gate-report.txt'
$trivy    = Join-Path $root 'tools\trivy\trivy.exe'
$gitleaks = Join-Path $root 'tools\gitleaks\gitleaks.exe'
$app    = 'src\SupportTickets'
$image  = 'supporttickets:demo'
$results = [ordered]@{}

Set-Location $root
New-Item -ItemType Directory -Force -Path $out | Out-Null
Set-Content -Encoding UTF8 -Path $report -Value "Security gate report  $(Get-Date -Format s)"

function Section([string]$title) {
    Write-Host $title -ForegroundColor Cyan
    Add-Content -Encoding UTF8 -Path $report -Value "`n=== $title ==="
}
function Log($lines) {
    if ($lines) { Add-Content -Encoding UTF8 -Path $report -Value (@($lines) | ForEach-Object { "$_" }) }
}
function Record([string]$name, [bool]$pass, [string]$reason, [string[]]$details = @()) {
    $script:results[$name] = [pscustomobject]@{ Pass = $pass; Reason = $reason }
    $status = if ($pass) { 'PASS' } else { 'FAIL' }
    $color  = if ($pass) { 'Green' } else { 'Red' }
    Write-Host ("      {0}  {1}" -f $status, $reason) -ForegroundColor $color
    $all   = @($details | Where-Object { $_ })
    $shown = @($all | Select-Object -First 5)
    foreach ($d in $shown) { Write-Host "            $d" -ForegroundColor DarkGray }
    if ($all.Count -gt $shown.Count) { Write-Host ("            ... and {0} more (see report)" -f ($all.Count - $shown.Count)) -ForegroundColor DarkGray }
    Add-Content -Encoding UTF8 -Path $report -Value ("RESULT: {0}  {1}" -f $status, $reason)
    if ($all.Count -gt 0) { Add-Content -Encoding UTF8 -Path $report -Value ($all | ForEach-Object { "  $_" }) }
}
function Read-JsonItems([string]$path) {
    if (-not (Test-Path $path)) { return @() }
    $text = Get-Content -Raw -Path $path
    if (-not $text -or -not $text.Trim()) { return @() }
    return @($text | ConvertFrom-Json | ForEach-Object { $_ })
}
function Read-TrivyItems([string]$path, [string]$kind) {
    if (-not (Test-Path $path)) { return @() }
    $data = Get-Content -Raw -Path $path | ConvertFrom-Json
    $items = @()
    foreach ($result in @($data.Results)) {
        if (-not $result -or -not $result.$kind) { continue }
        foreach ($item in @($result.$kind)) {
            $item | Add-Member -NotePropertyName ResultTarget -NotePropertyValue $result.Target -Force
            $item | Add-Member -NotePropertyName ResultClass -NotePropertyValue $result.Class -Force
            $items += $item
        }
    }
    return $items
}

foreach ($tool in @($trivy, $gitleaks)) {
    if (-not (Test-Path $tool)) { Write-Host "Missing $tool (see README, Prerequisites)." -ForegroundColor Red; exit 2 }
}

# Read tool output as UTF-8, so Trivy's table borders survive in the report (restored at the end).
$previousEncoding = [Console]::OutputEncoding
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

Write-Host ''
Write-Host 'Security gate' -ForegroundColor Cyan
Write-Host ''

# 1. Build and tests
Section '[1/6] Build and tests'
$testOut  = @(& dotnet test --nologo 2>&1 | ForEach-Object { "$_" })
$testExit = $LASTEXITCODE
Log $testOut
# Two summary formats: 'Failed!  - Failed: 1, Passed: 3, ..., Total: 4' (output captured, as here)
# and 'Test summary: total: 4, failed: 1, ...' (interactive terminal).
$total = $null; $failed = $null
$classic = $testOut | Select-String -Pattern 'Failed:\s*(\d+),\s*Passed:\s*\d+,\s*Skipped:\s*\d+,\s*Total:\s*(\d+)' | Select-Object -Last 1
$modern  = $testOut | Select-String -Pattern 'total:\s*(\d+),\s*failed:\s*(\d+)' | Select-Object -Last 1
if ($classic) { $failed = [int]$classic.Matches[0].Groups[1].Value; $total = [int]$classic.Matches[0].Groups[2].Value }
elseif ($modern) { $total = [int]$modern.Matches[0].Groups[1].Value; $failed = [int]$modern.Matches[0].Groups[2].Value }
if ($null -ne $total) {
    $failedTests = @($testOut | Select-String -Pattern '\[xUnit\.net [^\]]*\]\s+(.+?)\s+\[FAIL\]' |
        ForEach-Object { $_.Matches[0].Groups[1].Value -replace '^SupportTickets\.Tests\.', '' } | Select-Object -Unique)
    if ($testExit -eq 0) { Record 'Build and tests' $true "$total of $total tests passed" }
    else { Record 'Build and tests' $false "$failed of $total tests failed" $failedTests }
} elseif ($testExit -eq 0) {
    Record 'Build and tests' $true 'build and tests passed'
} else {
    $errors = @($testOut | Where-Object { $_ -match ': error ' } | Select-Object -Unique)
    Record 'Build and tests' $false 'build failed' $errors
}

# 2. Secrets
Section '[2/6] Secrets (Gitleaks)'
$glJson = Join-Path $out 'gitleaks.json'
Log (& $gitleaks dir $app --config 'demo-kit\gitleaks.toml' --redact --no-banner --report-format json --report-path $glJson 2>&1 | ForEach-Object { "$_" })
$glExit = $LASTEXITCODE
$leaks = @(Read-JsonItems $glJson)
if ($leaks.Count -gt 0) {
    Record 'Secrets' $false ('{0} secret(s) found' -f $leaks.Count) ($leaks | ForEach-Object { '{0}:{1}  ({2})' -f $_.File, $_.StartLine, $_.RuleID })
} elseif ($glExit -eq 0) {
    Record 'Secrets' $true 'no secrets found'
} else {
    Record 'Secrets' $false 'Gitleaks failed (see report)'
}

# 3. Vulnerable packages
Section '[3/6] Vulnerable packages (NuGet audit)'
$pkgText = (@(& dotnet list "$app\SupportTickets.csproj" package --vulnerable --include-transitive --format json 2>&1 | ForEach-Object { "$_" })) -join "`n"
Log $pkgText
try {
    $pkgData = $pkgText | ConvertFrom-Json
    if (-not $pkgData -or -not $pkgData.projects) { throw 'no NuGet audit data' }
    $vulnerable = @()
    foreach ($project in @($pkgData.projects)) {
        foreach ($framework in @($project.frameworks)) {
            foreach ($package in (@($framework.topLevelPackages) + @($framework.transitivePackages))) {
                if ($package -and $package.vulnerabilities) {
                    $severity = (@($package.vulnerabilities) | ForEach-Object { $_.severity } | Select-Object -Unique) -join ', '
                    $vulnerable += ('{0} {1}  ({2})' -f $package.id, $package.resolvedVersion, $severity)
                }
            }
        }
    }
    if ($vulnerable.Count -eq 0) { Record 'Dependencies' $true 'no vulnerable packages' }
    else { Record 'Dependencies' $false ('{0} vulnerable package(s)' -f $vulnerable.Count) $vulnerable }
} catch {
    Record 'Dependencies' $false 'could not read NuGet audit output (see report)'
}

# 4. Dockerfile
Section '[4/6] Container configuration (Trivy config)'
$cfgJson = Join-Path $out 'trivy-config.json'
Log (& $trivy config --quiet --severity HIGH,CRITICAL --format json --output $cfgJson $app 2>&1 | ForEach-Object { "$_" })
$cfgExit = $LASTEXITCODE
Log (& $trivy convert --quiet --format table $cfgJson 2>&1 | ForEach-Object { "$_" })
$misconfigs = @(Read-TrivyItems $cfgJson 'Misconfigurations' | Where-Object { $_.Status -ne 'PASS' })
if ($misconfigs.Count -gt 0) {
    Record 'Container config' $false ('{0} HIGH/CRITICAL misconfiguration(s)' -f $misconfigs.Count) ($misconfigs | ForEach-Object { '{0} {1}: {2}' -f $_.Severity, $_.ID, $_.Title })
} elseif ($cfgExit -eq 0) {
    Record 'Container config' $true 'no HIGH or CRITICAL misconfigurations'
} else {
    Record 'Container config' $false 'Trivy failed (see report)'
}

if (-not $SkipImage) {
    # 5. Image build
    Section '[5/6] Build image'
    $buildOut = @(& docker build --pull -q -t $image $app 2>&1 | ForEach-Object { "$_" })
    $built = ($LASTEXITCODE -eq 0)
    Log $buildOut
    if ($built) { Record 'Image build' $true "built $image" }
    else { Record 'Image build' $false 'docker build failed' @($buildOut | Select-Object -Last 5) }

    # 6. Image vulnerabilities
    Section '[6/6] Container image (Trivy image)'
    if ($built) {
        $imgJson = Join-Path $out 'trivy-image.json'
        Log (& $trivy image --quiet --scanners vuln --severity HIGH,CRITICAL --ignore-unfixed --format json --output $imgJson $image 2>&1 | ForEach-Object { "$_" })
        $imgExit = $LASTEXITCODE
        Log (& $trivy convert --quiet --format table $imgJson 2>&1 | ForEach-Object { "$_" })
        $vulns = @(Read-TrivyItems $imgJson 'Vulnerabilities')
        if ($vulns.Count -gt 0) {
            $critical = @($vulns | Where-Object { $_.Severity -eq 'CRITICAL' }).Count
            $high = $vulns.Count - $critical
            $groups = $vulns | Group-Object {
                if ($_.ResultClass -eq 'os-pkgs') { 'base image OS packages' }
                elseif ($_.ResultTarget -match 'usr[\\/]share[\\/]dotnet') { '.NET runtime ' + $_.InstalledVersion }
                else { 'app packages' }
            }
            $details = @($groups | Sort-Object Count -Descending | ForEach-Object { '{0,3} in {1}' -f $_.Count, $_.Name })
            Record 'Container image' $false ('{0} fixable vulnerabilities ({1} CRITICAL, {2} HIGH)' -f $vulns.Count, $critical, $high) $details
        } elseif ($imgExit -eq 0 -and (Test-Path $imgJson)) {
            Record 'Container image' $true 'no fixable HIGH or CRITICAL vulnerabilities'
        } else {
            Record 'Container image' $false 'Trivy failed (see report)'
        }
        Log (& $trivy image --quiet --scanners vuln --format cyclonedx --output (Join-Path $out 'sbom.cdx.json') $image 2>&1 | ForEach-Object { "$_" })
        Write-Host '            SBOM: demo-kit\out\sbom.cdx.json' -ForegroundColor DarkGray
    } else {
        Record 'Container image' $false 'not scanned: the image did not build'
    }
}

# Summary
Write-Host ''
Section 'Gate summary'
$red = $false
foreach ($name in $results.Keys) {
    $r = $results[$name]
    if ($r.Pass) { $status = 'PASS'; $color = 'Green' } else { $status = 'FAIL'; $color = 'Red'; $red = $true }
    $line = '  {0}  {1,-17} {2}' -f $status, $name, $r.Reason
    Write-Host $line -ForegroundColor $color
    Add-Content -Encoding UTF8 -Path $report -Value $line
}
if ($red) { $verdict = 'GATE: RED'; $color = 'Red'; $code = 1 } else { $verdict = 'GATE: GREEN'; $color = 'Green'; $code = 0 }
Write-Host ''
Write-Host $verdict -ForegroundColor $color
Write-Host 'Details: demo-kit\out\gate-report.txt' -ForegroundColor DarkGray
Add-Content -Encoding UTF8 -Path $report -Value $verdict
[Console]::OutputEncoding = $previousEncoding
exit $code
