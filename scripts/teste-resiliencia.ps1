# Prova o requisito central: Lançamentos continua funcionando com o Consolidado fora,
# e o saldo converge sem perda quando ele volta. Depois prova o estorno e o reprocessamento do dia.
# Uso (com o ambiente no ar): pwsh ./scripts/teste-resiliencia.ps1
$ErrorActionPreference = 'Stop'
$lancamentos = 'http://localhost:8080'
$consolidado = 'http://localhost:8081'
# "Hoje" é o dia do caixa no fuso do comerciante (ADR-0009), e não o dia em UTC.
$hoje = [TimeZoneInfo]::ConvertTimeBySystemTimeZoneId([DateTime]::UtcNow, 'America/Sao_Paulo').ToString('yyyy-MM-dd')

$token = (Invoke-RestMethod -Method Post -Uri "$lancamentos/dev/token" -ContentType 'application/json' `
    -Body (@{ comercianteId = 'comerciante-resiliencia' } | ConvertTo-Json)).token
$cabecalhos = @{ Authorization = "Bearer $token" }

function Lancar($tipo, $valor) {
    $corpo = @{ tipo = $tipo; valor = $valor; dataCompetencia = $hoje; descricao = "teste $tipo" } | ConvertTo-Json
    Invoke-RestMethod -Method Post -Uri "$lancamentos/lancamentos" -Headers $cabecalhos -ContentType 'application/json' -Body $corpo
}
function Saldo { (Invoke-RestMethod -Uri "$consolidado/consolidado/$hoje" -Headers $cabecalhos).saldo }

$antes = Saldo
Write-Host "1) Saldo inicial do dia: $antes"

Lancar 'Credito' 100 | Out-Null
Lancar 'Debito' 30 | Out-Null
Start-Sleep -Seconds 8   # consistência eventual + cache de 5 s
$depois = Saldo
Write-Host "2) Após +100 e -30: $depois (esperado: $($antes + 70))"

Write-Host "3) Derrubando o consolidador e a API de consolidado..."
docker compose stop consolidador consolidado-api | Out-Null
$credito50 = Lancar 'Credito' 50
Write-Host "   Lançamento aceito com o consolidado FORA (HTTP 201)."

Write-Host "4) Subindo de novo..."
docker compose start consolidador consolidado-api | Out-Null
docker compose restart balanceador | Out-Null   # o Nginx relê os endereços das réplicas
Start-Sleep -Seconds 15
$final = Saldo
Write-Host "5) Saldo final: $final (esperado: $($antes + 120))"

if ($final -eq ($antes + 120)) { Write-Host 'OK: nenhum lançamento perdido.' -ForegroundColor Green }
else { Write-Host 'FALHOU: saldo divergente.' -ForegroundColor Red; exit 1 }

Write-Host "6) Estornando o crédito de 50 (lançado com o consolidado fora)..."
Invoke-RestMethod -Method Post -Uri "$lancamentos/lancamentos/$($credito50.id)/estorno" -Headers $cabecalhos | Out-Null
Start-Sleep -Seconds 8
$aposEstorno = Saldo
Write-Host "   Saldo após o estorno: $aposEstorno (esperado: $($antes + 70))"
if ($aposEstorno -ne ($antes + 70)) { Write-Host 'FALHOU: estorno não refletiu no saldo.' -ForegroundColor Red; exit 1 }

Write-Host "7) Tentando estornar o mesmo lançamento de novo (deve ser recusado com 409)..."
try {
    Invoke-RestMethod -Method Post -Uri "$lancamentos/lancamentos/$($credito50.id)/estorno" -Headers $cabecalhos | Out-Null
    Write-Host 'FALHOU: segundo estorno foi aceito.' -ForegroundColor Red; exit 1
}
catch {
    if ([int]$_.Exception.Response.StatusCode -ne 409) { Write-Host "FALHOU: esperado 409, veio $($_.Exception.Response.StatusCode)" -ForegroundColor Red; exit 1 }
    Write-Host 'OK: estorno duplicado recusado (409).' -ForegroundColor Green
}

Write-Host "8) Reprocessando o dia (reenvia os eventos e reconstrói o saldo; o saldo não pode mudar)..."
$reprocessamento = Invoke-RestMethod -Method Post -Uri "$lancamentos/lancamentos/reprocessamento?data=$hoje" -Headers $cabecalhos
Write-Host "   Eventos reenviados: $($reprocessamento.eventosReenviados)"
Start-Sleep -Seconds 10
$aposReprocessar = Saldo
Write-Host "   Saldo após reprocessar: $aposReprocessar (esperado: $($antes + 70))"
if ($aposReprocessar -ne ($antes + 70)) { Write-Host 'FALHOU: reprocessamento alterou o saldo.' -ForegroundColor Red; exit 1 }
Write-Host 'OK: reprocessamento idempotente (nada somado em dobro).' -ForegroundColor Green
