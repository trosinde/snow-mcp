<#
.SYNOPSIS
  Spike: Kommt man ohne API-Key mit der eigenen SSO-Browser-Sitzung an die ServiceNow-REST-APIs?
  Nur lesend. Bestellt nichts, ändert nichts. Keine Admin-Rechte nötig.

.VORBEREITUNG (einmalig, ~2 Minuten)
  1. In Edge bei ServiceNow anmelden (SSO), z. B. https://<instanz>.service-now.com/sp
  2. F12 -> Konsole -> eingeben:  g_ck   -> Wert kopieren  (= X-UserToken, Anti-CSRF-Token)
     (Im Service Portal ggf. stattdessen: window.NOW.g_ck oder angular.element(document).injector().get('$window').g_ck)
  3. F12 -> Netzwerk -> beliebige Anfrage an die Instanz -> Request Headers -> "Cookie" komplett kopieren
  4. In PowerShell (NICHT in die Historie schreiben, Werte sind wie ein Passwort):
       $env:SNOW_INSTANCE = "https://<instanz>.service-now.com"
       $env:SNOW_COOKIE   = Read-Host "Cookie"
       $env:SNOW_TOKEN    = Read-Host "g_ck"
  5. .\Test-SnowAccess.ps1
#>

$ErrorActionPreference = 'Stop'
$base   = $env:SNOW_INSTANCE.TrimEnd('/')
$cookie = $env:SNOW_COOKIE
$token  = $env:SNOW_TOKEN
if (-not $base) { throw "SNOW_INSTANCE fehlt" }

function Invoke-Probe($name, $path, [switch]$NoAuth) {
    $headers = @{ Accept = 'application/json' }
    if (-not $NoAuth) {
        if ($cookie) { $headers['Cookie'] = $cookie }
        if ($token)  { $headers['X-UserToken'] = $token }
    }
    try {
        $r = Invoke-WebRequest -Uri "$base$path" -Headers $headers -UseBasicParsing -MaximumRedirection 0
        $json = $r.Content | ConvertFrom-Json
        $n = if ($json.result -is [array]) { $json.result.Count } elseif ($json.result) { 1 } else { 0 }
        [pscustomobject]@{ Test=$name; Status=$r.StatusCode; Ergebnis="OK, $n Einträge"; LoggedIn=$r.Headers['X-SessionLoggedIn'] }
    } catch {
        $code = $_.Exception.Response.StatusCode.value__
        [pscustomobject]@{ Test=$name; Status=$code; Ergebnis=$_.Exception.Message.Split("`n")[0]; LoggedIn='' }
    }
}

$results = @(
  Invoke-Probe '0 Ohne Auth (erwartet 401)'        '/api/now/table/sys_user?sysparm_limit=1' -NoAuth
  Invoke-Probe '1 Wer bin ich'                     '/api/now/ui/user/current_user'
  Invoke-Probe '2 Kataloge sehen'                  '/api/sn_sc/servicecatalog/catalogs?sysparm_limit=5'
  Invoke-Probe '3 Katalog-Items: Software/Lizenz'  '/api/sn_sc/servicecatalog/items?sysparm_text=software&sysparm_limit=10'
  Invoke-Probe '4 Katalog-Items: Onboarding'       '/api/sn_sc/servicecatalog/items?sysparm_text=onboarding&sysparm_limit=10'
  Invoke-Probe '5 Eigene Requests lesen'           '/api/now/table/sc_req_item?sysparm_query=opened_byDYNAMIC90d1921e5f510100a9ad2572f2b477fe&sysparm_limit=5&sysparm_fields=number,short_description,state'
  Invoke-Probe '6 Eigene Incidents lesen'          '/api/now/table/incident?sysparm_query=caller_idDYNAMIC90d1921e5f510100a9ad2572f2b477fe&sysparm_limit=5&sysparm_fields=number,short_description,state'
)
$results | Format-Table -AutoSize

Write-Host "`nNächster Schritt: Bei OK in Test 3/4 die sys_id eines passenden Items notieren und"
Write-Host "  /api/sn_sc/servicecatalog/items/<sys_id>  abrufen -> zeigt die Pflichtfelder (Variablen) fürs Bestellen."
Write-Host "Bestellen (POST .../items/<sys_id>/order_now) erst nach Rücksprache testen – erzeugt ein echtes Ticket."
