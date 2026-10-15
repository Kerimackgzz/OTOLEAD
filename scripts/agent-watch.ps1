<#
.SYNOPSIS
  Read-only GitHub watcher for the 4-agent LeadDiscovery workflow.

.DESCRIPTION
  Prints what the given agent must act on (ACTION), what changed since the last
  run (EVENT) and problems (ALERT). Never writes to GitHub, never merges.
  Exit code: 0 = idle, 10 = something needs attention.
  Protocol: docs/progress/handoffs.md

.EXAMPLE
  pwsh -File scripts/agent-watch.ps1 -Agent 3
#>
param(
  [Parameter(Mandatory = $true)][ValidateSet(1, 2, 3, 4)][int]$Agent,
  [switch]$Reset,
  [int]$MarkReviewed = 0   # Agent 1: silence the review ACTION for this PR's current head
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot

$gh = (Get-Command gh -ErrorAction SilentlyContinue).Source
if (-not $gh) {
  $gh = Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Programs\GitHubCLI') -Recurse -Filter gh.exe -ErrorAction SilentlyContinue |
    Select-Object -First 1 -ExpandProperty FullName
}
if (-not $gh) { Write-Output 'ALERT gh CLI not found'; exit 10 }

$stateDir = Join-Path $env:LOCALAPPDATA 'otolead-watch'
New-Item -ItemType Directory -Force $stateDir | Out-Null
$stateFile = Join-Path $stateDir "agent$Agent.json"
if ($Reset -and (Test-Path $stateFile)) { Remove-Item $stateFile }

Push-Location $repo
try {
  git fetch origin --prune --quiet 2>$null
  $mainSha = (git rev-parse origin/main).Trim()

  $prs = & $gh pr list --state open --limit 50 --json number,title,headRefName,headRefOid,isDraft,statusCheckRollup,comments | ConvertFrom-Json
  $issues = & $gh issue list --state open --limit 50 --json number,title,comments | ConvertFrom-Json
  $ci = (& $gh run list --branch main --workflow CI --limit 1 --json conclusion,status,headSha,url | ConvertFrom-Json) | Select-Object -First 1

  $prev = $null
  if (Test-Path $stateFile) { $prev = Get-Content $stateFile -Raw | ConvertFrom-Json }

  function Get-Owner([string]$branch) {
    if ($branch -like 'dependabot/*') { return 0 }
    if ($branch -like 'feat/backend*') { return 2 }
    if ($branch -like 'feat/frontend*' -or $branch -like 'feat/auth-cookie-ui*') { return 3 }
    if ($branch -like 'feat/ai*') { return 4 }
    return 1
  }

  $out = New-Object System.Collections.Generic.List[string]
  $snap = @{ main = $mainSha; prs = @{}; seen = @{} }
  $stamp = (Get-Date).ToUniversalTime().ToString('o')

  # main CI health
  if ($ci) {
    if ($ci.headSha -eq $mainSha -and $ci.status -eq 'completed' -and $ci.conclusion -ne 'success') {
      $out.Add("ALERT main CI $($ci.conclusion) on $($mainSha.Substring(0,7)): $($ci.url)")
    }
  }
  if ($prev -and $prev.main -ne $mainSha) {
    $out.Add("EVENT main moved $($prev.main.Substring(0,7)) -> $($mainSha.Substring(0,7)); every open feature branch must rebase")
  }

  foreach ($pr in $prs) {
    $owner = Get-Owner $pr.headRefName
    if ($owner -eq 0) { continue }   # dependabot is outside the critical chain
    $n = $pr.number
    $head = $pr.headRefOid
    $v = $pr.statusCheckRollup | Where-Object { $_.name -eq 'Validate' } | Select-Object -First 1
    $vState = if ($v) { if ($v.status -eq 'COMPLETED') { [string]$v.conclusion } else { 'PENDING' } } else { 'NONE' }

    $behind = $false
    git merge-base --is-ancestor $mainSha $head 2>$null
    if ($LASTEXITCODE -ne 0) { $behind = $true }

    $snap.prs["$n"] = @{ head = $head; validate = $vState }
    $p = if ($prev -and $prev.prs) { $prev.prs."$n" } else { $null }
    $label = "PR #$n ($($pr.headRefName)) head $($head.Substring(0,7)) Validate=$vState"

    if ($p -and $p.head -ne $head) { $out.Add("EVENT $label : new head (was $($p.head.Substring(0,7)))") }
    elseif ($p -and $p.validate -ne $vState) { $out.Add("EVENT $label : Validate changed ($($p.validate) -> $vState)") }
    elseif (-not $p -and $prev) { $out.Add("EVENT $label : new PR") }

    if ($owner -eq $Agent) {
      if ($behind) { $out.Add("ACTION $label : not based on origin/main $($mainSha.Substring(0,7)) -> rebase/merge main, push, wait for new Validate") }
      elseif ($vState -in @('FAILURE', 'CANCELLED', 'TIMED_OUT')) { $out.Add("ACTION $label : fix CI and push") }
    }
    if ($Agent -eq 1 -and -not $pr.isDraft -and -not $behind -and $vState -eq 'SUCCESS') {
      $reviewed = if ($prev -and $prev.reviewed) { $prev.reviewed."$n" } else { $null }
      if ($reviewed -ne $head) { $out.Add("ACTION $label : ready for Orchestrator review/merge gate (owner Agent $owner)") }
    }
  }

  # handoff comments: lines like  HANDOFF -> Agent 3  (or ALL)
  # Only a line that STARTS with the marker counts; a mention inside another agent's text does not.
  $pat = "(?m)^\s*HANDOFF\s*(->|\u2192|to)\s*(Agent\s*$Agent\b|ALL\b)"
  $linePat = "^\s*HANDOFF\s*(->|\u2192|to)\s*(Agent\s*$Agent\b|ALL\b)"
  $items = @($prs | ForEach-Object { @{ kind = 'PR'; n = $_.number; c = $_.comments } }) +
           @($issues | ForEach-Object { @{ kind = 'Issue'; n = $_.number; c = $_.comments } })
  foreach ($it in $items) {
    foreach ($c in $it.c) {
      $key = "$($it.kind)$($it.n)"
      $last = if ($prev -and $prev.seen) { $prev.seen.$key } else { $null }
      if ($prev -and $c.body -match $pat -and (-not $last -or $c.createdAt -gt $last)) {
        $first = ($c.body -split "`n" | Where-Object { $_ -match $linePat } | Select-Object -First 1)
        $out.Add("ACTION $($it.kind) #$($it.n) comment $($c.createdAt): $first")
      }
      if (-not $snap.seen[$key] -or $c.createdAt -gt $snap.seen[$key]) { $snap.seen[$key] = $c.createdAt }
    }
  }

  $snap.reviewed = @{}
  if ($prev -and $prev.reviewed) { $prev.reviewed.PSObject.Properties | ForEach-Object { $snap.reviewed[$_.Name] = $_.Value } }
  if ($MarkReviewed -gt 0 -and $snap.prs["$MarkReviewed"]) {
    $snap.reviewed["$MarkReviewed"] = $snap.prs["$MarkReviewed"].head
    $out.Add("EVENT PR #$MarkReviewed head $($snap.reviewed["$MarkReviewed"].Substring(0,7)) marked reviewed")
  }
  $snap.updated = $stamp
  $snap | ConvertTo-Json -Depth 6 | Set-Content -Encoding ASCII $stateFile

  if (-not $prev) { $out.Add("EVENT baseline saved for Agent $Agent (main $($mainSha.Substring(0,7)), $($prs.Count) open PRs)") }
  if ($out.Count -eq 0) { Write-Output "IDLE agent=$Agent main=$($mainSha.Substring(0,7)) $stamp"; exit 0 }
  $out | ForEach-Object { Write-Output $_ }
  if (@($out | Where-Object { $_ -like 'ACTION*' -or $_ -like 'ALERT*' }).Count -gt 0) { exit 10 }
  exit 0
}
finally { Pop-Location }
