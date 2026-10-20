<#
.SYNOPSIS
  Sprint 1 smoke test (Issue #15): drives a RUNNING LeadDiscovery host over real HTTP.

.DESCRIPTION
  register -> campaign + mock ICP proposal -> ICP approval -> research job (API, same cookie) ->
  worker -> lead list + detail -> tenant isolation -> sign out.
  Every check prints PASS/FAIL; any FAIL makes the exit code 1. The host is expected to use mock AI and the mock
  source only (DEMO). This script never talks to a live LLM or platform.

.EXAMPLE
  pwsh -File scripts/smoke.ps1 -BaseUrl http://127.0.0.1:5080
#>
param(
  [string]$BaseUrl = 'http://127.0.0.1:5080',
  [int]$WorkerTimeoutSeconds = 90
)

$ErrorActionPreference = 'Stop'
$script:failures = New-Object System.Collections.Generic.List[string]

function Check([string]$name, [bool]$ok, [string]$detail = '') {
  if ($ok) { Write-Output "PASS  $name" }
  else { Write-Output "FAIL  $name $detail"; $script:failures.Add($name) }
}

function NewSession {
  $handler = [System.Net.Http.HttpClientHandler]::new()
  $handler.AllowAutoRedirect = $false
  $handler.UseCookies = $true
  $handler.CookieContainer = [System.Net.CookieContainer]::new()
  $client = [System.Net.Http.HttpClient]::new($handler)
  $client.Timeout = [TimeSpan]::FromSeconds(60)
  $client
}

# Returns an object with StatusCode (int), Content (string) and Headers.Location (string or $null).
function Send($session, [string]$method, [string]$path, $body = $null, [hashtable]$headers = @{}) {
  $req = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::new($method), "$BaseUrl$path")
  foreach ($k in $headers.Keys) {
    if ($k -eq 'Content-Type') { continue }
    $req.Headers.TryAddWithoutValidation($k, [string]$headers[$k]) | Out-Null
  }
  if ($null -ne $body) {
    if ($body -is [hashtable]) {
      $pairs = [System.Collections.Generic.List[System.Collections.Generic.KeyValuePair[string, string]]]::new()
      foreach ($k in $body.Keys) { $pairs.Add([System.Collections.Generic.KeyValuePair[string, string]]::new([string]$k, [string]$body[$k])) }
      $req.Content = [System.Net.Http.FormUrlEncodedContent]::new($pairs)
    }
    else {
      $req.Content = [System.Net.Http.StringContent]::new([string]$body, [System.Text.Encoding]::UTF8, 'application/json')
    }
  }
  $resp = $session.SendAsync($req).GetAwaiter().GetResult()
  $text = $resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
  $loc = if ($resp.Headers.Location) { $resp.Headers.Location.OriginalString } else { $null }
  [pscustomobject]@{ StatusCode = [int]$resp.StatusCode; Content = $text; Headers = [pscustomobject]@{ Location = $loc } }
}

