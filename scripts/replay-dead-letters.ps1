<#
Pregled i ponovno slanje poruka iz dead-letter reda ("{red}.dead") nazad u red servisa.
Poruka zavrsi u .dead kad je servis ne obradi ni posle svih pokusaja (~12,5 min), kad
ponavljanje ne pomaze (npr. SMTP trajno odbije posiljaoca) ili kad
ne moze da je procita. /health servisa tada prijavljuje Degraded ("rabbitmq-dead-letters").

Preduslovi:
  - .env u korenu repoa (RABBITMQ_PASSWORD, opciono RABBITMQ_USER, RABBITMQ_UI_PORT)
  - RabbitMQ management UI dostupan (compose: rabbitmq, port 15672)

Pokretanje (iz korena repoa):
  pwsh ./scripts/replay-dead-letters.ps1 -Queue payments            # samo prikaz, nista ne menja
  pwsh ./scripts/replay-dead-letters.ps1 -Queue payments -Replay    # vrati sve poruke u red "payments"
  pwsh ./scripts/replay-dead-letters.ps1 -Queue groups -Replay -Count 1

Pre ponovnog slanja:
  - Popraviti uzrok (pogledati log servisa za EventId iz prikaza), inace poruka ponovo zavrsi u .dead.
  - Poruka se vraca na KRAJ reda, posle novijih dogadjaja. Handler-i su idempotentni, ali
    redosled se gubi: npr. vracen GroupConfirmed posle vec obradjenog EnrollmentCancelled
    napravice plan placanja za otkazan upis. Proveriti prikazane dogadjaje pre -Replay.
  - Svaka poruka se pre slanja upisuje u -BackupFile (JSON redovi), pa nista ne nestaje
    ako slanje ne uspe.
#>
param(
    [Parameter(Mandatory)][string]$Queue,
    [switch]$Replay,
    [int]$Count = 0,
    [string]$EnvFile = ".env",
    [string]$BackupFile = "dead-letters-$(Get-Date -Format 'yyyyMMdd-HHmmss').jsonl"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

# ---------- konfiguracija iz .env ----------
$envValues = @{}
if (-not (Test-Path $EnvFile)) { throw "Env file '$EnvFile' not found." }
foreach ($line in Get-Content $EnvFile) {
    if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)\s*$') { $envValues[$Matches[1]] = $Matches[2] }
}
function Get-Setting([string]$name, [string]$default) {
    if ($envValues.ContainsKey($name) -and $envValues[$name]) { return $envValues[$name] }
    if ($null -ne $default) { return $default }
    throw "$name is missing in $EnvFile."
}

$rabbitUser = Get-Setting "RABBITMQ_USER" "coursesite"
$rabbitPassword = Get-Setting "RABBITMQ_PASSWORD" $null
$rabbitUi = "http://localhost:$(Get-Setting 'RABBITMQ_UI_PORT' '15672')"
$pair = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes("${rabbitUser}:${rabbitPassword}"))
$headers = @{ Authorization = "Basic $pair" }
$deadQueue = "$Queue.dead"

function Invoke-Rabbit([string]$path, [object]$body) {
    Invoke-RestMethod -Method Post -Uri "$rabbitUi/api/$path" -Headers $headers `
        -ContentType "application/json" -Body ($body | ConvertTo-Json -Depth 10)
}

function Get-DeadCount {
    (Invoke-RestMethod -Uri "$rabbitUi/api/queues/%2F/$([uri]::EscapeDataString($deadQueue))" -Headers $headers).messages
}

function Describe($message) {
    $p = $message.properties
    $id = if ($p.PSObject.Properties['message_id']) { $p.message_id } else { "?" }
    $type = if ($p.PSObject.Properties['type']) { $p.type } else { "?" }
    "{0}  {1}" -f $type, $id
}

$total = Get-DeadCount
Write-Host "$deadQueue has $total message(s)."
if ($total -eq 0) { exit 0 }
$limit = if ($Count -gt 0) { [Math]::Min($Count, $total) } else { $total }

if (-not $Replay) {
    # Prikaz: poruke se uzimaju i odmah vracaju u isti red (ack_requeue_true).
    $messages = Invoke-Rabbit "queues/%2F/$([uri]::EscapeDataString($deadQueue))/get" @{
        count = $limit; ackmode = "ack_requeue_true"; encoding = "auto"; truncate = 2000 }
    foreach ($m in $messages) { Write-Host "  $(Describe $m)" }
    Write-Host "`nNothing changed. Fix the cause, then run again with -Replay."
    exit 0
}

$replayed = 0
for ($i = 0; $i -lt $limit; $i++) {
    $message = @(Invoke-Rabbit "queues/%2F/$([uri]::EscapeDataString($deadQueue))/get" @{
        count = 1; ackmode = "ack_requeue_false"; encoding = "auto" })[0]
    if ($null -eq $message) { break }

    # Rezerva pre slanja: poruka je vec skinuta iz .dead reda.
    ($message | ConvertTo-Json -Depth 10 -Compress) | Add-Content -Path $BackupFile

    # Samo osnovna svojstva; x-death i ostala zaglavlja iz .dead reda se ne prenose.
    $source = $message.properties
    $properties = @{ delivery_mode = 2 }
    foreach ($name in "message_id", "type", "content_type", "timestamp") {
        if ($source.PSObject.Properties[$name]) { $properties[$name] = $source.$name }
    }

    # Podrazumevani exchange + ime reda: poruka ide samo ovom servisu, ne svim pretplatnicima.
    $result = Invoke-Rabbit "exchanges/%2F/amq.default/publish" @{
        properties = $properties; routing_key = $Queue
        payload = $message.payload; payload_encoding = $message.payload_encoding }
    if (-not $result.routed) { throw "Queue '$Queue' does not exist; message saved in $BackupFile." }

    Write-Host "  replayed $(Describe $message)"
    $replayed++
}

Write-Host "`nReplayed $replayed message(s) to $Queue. Backup: $BackupFile"
