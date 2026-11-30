<#
.SYNOPSIS
  Envia um webhook assinado (HMAC-SHA256) para a API local, como o gateway faria.

.DESCRIPTION
  O staging do Juntos Se Faz não documenta a entrega de webhooks, então este script
  permite testar o endpoint /api/webhooks/juntosefaz de ponta a ponta.
  O id da cobrança (pix_...) aparece no Swagger, no banco ou na resposta de GET /api/orders/{id}.

.EXAMPLE
  .\scripts\simular-webhook.ps1 -GatewayId pix_0123456789abcdef -Status approved
#>
param(
    [Parameter(Mandatory = $true)] [string] $GatewayId,
    [ValidateSet('approved', 'declined', 'failed', 'expired', 'cancelled', 'refunded')]
    [string] $Status = 'approved',
    [string] $ApiUrl = 'http://localhost:5080',
    [string] $Secret = $env:Gateway__WebhookSecret
)

# Sem segredo na variável de ambiente, lê do arquivo .env na raiz do repositório.
if (-not $Secret) {
    $envFile = Join-Path $PSScriptRoot '..\.env'
    if (Test-Path $envFile) {
        $line = Get-Content $envFile | Where-Object { $_ -match '^\s*Gateway__WebhookSecret\s*=' } | Select-Object -First 1
        if ($line) { $Secret = ($line -split '=', 2)[1].Trim().Trim('"') }
    }
}
if (-not $Secret) { throw 'Defina Gateway__WebhookSecret (variável de ambiente ou arquivo .env).' }

$body = '{"id":"' + $GatewayId + '","type":"pix","status":"' + $Status + '"}'
$bodyBytes = [System.Text.Encoding]::UTF8.GetBytes($body)

$hmac = [System.Security.Cryptography.HMACSHA256]::new([System.Text.Encoding]::UTF8.GetBytes($Secret))
$signature = 'sha256=' + (($hmac.ComputeHash($bodyBytes) | ForEach-Object { $_.ToString('x2') }) -join '')

Write-Host "POST $ApiUrl/api/webhooks/juntosefaz"
Write-Host "Corpo: $body"
Invoke-RestMethod -Method Post -Uri "$ApiUrl/api/webhooks/juntosefaz" `
    -ContentType 'application/json' `
    -Headers @{ 'X-Webhook-Signature' = $signature } `
    -Body $bodyBytes