function Token($session, [string]$path) {
  $r = Send $session 'GET' $path
  $m = [regex]::Match($r.Content, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"')
  if (-not $m.Success) { throw "No antiforgery token on $path (HTTP $($r.StatusCode))" }
  [System.Net.WebUtility]::HtmlDecode($m.Groups[1].Value)
}

function Form($session, [string]$path, [hashtable]$fields) {
  $fields['__RequestVerificationToken'] = Token $session $path
  Send $session 'POST' $path $fields
}

function Location($r) { if ($r.Headers.Location) { [string]$r.Headers.Location } else { '' } }

$password = 'Str0ng!Passw0rd'

# 1. Host and anonymous behaviour
$health = Send (NewSession) 'GET' '/health'
Check 'health endpoint is 200' ($health.StatusCode -eq 200) "HTTP $($health.StatusCode)"

$anon = NewSession
$root = Send $anon 'GET' '/'
Check 'anonymous / redirects to sign-in' ($root.StatusCode -eq 302 -and (Location $root) -match '/account/login') "HTTP $($root.StatusCode) $(Location $root)"
$api = Send $anon 'GET' '/api/v1/campaigns'
Check 'anonymous API call is 401 without redirect' ($api.StatusCode -eq 401 -and -not (Location $api)) "HTTP $($api.StatusCode)"
$loginPage = Send $anon 'GET' '/account/login'
Check 'login page renders' ($loginPage.StatusCode -eq 200) "HTTP $($loginPage.StatusCode)"
$css = [regex]::Match($loginPage.Content, 'href="([^"]+\.css[^"]*)"')
if ($css.Success) {
  $asset = Send $anon 'GET' ([System.Net.WebUtility]::HtmlDecode($css.Groups[1].Value))
  Check 'static assets load before sign-in' ($asset.StatusCode -eq 200) "HTTP $($asset.StatusCode)"
}

# 2. Register (Identity cookie)
$alice = NewSession
$email = "smoke-$([guid]::NewGuid().ToString('N'))@example.test"
$reg = Form $alice '/account/register' @{ Email = $email; Password = $password; ConfirmPassword = $password }
Check 'register succeeds and redirects' ($reg.StatusCode -eq 302) "HTTP $($reg.StatusCode)"
$landing = Send $alice 'GET' '/'
Check 'signed-in / goes to /campaigns' ($landing.StatusCode -eq 302 -and (Location $landing) -eq '/campaigns') "HTTP $($landing.StatusCode) $(Location $landing)"
$list = Send $alice 'GET' '/campaigns'
Check '/campaigns renders with DEMO marker' ($list.StatusCode -eq 200 -and $list.Content -match 'DEMO') "HTTP $($list.StatusCode)"

# 3. Campaign + mock ICP
$created = Form $alice '/campaigns/new' @{
  Name = 'Smoke virtual cards'; Description = 'Travel-friendly virtual cards without foreign fees'
  SalesModel = 'B2C'; Country = 'GB'; TargetIndustries = 'Fintech'; UseIcpProposal = 'true'
}
Check 'campaign created and redirected to ICP review' ($created.StatusCode -eq 302) "HTTP $($created.StatusCode)"
$cm = [regex]::Match((Location $created), '/campaigns/([0-9a-f-]{36})/icp')
Check 'campaign id present in redirect' $cm.Success (Location $created)
if (-not $cm.Success) { Write-Output "ABORT cannot continue without a campaign id"; exit 1 }
$campaignId = $cm.Groups[1].Value

$review = Send $alice 'GET' "/campaigns/$campaignId/icp"
Check 'ICP review page renders with mock/DEMO badge' ($review.StatusCode -eq 200 -and $review.Content -match 'badge-demo') "HTTP $($review.StatusCode)"
$proposalId = [System.Net.WebUtility]::HtmlDecode([regex]::Match($review.Content, 'name="ProposalId" value="([^"]+)"').Groups[1].Value)
$pver = [System.Net.WebUtility]::HtmlDecode([regex]::Match($review.Content, 'name="ProposalVersion" value="([^"]+)"').Groups[1].Value)
Check 'mock ICP proposal present' ($proposalId -ne '' -and $pver -ne '')

$approved = Form $alice "/campaigns/$campaignId/icp" @{
  ProposalId = $proposalId; ProposalVersion = $pver; Segments = 'Everyday card users'; Countries = 'GB'
  Industries = ''; SubIndustries = ''; CompanySizes = ''; JobTitles = ''; Interests = 'travel'
  PositiveKeywords = 'virtual card'; NegativeKeywords = ''; NeedSignals = 'foreign transaction fees'; PlatformSuggestions = 'Mock'
}
Check 'ICP approval succeeds' ($approved.StatusCode -eq 302) "HTTP $($approved.StatusCode)"

$before = Send $alice 'GET' "/campaigns/$campaignId/leads"
Check 'lead page is empty-but-OK before research' ($before.StatusCode -eq 200) "HTTP $($before.StatusCode)"

# 4. Research job: the page offers the button (approved ICP), the POST action starts the job
$icpPage = Send $alice 'GET' "/campaigns/$campaignId/leads"
Check 'lead page offers the start-research form once the ICP is approved' ($icpPage.Content -match "action=""/campaigns/$campaignId/research""")
$noToken = Send $alice 'POST' "/campaigns/$campaignId/research" @{}
Check 'research POST without antiforgery token is rejected (400)' ($noToken.StatusCode -eq 400) "HTTP $($noToken.StatusCode)"
$startToken = Token $alice "/campaigns/$campaignId/leads"
$start = Send $alice 'POST' "/campaigns/$campaignId/research" @{ __RequestVerificationToken = $startToken }
Check 'research start via the page redirects to the lead page with a job id' ($start.StatusCode -eq 302 -and (Location $start) -match "/campaigns/$campaignId/leads\?.*job=") "HTTP $($start.StatusCode) $(Location $start)"
$jm = [regex]::Match((Location $start), 'job=([0-9a-fA-F-]{36})')
$jobId = if ($jm.Success) { $jm.Groups[1].Value } else { '' }
$statusPage = Send $alice 'GET' (Location $start)
Check 'lead page shows the research status' ($statusPage.StatusCode -eq 200 -and $statusPage.Content -match 'data-research-status') "HTTP $($statusPage.StatusCode)"

# API contract: the same cookie works, CSRF is enforced on the API too
$csrfResp = Send $alice 'GET' '/api/v1/security/csrf-token'
$csrf = ($csrfResp.Content | ConvertFrom-Json).requestToken
Check 'CSRF token endpoint answers' ($csrfResp.StatusCode -eq 200 -and $csrf) "HTTP $($csrfResp.StatusCode)"
$noCsrf = Send $alice 'POST' "/api/v1/campaigns/$campaignId/research-jobs" '{"sources":["Mock"]}' @{ 'Content-Type' = 'application/json' }
Check 'API POST without CSRF token is 400' ($noCsrf.StatusCode -eq 400) "HTTP $($noCsrf.StatusCode)"
# 5. The real BackgroundService worker picks the job up
$status = ''
$deadline = (Get-Date).AddSeconds($WorkerTimeoutSeconds)
while ($jobId -and (Get-Date) -lt $deadline) {
  $s = Send $alice 'GET' "/api/v1/campaigns/$campaignId/research-jobs/$jobId"
  $status = ($s.Content | ConvertFrom-Json).status
  if ($status -in @('Completed', 'Failed', 'Blocked', 'Cancelled')) { break }
  Start-Sleep -Seconds 2
}
Check 'research job reaches Completed' ($status -eq 'Completed') "status=$status"

# 6. Leads: list, detail, mock labelling, no internal fields
$leads = Send $alice 'GET' "/campaigns/$campaignId/leads"
Check 'lead page shows mock candidates' ($leads.StatusCode -eq 200 -and $leads.Content -match 'demo_') "HTTP $($leads.StatusCode)"
Check 'lead page is labelled DEMO / mock' ($leads.Content -match 'badge-demo' -and $leads.Content -match 'DEMO')
Check 'no internal source key leaks into HTML' ($leads.Content -notmatch 'sourceKey|Mock:demo-c-')
$du = [regex]::Match($leads.Content, 'data-detail-url="([^"]+)"')
Check 'lead detail link present' $du.Success
if ($du.Success) {
  $detailUrl = [System.Net.WebUtility]::HtmlDecode($du.Groups[1].Value)
  $detail = Send $alice 'GET' $detailUrl $null @{ 'X-Requested-With' = 'fetch' }
  Check 'lead detail fragment is 200' ($detail.StatusCode -eq 200 -and $detail.Content.Length -gt 0) "HTTP $($detail.StatusCode)"
}
$apiLeads = Send $alice 'GET' "/api/v1/campaigns/$campaignId/leads"
$page = $apiLeads.Content | ConvertFrom-Json
Check 'API lead list uses items/page/pageSize/totalCount envelope' (
  $apiLeads.StatusCode -eq 200 -and $page.PSObject.Properties.Name -contains 'items' -and $page.PSObject.Properties.Name -contains 'totalCount' -and
  $page.PSObject.Properties.Name -notcontains 'totalItems' -and $page.PSObject.Properties.Name -notcontains 'totalPages')
Check 'API leads exist and carry mock source' ($page.totalCount -gt 0 -and $page.items[0].candidate.isMock -eq $true -and $page.items[0].candidate.sourceType -eq 'Mock')
Check 'API list leaks no internal ids' ($apiLeads.Content -notmatch 'sourceKey|sourceExternalId')
Check 'API score comes from the backend (non-null for analysed leads)' ($null -ne $page.items[0].score)

# 7. Tenant isolation
$bob = NewSession
$bemail = "smoke-$([guid]::NewGuid().ToString('N'))@example.test"
$breg = Form $bob '/account/register' @{ Email = $bemail; Password = $password; ConfirmPassword = $password }
Check 'second user registers' ($breg.StatusCode -eq 302) "HTTP $($breg.StatusCode)"
foreach ($path in @("/campaigns/$campaignId/icp", "/campaigns/$campaignId/leads", "/campaigns/$campaignId/edit", "/api/v1/campaigns/$campaignId", "/api/v1/campaigns/$campaignId/leads")) {
  $r = Send $bob 'GET' $path
  Check "other user gets 404 for $path" ($r.StatusCode -eq 404 -and $r.Content -notmatch 'Smoke virtual cards|demo_') "HTTP $($r.StatusCode)"
}

# 8. Sign out
$lt = Token $alice '/campaigns'
$out = Send $alice 'POST' '/account/logout' @{ __RequestVerificationToken = $lt }
Check 'logout succeeds' ($out.StatusCode -eq 302) "HTTP $($out.StatusCode)"
$after = Send $alice 'GET' "/campaigns/$campaignId/leads"
Check 'after logout pages redirect to sign-in' ($after.StatusCode -eq 302 -and (Location $after) -match '/account/login') "HTTP $($after.StatusCode)"
$afterApi = Send $alice 'GET' '/api/v1/campaigns'
Check 'after logout API is 401' ($afterApi.StatusCode -eq 401) "HTTP $($afterApi.StatusCode)"

if ($script:failures.Count -gt 0) {
  Write-Output ''
  Write-Output "SMOKE FAILED: $($script:failures.Count) check(s): $($script:failures -join '; ')"
  exit 1
}
Write-Output ''
Write-Output 'SMOKE PASSED (mock/DEMO data only; no live LLM or platform was contacted).'
