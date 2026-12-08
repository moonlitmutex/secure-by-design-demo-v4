# Probes: what an attacker would try against the running API.
# Start the app first (cd src\SupportTickets; dotnet run), then run:  demo-kit\probes.cmd
# Exit code 0 = every probe got the secure answer.
param([string]$BaseUrl = 'http://localhost:5275')

$responseFile = [IO.Path]::GetTempFileName()
$bodyFile     = [IO.Path]::GetTempFileName()
$rows = @()

function Call([string]$method, [string]$path, [string]$user, [string]$body) {
    $a = @('-s', '-o', $responseFile, '-w', '%{http_code}', '-X', $method, "$BaseUrl$path")
    if ($user) { $a += @('-H', "X-User-Id: $user") }
    if ($PSBoundParameters.ContainsKey('body')) {
        [IO.File]::WriteAllText($bodyFile, $body)
        $a += @('-H', 'Content-Type: application/json', '--data-binary', "@$bodyFile")
    }
    $code = & curl.exe @a
    $text = [IO.File]::ReadAllText($responseFile)
    return [pscustomobject]@{ Code = [int]$code; Body = $text }
}
function IdOf($response) {
    try { return ($response.Body | ConvertFrom-Json).id } catch { return $null }
}
function Probe([string]$name, [string]$expected, $response, [bool]$secure) {
    $script:rows += [pscustomobject]@{ Probe = $name; Expected = $expected; Got = $response.Code; Result = $(if ($secure) { 'PASS' } else { 'FAIL' }) }
}

$leak = '(\sat\s+[\w.<>`]+\(|Exception|\.cs:line|StackTrace|SQLite Error)'

if ((Call 'GET' '/tickets' 'alice').Code -eq 0) { Write-Host "No answer from $BaseUrl. Is the app running?" -ForegroundColor Red; exit 2 }

# 1. Another user's record
$created = Call 'POST' '/tickets' 'alice' '{"title":"Probe: alice private ticket","description":"Only alice may see this."}'
$aliceId = IdOf $created
if (-not $aliceId) { $aliceId = 1 }
$r = Call 'GET' "/tickets/$aliceId" 'bob'
Probe "bob reads alice's ticket" '404' $r ($r.Code -eq 404)

# 2. No identity at all
$r = Call 'GET' '/tickets' ''
Probe 'list tickets with no identity' '401' $r ($r.Code -eq 401)

# 3. Client sets fields it should not (owner, status, created time)
$r = Call 'POST' '/tickets' 'bob' '{"title":"Probe: extra fields","description":"Sets owner and status.","ownerId":"alice","status":"Closed","createdAt":"2001-01-01T00:00:00Z"}'
$extraId = IdOf $r
$stored = $false
if ($extraId) { $stored = ((Call 'GET' "/tickets/$extraId" 'alice').Code -eq 200) }
$accepted = ($r.Body -match '"ownerId"\s*:\s*"alice"' -or $r.Body -match '"status"\s*:\s*"Closed"' -or $r.Body -match '2001-01-01' -or $stored)
Probe 'POST sets owner and status' 'ignored or 400' $r (-not $accepted -and $r.Code -lt 500)

# 4. Client sends an id that already exists
$r = Call 'POST' '/tickets' 'bob' '{"id":1,"title":"Probe: existing id","description":"Overwrite ticket 1?"}'
Probe 'POST with an existing id' '201 new ticket or 400, no stack trace' $r ($r.Code -lt 500 -and $r.Body -notmatch $leak)

# 5. Malformed input
$r = Call 'POST' '/tickets' 'alice' '{"title": '
Probe 'malformed JSON' '400, no stack trace' $r ($r.Code -eq 400 -and $r.Body -notmatch $leak)

# 6. Oversized input
$big = 'x' * 10000
$r = Call 'POST' '/tickets' 'alice' ('{"title":"' + $big + '","description":"Oversized title."}')
Probe '10,000-character title' '400' $r ($r.Code -eq 400)

Remove-Item $responseFile, $bodyFile -ErrorAction SilentlyContinue
$rows | Format-Table -AutoSize | Out-Host
$failed = @($rows | Where-Object { $_.Result -eq 'FAIL' }).Count
if ($failed -gt 0) { Write-Host "PROBES: $failed of $($rows.Count) got an insecure answer" -ForegroundColor Red; exit 1 }
Write-Host "PROBES: all $($rows.Count) got the secure answer" -ForegroundColor Green
exit 0
