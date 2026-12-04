# Fluxo de Caixa Diário

Solução para o desafio de arquitetura de soluções: um comerciante registra **lançamentos** (débitos e créditos) e consulta o **saldo diário consolidado**.

**Em uma frase:** dois serviços com bancos próprios, ligados por eventos assíncronos (fila + padrão Outbox). Se o consolidado cair, os lançamentos continuam funcionando, e o saldo se atualiza sozinho quando ele volta.

![Contêineres](https://www.plantuml.com/plantuml/svg/VLHTQjj047xNAQRkYqJJ148UGbjA7DdvGx5bIsdearbBQsU9j6jsLwxJKkWTUeBGXq2Wfz1DUfBEIh8iAoOW4DBEpFVDDz_iYT94wYnDuF1z9BYcZ5D9bVM6yIZ9OWgVtAC3zsZYuXanPvyjh_jrU1DElFvPE1bVdb-4jcDffXCAW_plac8b-FVhDvYC_Baizm7Eacmb0EkvXAq8z5Z-A9cmB9zA9RWTYPJAY14ai0STT_FLmSyndJEb9O64yFo9f9HheO02ybLPeWa8K2I9nNx7iO87fMawwQ-qpU859ljIB6aifC5cCQQocCH5sM4tqtU71yFBdek9wynJaV6Oo0TxPXXZs3RpZWC_B81Q3fiic4TuX85T_zA4UGsI1iPzkmVTmDyVz4DCanIEpTyl944YsCHSakLsPnzXaKqJ5k7ficnrGHC18jDJiJ8zDk1xKpkULlYd-1Ax6FX2wRcamSWpNyrJi6Tcve1CbbGQOHoaj1DfbD6CsZEM4AC9lWnIHR0O4fbEcRuULH1HYR0UNIp0ZZEPFw8_77W7FM_Kgcz_4_AUocBwN0cZ3avjBM2XtZ7S5Z7cPtTHA1IHU2qJyCe6O1w6D97WJCYKcBcd2w4nYkxIpm1kz1FG8F1Ilg24AFqBT3CZAIAg5EQeTcTeaGgYiaWBOBT3t9QxQqopBDXuT8SRa4aj78FtqxB6DDdUeuqrwmrgB4tISib56Fh1mLKm7E1yhcv3BBghOjN9ItQ5wAyKgjdKXZrlMn_ZI-y19v1IXQD3qboH_2d_KqXbXj0gLrdIhtPcb_SAmroF_2grpAZzrkTQqZbfchaHl0whRTBL6UxkTrBrRJVCvRoWMERKkLx-l3tChOJ9pQQhylAgRWajxYalY5MNLHrSrdqzs0ekXhTuNP_t1psygayeZ_6-j_u3)

## Documentação
| Documento | Conteúdo |
|---|---|
| [1. Requisitos](docs/01-requisitos.md) | Funcionais, regras de negócio e não funcionais **com métricas** |
| [2. Domínios e capacidades](docs/02-dominios-e-capacidades.md) | Domínios funcionais, capacidades de negócio, referência BIAN |
| [3. Arquitetura](docs/03-arquitetura.md) | Visões de negócio, dados, aplicação e tecnologia; diagramas C4; escalabilidade, resiliência, segurança, observabilidade |
| [4. Custos](docs/04-custos.md) | Estimativa de infraestrutura e licenças |
| [5. Transição e evolução](docs/05-evolucao.md) | Arquitetura de transição, melhorias, trade-offs |
| [Decisões (ADRs)](docs/adr/README.md) | Cada escolha com alternativas e consequências (inclui como DDD e SOLID foram aplicados) |

## Como os requisitos centrais são atendidos
| Requisito do enunciado | Solução | Como verificar |
|---|---|---|
| Lançamentos não pode cair se o consolidado cair | Fila + Outbox; Lançamentos não chama o consolidado | `scripts/teste-resiliencia.ps1` |
| 50 req/s no consolidado, máx. 5% de perda | Saldo pré-calculado + cache + 2 instâncias | `docker compose --profile carga run --rm k6` |
| Nenhum lançamento perdido nem contado duas vezes | Outbox (pelo menos uma vez) + consumidor idempotente | Teste de resiliência e testes unitários |

## Tecnologias
C# / .NET 10 LTS (ASP.NET Core minimal APIs) · PostgreSQL 16 · RabbitMQ 3 · Dapper · Nginx (balanceador local) · xUnit · k6 · Docker Compose · C4-PlantUML.

## Integração contínua
A cada push, o GitHub Actions ([ci.yml](.github/workflows/ci.yml)) compila, roda os testes unitários, sobe o ambiente completo e executa os testes de **resiliência** e de **carga**. O resultado fica na aba *Actions* do repositório.

## Como rodar
**Sem instalar nada:** abra o repositório no **GitHub Codespaces** (*Code → Codespaces → Create codespace*). O ambiente já vem com .NET 10, Docker e PowerShell ([devcontainer.json](.devcontainer/devcontainer.json)); siga os comandos abaixo no terminal do Codespace.

**Localmente:** basta o Docker Desktop (ou Docker Engine com Compose). Não é preciso instalar o .NET: a compilação acontece dentro dos contêineres.

```bash
docker compose up --build -d
```

> Se você já tinha subido uma versão anterior, recrie o banco para pegar o esquema novo: `docker compose down -v` antes do `up`.

Sobem: PostgreSQL, RabbitMQ, **2 instâncias** de cada API, **2 consolidadores** e o balanceador Nginx.

| Endereço | O quê |
|---|---|
| http://localhost:8080/painel/ | **Painel de testes**: gera token, lança, estorna e mostra o saldo do dia e as filas, atualizando sozinho |
| http://localhost:8080/swagger | API de Lançamentos (via balanceador) |
| http://localhost:8081/swagger | API de Consolidado (via balanceador) |
| http://localhost:15672 | Painel do RabbitMQ (guest / guest) |

### Em um servidor com Docker, sem compilar (ex.: TrueNAS)
A cada push no `main`, o GitHub Actions publica imagens prontas em `ghcr.io/gnunes76/fluxo-caixa-diario` (uma etiqueta por serviço; as versões antigas são apagadas a cada publicação). O arquivo [docker-compose.servidor.yml](docker-compose.servidor.yml) usa essas imagens: basta colá-lo no TrueNAS (*Apps → Discover Apps → ⋮ → Install via YAML*) ou rodar `docker compose -f docker-compose.servidor.yml up -d` em qualquer máquina com Docker. As APIs ficam nas portas **18080** (Lançamentos) e **18081** (Consolidado); o painel de testes em **18080/painel/**; o painel do RabbitMQ na **15672**.

### Exemplo de uso (PowerShell)
```powershell
# 1. Token de desenvolvimento (só existe no ambiente Development)
$token = (Invoke-RestMethod -Method Post http://localhost:8080/dev/token -ContentType 'application/json' -Body '{"comercianteId":"loja-1"}').token
$h = @{ Authorization = "Bearer $token" }
$hoje = (Get-Date).ToUniversalTime().ToString('yyyy-MM-dd')

# 2. Lançamentos
Invoke-RestMethod -Method Post http://localhost:8080/lancamentos -Headers $h -ContentType 'application/json' -Body "{""tipo"":""Credito"",""valor"":250.00,""dataCompetencia"":""$hoje"",""descricao"":""Vendas da manhã""}"
Invoke-RestMethod -Method Post http://localhost:8080/lancamentos -Headers $h -ContentType 'application/json' -Body "{""tipo"":""Debito"",""valor"":80.00,""dataCompetencia"":""$hoje"",""descricao"":""Fornecedor""}"

# 3. Saldo consolidado (em poucos segundos)
Invoke-RestMethod http://localhost:8081/consolidado/$hoje -Headers $h
```

### Endpoints
| Serviço | Método e rota | Descrição |
|---|---|---|
| Lançamentos | `POST /lancamentos` | Registra crédito ou débito (`tipo`, `valor`, `dataCompetencia`, `descricao`) |
| Lançamentos | `POST /lancamentos/{id}/estorno` | Estorna um lançamento (cria o oposto, ligado ao original; uma vez só) |
| Lançamentos | `GET /lancamentos/{id}` | Consulta um lançamento |
| Lançamentos | `GET /lancamentos?data=AAAA-MM-DD` | Lista os lançamentos do dia |
| Consolidado | `GET /consolidado/{AAAA-MM-DD}` | Saldo do dia: créditos, débitos, saldo, quantidade |
| Ambos | `GET /health` | Saúde (usado pelo balanceador) |

### Testes
```bash
# Unitários (sem instalar o .NET, usando a imagem do SDK):
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test
# ou, com o .NET 10 SDK instalado:
dotnet test

# Resiliência (derruba o consolidado, lança, sobe de novo, confere o saldo e testa o estorno):
pwsh ./scripts/teste-resiliencia.ps1

# Carga (50 req/s por 60 s no consolidado):
docker compose --profile carga run --rm k6
```

### Operação
- **Mensagens com erro** vão para a fila `consolidado.lancamentos.dlq` (visível no painel do RabbitMQ). Depois de corrigida a causa, podem ser movidas de volta para `consolidado.lancamentos` pelo próprio painel (*Move messages*). Reprocessar é seguro: o consumidor é idempotente.
- **Atraso da consolidação:** acompanhar a profundidade da fila e o outbox pendente (`SELECT count(*) FROM outbox WHERE publicado_em IS NULL`).

## Estrutura
```
src/
  FluxoCaixa.Comum/              contrato do evento, topologia da fila, autenticação JWT
  FluxoCaixa.Lancamentos.Api/    API de escrita: Dominio (Lancamento, Dinheiro), Aplicacao (casos de uso),
                                 Dados (repositório + outbox), Mensageria (publicador e envio)
  FluxoCaixa.Consolidado.Worker/ consolidador: Dominio (CalculoSaldo), Aplicacao (ServicoConsolidacao),
                                 Dados (repositório idempotente), consumidor da fila
  FluxoCaixa.Consolidado.Api/    API de leitura do saldo
tests/FluxoCaixa.Testes/         testes unitários (xUnit)
infra/                           Dockerfile, Nginx, painel de testes (painel/index.html), script do banco, k6
docs/                            requisitos, arquitetura, ADRs, diagramas C4
```

## Limitações conhecidas (e o que seria feito em produção)
- O emissor de token local substitui o provedor de identidade real (ADR-0006).
- Observabilidade implementada no essencial (logs JSON e health checks); métricas e rastreio com OpenTelemetry estão descritos em [03-arquitetura.md](docs/03-arquitetura.md#observabilidade).
- O Nginx lê os endereços das réplicas ao iniciar; em produção, o balanceador gerenciado faz a descoberta.

## Uso de IA
Desenvolvido com apoio de IA generativa (Claude), como permitido no desafio. Decisões, revisão e responsabilidade pelo conteúdo são do autor.

## Licença
Copyright © 2026 Gleydson Nunes. Todos os direitos reservados. Uso permitido apenas para avaliação deste desafio; veja [LICENSE](LICENSE).
