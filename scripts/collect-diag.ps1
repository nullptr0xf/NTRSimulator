#Requires -Version 5.1
<#
.SYNOPSIS
    Collect the evidence bundle for one bug report into docs/ai-handoff/evidence/<timestamp>/.

.DESCRIPTION
    Run this right after the user reports a problem. It gathers the four things that
    actually answer "why": the RPC trace, the list of called-but-unimplemented RPCs,
    the client-side exceptions, and the relevant DB rows.

    Output (see docs/ai-handoff/evidence/README.md):
      meta.txt        what version was tested
      rpc.txt         last N RPCs, one per line (body truncated)
      unimpl.txt      called but not implemented, deduped with first payload
      requests.txt    histogram of RPCs
      server-tail.txt tail of applog.txt, decoded from UTF-16LE
      client-tail.txt client exceptions + tail of Player.log
      db.txt          key table snapshots (needs the server/db running)
      summary.md      skeleton for the operator to finish

    NOTE: this file is saved as UTF-8 *with BOM* on purpose. Windows PowerShell 5.1
    reads a BOM-less .ps1 as ANSI, which would corrupt the CJK literals below.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/collect-diag.ps1 -Tag "gacha-no-response"
#>
param(
    [string] $Tag = 'manual',
    [string] $RepoRoot = '',
    [int] $RpcTail = 1200,
    [int] $ServerTail = 1200,
    [int] $ClientTail = 600,
    [int] $BodyMax = 320,
    [switch] $NoDb
)

$ErrorActionPreference = 'Stop'

# ---------------------------------------------------------------- paths
if (-not $RepoRoot) {
    $RepoRoot = Split-Path -Parent $PSScriptRoot
}
if (-not (Test-Path (Join-Path $RepoRoot 'NTRSimulator.sln'))) {
    throw "Not a repo root: $RepoRoot"
}

$Runtime = Join-Path $env:LOCALAPPDATA 'NTRSimulator'
$App = Join-Path $Runtime 'app'
$AppLog = Join-Path $Runtime 'applog.txt'
$RpcTraceFile = Join-Path $App 'rpc-trace.jsonl'
$ClientLog = Join-Path $env:USERPROFILE 'AppData\LocalLow\SunBorn\*\Player.log'
$Psql = Join-Path $Runtime 'pg\pgsql\bin\psql.exe'
$PgIsReady = Join-Path $Runtime 'pg\pgsql\bin\pg-isready.exe'
if (-not (Test-Path $PgIsReady)) { $PgIsReady = Join-Path $Runtime 'pg\pgsql\bin\pg_isready.exe' }

$stamp = Get-Date -Format 'yyyy-MM-dd-HHmm'
$out = Join-Path $RepoRoot "docs\ai-handoff\evidence\$stamp"
New-Item -ItemType Directory -Path $out -Force | Out-Null

# ---------------------------------------------------------------- helpers
function Write-Utf8 {
    param([string] $Path, [string] $Text)
    $enc = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Text, $enc)
}

function Read-Shared {
    <# Read a file that a running process may hold open (server keeps applog.txt locked). #>
    param([string] $Path, [int] $MaxBytes = 4MB)
    $fs = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
    try {
        $take = [Math]::Min($MaxBytes, $fs.Length)
        $fs.Seek(-$take, [System.IO.SeekOrigin]::End) | Out-Null
        $buf = New-Object byte[] $take
        $read = 0
        while ($read -lt $take) {
            $n = $fs.Read($buf, $read, $take - $read)
            if ($n -le 0) { break }
            $read += $n
        }
        if ($read -lt $take) { return ,$buf[0..($read - 1)] }
        return ,$buf
    }
    finally { $fs.Dispose() }
}

