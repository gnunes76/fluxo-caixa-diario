# Prova o requisito central: Lançamentos continua funcionando com o Consolidado fora,
# e o saldo converge sem perda quando ele volta.
# Uso (com o ambiente no ar): pwsh ./scripts/teste-resiliencia.ps1
$ErrorActionPreference = 'Stop'
$lanc = 'http://localhost:8080'
$cons = 'http://localhost:8081'
$hoje = (Get-Date).ToUniversalTime().ToString('yyyy-MM-dd')

$token = (Invoke-RestMethod -Method Post -Uri "$lanc/dev/token" -ContentType 'application/json' `
    -Body (@{ comercianteId = 'comerciante-resiliencia' } | ConvertTo-Json)).token
$h = @{ Authorization = "Bearer $token" }

function Lancar($tipo, $valor) {
    $corpo = @{ tipo = $tipo; valor = $valor; dataCompetencia = $hoje; descricao = "teste $tipo" } | ConvertTo-Json
    Invoke-RestMethod -Method Post -Uri "$lanc/lancamentos" -Headers $h -ContentType 'application/json' -Body $corpo | Out-Null
}
function Saldo { (Invoke-RestMethod -Uri "$cons/consolidado/$hoje" -Headers $h).saldo }

$antes = Saldo
Write-Host "1) Saldo inicial do dia: $antes"

Lancar 'Credito' 100
Lancar 'Debito' 30
Start-Sleep -Seconds 8   # consistência eventual + cache de 5 s
$depois = Saldo
Write-Host "2) Após +100 e -30: $depois (esperado: $($antes + 70))"

Write-Host "3) Derrubando o consolidador e a API de consolidado..."
docker compose stop consolidador consolidado-api | Out-Null
Lancar 'Credito' 50
Write-Host "   Lançamento aceito com o consolidado FORA (HTTP 201)."

Write-Host "4) Subindo de novo..."
docker compose start consolidador consolidado-api | Out-Null
docker compose restart balanceador | Out-Null   # o Nginx relê os endereços das réplicas
Start-Sleep -Seconds 15
$final = Saldo
Write-Host "5) Saldo final: $final (esperado: $($antes + 120))"

if ($final -eq ($antes + 120)) { Write-Host 'OK: nenhum lançamento perdido.' -ForegroundColor Green }
else { Write-Host 'FALHOU: saldo divergente.' -ForegroundColor Red; exit 1 }