function Protect-Text {
    <# Redact the few things that must never land in a public repo. #>
    param([string] $Text)
    if ($null -eq $Text) { return '' }
    $t = [regex]::Replace($Text, '[A-Za-z0-9._%+-]+@([A-Za-z0-9.-]+\.[A-Za-z]{2,})', '***@$1')
    $t = [regex]::Replace($t, '(?i)("token"\s*:\s*")[^"]{8,}(")', '$1<token>$2')
    $t = [regex]::Replace($t, '(?i)("access_token"\s*:\s*")[^"]{8,}(")', '$1<token>$2')
    $t = [regex]::Replace($t, '(?i)(Authorization\s*[:=]\s*)Bearer\s+\S+', '$1<token>')
    $t = [regex]::Replace($t, '(?i)(PGPASSWORD\s*=\s*)\S+', '$1<hidden>')
    $t = [regex]::Replace($t, '[A-Za-z0-9+/]{80,}={0,2}', '<blob>')
    return $t
}

function Trim-Body {
    <#
        body is always the LAST json field, so cut there and re-close the object.
        Two things make the result invalid JSON if handled naively:
          * a cut in the middle of a \uXXXX escape leaves a dangling backslash
          * trimming a 80-char blob after its \u0022 prefix leaves "\<blob>"
        Neither matters to the readers below (they use regex, not ConvertFrom-Json),
        but keep the file close to parseable so other tools can still load it.
    #>
    param([string] $Line, [int] $Max)
    $k = $Line.IndexOf('"body":')
    if ($k -lt 0) { return $Line }
    $rest = $Line.Substring($k)
    if ($rest.Length -le $Max) { return $Line }
    $cut = $rest.Substring(0, $Max)
    $cut = [regex]::Replace($cut, '\\u[0-9a-fA-F]{0,3}$', '')
    if ($cut.EndsWith('\')) { $cut = $cut.Substring(0, $cut.Length - 1) }
    $line = $Line.Substring(0, $k) + $cut + '...<cut>"}'
    return $line.Replace('\<', '<')
}

function Get-TraceField {
    <# Pull one flat field out of a trace line without requiring valid JSON. #>
    param([string] $Line, [string] $Name, [string] $Default = '')
    $m = [regex]::Match($Line, '"' + $Name + '"\s*:\s*"([^"]*)"')
    if ($m.Success) { return $m.Groups[1].Value }
    $m = [regex]::Match($Line, '"' + $Name + '"\s*:\s*(\d+)')
    if ($m.Success) { return $m.Groups[1].Value }
    return $Default
}

function Section {
    param([string] $Name, [scriptblock] $Body)
    try { & $Body }
    catch { Write-Host ("  [warn] {0} failed: {1}" -f $Name, $_.Exception.Message) -ForegroundColor Yellow }
}

Write-Host "Collecting evidence -> $out" -ForegroundColor Cyan

# ---------------------------------------------------------------- meta.txt
Section 'meta' {
    $lines = @()
    $lines += "collected : $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss K')"
    $lines += "tag       : $Tag"
    $lines += "host      : $env:COMPUTERNAME / $env:OS"

    Push-Location $RepoRoot
    try {
        $rev = (git rev-parse --short HEAD) 2>$null
        $branch = (git rev-parse --abbrev-ref HEAD) 2>$null
        $dirty = if ((git status --porcelain)) { 'dirty' } else { 'clean' }
        $last = (git log -1 --pretty=format:'%h %ad %s' --date=short) 2>$null
        $lines += "git       : $branch @ $rev ($dirty)"
        $lines += "last      : $last"
    }
    finally { Pop-Location }

    foreach ($f in 'NTRSimulator.GameServer.dll', 'NTRSimulator.Common.dll', 'NTRSimulator.SDKServer.dll') {
        $p = Join-Path $App $f
        if (Test-Path $p) {
            $i = Get-Item $p
            $lines += ("dll       : {0}  {1:yyyy-MM-dd HH:mm}  {2:n0} KB" -f $f, $i.LastWriteTime, ($i.Length / 1KB))
        }
    }

    $listen = (netstat -ano | Select-String 'LISTENING' |
        Select-String ':443 |:7001 |:55432' | ForEach-Object { $_.Line.Trim() })
    $lines += "listening :"
    if ($listen) { $lines += ($listen | ForEach-Object { "  $_" }) } else { $lines += '  (nothing on 443/7001/55432)' }

    if (Test-Path $PgIsReady) {
        $ready = & $PgIsReady -h 127.0.0.1 -p 55432 2>&1
        $lines += "postgres  : $ready"
    }

    Write-Utf8 (Join-Path $out 'meta.txt') (($lines -join "`r`n") + "`r`n")
}

# ---------------------------------------------------------------- rpc.txt
Section 'rpc' {
    $target = Join-Path $out 'rpc.txt'
    $raw = @()

    if (Test-Path $RpcTraceFile) {
        $raw = Get-Content $RpcTraceFile -Tail $RpcTail -Encoding UTF8
    }
    else {
        # No live trace (old build, or the file was rotated): rebuild from applog.txt.
        $py = Join-Path $RepoRoot 'scripts\applog2rpc.py'
        $tmp = Join-Path $env:TEMP ("ntr_rpc_{0}.jsonl" -f $stamp)
        & python $py --log $AppLog --out $tmp --tail $RpcTail
        if (Test-Path $tmp) {
            $raw = Get-Content $tmp -Encoding UTF8
            Remove-Item $tmp -Force
        }
    }

    $trimmed = $raw | ForEach-Object { Trim-Body (Protect-Text $_) $BodyMax }
    # Write-Utf8, not Set-Content -Encoding UTF8: PS 5.1 would prepend a BOM,
    # which breaks the first JSON line for any downstream parser.
    Write-Utf8 $target (($trimmed -join "`r`n") + "`r`n")
}

# ---------------------------------------------------------------- derived views
Section 'unimpl' {
    $target = Join-Path $out 'unimpl.txt'
    # Regex, not ConvertFrom-Json: rpc.txt truncates the body on purpose, so a
    # strict parser rejects lines that are perfectly readable for a human.
    $entries = Get-Content (Join-Path $out 'rpc.txt') -Encoding UTF8 |
        Where-Object { $_ -match '"evt"\s*:\s*"unimpl"' } |
        ForEach-Object {
            [pscustomobject]@{
                msg  = Get-TraceField $_ 'msg' '?'
                raw  = Get-TraceField $_ 'raw' '0'
                body = Get-TraceField $_ 'body' ''
            }
        }

    if (-not $entries) {
        Write-Utf8 $target "No unimplemented RPC was hit in this capture.`r`n"
        return
    }

    $report = @('# RPC called by the client but NOT implemented on the server', '')
    $report += '# msg / times called / first payload'
    $entries | Group-Object msg | Sort-Object Count -Descending | ForEach-Object {
        $first = ($_.Group | Select-Object -First 1)
        $report += ''
        $report += ("{0}  x{1}  (raw {2})" -f $_.Name, $_.Count, $first.raw)
        $report += ("  first: {0}" -f $first.body)
    }
    Write-Utf8 $target (($report -join "`r`n") + "`r`n")
}

Section 'requests' {
    $target = Join-Path $out 'requests.txt'
    $entries = Get-Content (Join-Path $out 'rpc.txt') -Encoding UTF8 |
        Where-Object { $_ -match '"evt"\s*:\s*"(rpc|out|unimpl|error)"' } |
        ForEach-Object {
            [pscustomobject]@{
                dir = Get-TraceField $_ 'dir' '?'
                msg = Get-TraceField $_ 'msg' '?'
            }
        }

    $report = @('# RPC histogram (in = client -> server, out = server -> client)', '')
    $report += ('  {0,-5} {1,-4} {2}' -f 'n', 'dir', 'msg')
    $entries | Group-Object { "$($_.dir)/$($_.msg)" } |
        Sort-Object Count -Descending |
        Select-Object -First 80 |
        ForEach-Object {
            $parts = $_.Name -split '/'
            $report += ('  {0,-5} {1,-4} {2}' -f $_.Count, $parts[0], $parts[1])
        }
    Write-Utf8 $target (($report -join "`r`n") + "`r`n")
}

# ---------------------------------------------------------------- server tail
Section 'server' {
    $target = Join-Path $out 'server-tail.txt'
    if (-not (Test-Path $AppLog)) { Write-Utf8 $target "no applog.txt`r`n"; return }

    $bytes = Read-Shared -Path $AppLog -MaxBytes 6MB

    $looksUtf16 = $false
    if ($bytes.Length -gt 4) {
        $nul = 0
        for ($i = 0; $i -lt [Math]::Min(2048, $bytes.Length); $i++) { if ($bytes[$i] -eq 0) { $nul++ } }
        $looksUtf16 = $nul -gt 200
    }

    $text = if ($looksUtf16) { [System.Text.Encoding]::Unicode.GetString($bytes) }
            else { [System.Text.Encoding]::UTF8.GetString($bytes) }

    $lines = $text -split "`r?`n"
    $tail = if ($lines.Length -gt $ServerTail) { $lines[($lines.Length - $ServerTail)..($lines.Length - 1)] } else { $lines }
    $encName = if ($looksUtf16) { 'utf-16le' } else { 'utf-8' }
    $header = "# applog.txt tail, last $ServerTail lines, decoded as $encName"
    Write-Utf8 $target ((@($header, '') + $tail) -join "`r`n")
}

# ---------------------------------------------------------------- client tail
Section 'client' {
    $target = Join-Path $out 'client-tail.txt'
    $log = Get-ChildItem $ClientLog -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1

    if (-not $log) { Write-Utf8 $target "Player.log not found ($ClientLog)`r`n"; return }

    $all = Get-Content $log.FullName -Encoding UTF8
    $report = @("# client log: $($log.FullName)", "# last write: $($log.LastWriteTime)", '')

    $errors = $all | Select-String -Pattern 'Exception|NullReference|ArgumentOutOfRange|KeyNotFound|Key already exists|Error' |
        Select-Object -Last 60
    $report += '## exception / error lines'
    if ($errors) { $report += ($errors | ForEach-Object { $_.Line }) } else { $report += '(none)' }

    $report += ''
    $report += "## tail (last $ClientTail lines)"
    $tail = if ($all.Length -gt $ClientTail) { $all[($all.Length - $ClientTail)..($all.Length - 1)] } else { $all }
    $report += $tail

    Write-Utf8 $target ($report -join "`r`n")
}

# ---------------------------------------------------------------- db
Section 'db' {
    $target = Join-Path $out 'db.txt'
    if ($NoDb) { Write-Utf8 $target "skipped (-NoDb)`r`n"; return }
    if (-not (Test-Path $Psql)) { Write-Utf8 $target "psql not found at $Psql`r`n"; return }

    & $PgIsReady -h 127.0.0.1 -p 55432 *> $null
    if ($LASTEXITCODE -ne 0) { Write-Utf8 $target "postgres is not running on 55432 - start the server first`r`n"; return }

    $env:PAGER = 'cat'
    $env:PSQL_PAGER = 'cat'
    $env:PGPASSWORD = 'ntr_admin'
    $env:PGCLIENTENCODING = 'UTF8'

    $queries = @(
        @{ t = 'accounts';               q = 'select "Uid","Email","TimeLastLogin" from "Accounts" order by "Uid" limit 10;' },
        @{ t = 'guns level/grade';       q = 'select "Level","Grade",count(*) from "Guns" group by 1,2 order by 1;' },
        @{ t = 'guns love/auth';         q = 'select "LoveLevel","LoveExp","AuthLevel",count(*) from "Guns" group by 1,2,3 order by 1,2,3;' },
        @{ t = 'guns talent columns';    q = 'select "GunId","Level","Grade","AuthLevel","LoveLevel","LoveExp","IsAllTalentUnlock","IsGetPublicTalentSkillItem","PrivateTalentSkillItems","PublicTalentSkillItems","TalentTree" from "Guns" order by "GunId" limit 3;' },
        @{ t = 'guns lowest level';      q = 'select "GunId","Level","Grade" from "Guns" order by "Level" limit 10;' },
        @{ t = 'items';                  q = 'select count(*) as kinds, sum("Count") as total from "Items";' },
        @{ t = 'gift items owned';       q = 'select "ItemId","Count" from "Items" where "ItemId" between 300001 and 300200 order by "ItemId" limit 40;' },
        @{ t = 'weapons';                q = 'select "Level",count(*) from "Weapons" group by 1 order by 1 desc limit 6;' }
    )

    # Pass the SQL through a file, not through -c: PowerShell would strip the
    # double quotes around "Guns" and Postgres would then fold it to lowercase.
    $sqlPath = Join-Path $env:TEMP ("ntr_diag_{0}.sql" -f $stamp)
    $resPath = Join-Path $env:TEMP ("ntr_diag_{0}.out" -f $stamp)
    $sqlText = New-Object System.Text.StringBuilder
    foreach ($item in $queries) {
        [void]$sqlText.AppendLine("\echo '========== $($item.t) =========='")
        [void]$sqlText.AppendLine($item.q)
        [void]$sqlText.AppendLine('')
    }
    Write-Utf8 $sqlPath $sqlText.ToString()

    # psql writes SQL errors to stderr; with ErrorActionPreference=Stop that would
    # abort the whole capture, so relax it just for this call.
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $Psql -h 127.0.0.1 -p 55432 -U ntr_admin -d ntrsimulator -v ON_ERROR_STOP=0 -f $sqlPath -o $resPath 2>$null | Out-Null
    }
    finally { $ErrorActionPreference = $prevEap }

    $body = if (Test-Path $resPath) { Get-Content $resPath -Encoding UTF8 } else { @('(psql produced no output)') }

    $report = @('# database snapshot', '')
    $report += $body
    $report += ''
    $report += '## queries used'
    $report += '```sql'
    $report += (Get-Content $sqlPath -Encoding UTF8)
    $report += '```'

    # accounts table carries real e-mail addresses; never let them into the repo.
    Write-Utf8 $target (Protect-Text ($report -join "`r`n"))

    Remove-Item $sqlPath, $resPath -Force -ErrorAction SilentlyContinue
}

# ---------------------------------------------------------------- summary skeleton
Section 'summary' {
    $target = Join-Path $out 'summary.md'

    $rpcLines = @(Get-Content (Join-Path $out 'rpc.txt') -Encoding UTF8 -ErrorAction SilentlyContinue)
    $unimplLines = @(Get-Content (Join-Path $out 'unimpl.txt') -Encoding UTF8 -ErrorAction SilentlyContinue)
    $unimplCount = ($unimplLines | Select-String -Pattern 'x\d+  \(raw' | Measure-Object).Count
    $errCount = ($rpcLines | Select-String -Pattern '"evt"\s*:\s*"error"' | Measure-Object).Count

    $md = @"
# $stamp  $Tag

## 用户描述

（一句话：他点了什么，看到什么）

## 我看到的

- 采集到 RPC $($rpcLines.Count) 条，其中 handler 抛异常 $errCount 条
- 被调用但**未实现**的 RPC：$unimplCount 个（见 ``unimpl.txt``）

``````
（贴关键几行 rpc.txt，带时间戳）
``````

## 判断

（现象属于哪一类：未实现 / 回包字段不对 / 数据缺失 / 客户端自身崩）

## 结论 / 待办

→ 见 ISSUE-00NN
"@
    Write-Utf8 $target $md
}

# ---------------------------------------------------------------- done
$files = Get-ChildItem $out -File
$totalKb = [math]::Round((($files | Measure-Object Length -Sum).Sum) / 1KB, 1)
Write-Host ""
Write-Host "Done: $out" -ForegroundColor Green
$files | ForEach-Object { Write-Host ("  {0,-18} {1,9:n0} B" -f $_.Name, $_.Length) }
Write-Host ("  total {0} KB" -f $totalKb)
if ($totalKb -gt 1024) { Write-Host "  [warn] over 1 MB - lower -RpcTail / -ServerTail" -ForegroundColor Yellow }
Write-Host ""
Write-Host "Next: fill in summary.md, then create/fix the issue file and commit." -ForegroundColor Cyan
