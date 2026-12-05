# Fluxo de Caixa Diário

Solução para o desafio de arquitetura de soluções: um comerciante registra **lançamentos** (débitos e créditos) e consulta o **saldo diário consolidado**.

**Em uma frase:** dois serviços com bancos próprios, ligados por eventos assíncronos (fila + padrão Outbox). Se o consolidado cair, os lançamentos continuam funcionando, e o saldo se atualiza sozinho quando ele volta.

![Contêineres](https://www.plantuml.com/plantuml/svg/bLNBQjj05DthAsxTZKpJlCYgAIMExBnmRDbo6heoOscS395cr7cuJakX_z0l25q40bdr4_Gd_PBUaMHPTj90GI16ztNkkUUE3fGcKfiaXjsteU2QCaubLSuhniFOH1JUUtjRtjxOGnknjWzEj_MfVp4QTpj7e_7mzFXav3OTpNHCePSzpYXcWZy_VeADo1wATE_WA3Pp0PZF8snEeCsoEyc4u_XKAi7TK2HKXemWW0reUCjJ0uz3UiMKbWHYmhDxab2kXG8AY5UPM1CGe4WSYSr6qmbkbQR9k3FNBejI3FQbcD58I5kRHHZA8XBbQVijewztj_gdRGy35v67ml28o5jtQX6ZsohoHXE-EG0L7Iv9MPVm41rR_gbrwzP0sZBUwmre1VvchpF2C4bXPzj-_aXYH89TN4aoMsrj7r8pYLc8rbdHQqfZ0SBeYPZR9clrsnCtcfG03l4bdeFW2wMl90q6NNkgMy6Tsg438fbHQPbf8gHdAmqCDTITifXOKl1bAvK0yocHoOJfyq5P8YmgB6ON2SmxfAaK8LMgi0K2csJQsjp8oEnkHfbgmXjeTmThnTqlGjvGcMk3As6fmvakwCsvtTc6ozp9VcsbENyXYHOa0YzL0lPXs0J2dmgP42kB91KQlUW-I6fbfMNscq7k29yDuHYJqeWL6bkdtq9QqY-W1l4f-q61eT0_L0m2oH57TYGJelA9BA2Ox3xx9PhhbA3ooigbyjRg_aDutjhMs4YJv9qAKnvIAhD7OUU2YuaiXjUuRKRg0iHtnndIU7LdbsjGRMjjGUCrGPwCHdwmTHRqUpZjiyiH9dqkOzdUKyJvO5v8LA6fTkDuVSlGlv0vS089LQW31CqLoSdE9uK3MqjNgjylr_D_PPuhytpWbscBR9MoErnBUaNgErLpNhXLScjfWrV8Lr9oujPKt7m2luYfOhlPmuBAGeWh0UEBPSV59LfULbhSK9u3Ao_Dohd8-xAp4vpqB_6tSTpfjV6NSK1vXFyTvoy)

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
| Nenhum lançamento perdido nem contado duas vezes | Outbox (pelo menos uma vez) + consumidor idempotente + reprocessamento do dia | Testes de integração (reentrega, DLQ, reprocessamento) e teste de resiliência |

## Tecnologias
C# / .NET 10 LTS (ASP.NET Core minimal APIs) · PostgreSQL 16 · RabbitMQ 3 · Dapper · Nginx (balanceador local) · xUnit · Testcontainers · k6 · Docker Compose · C4-PlantUML.

## Integração contínua
A cada push, o GitHub Actions ([ci.yml](.github/workflows/ci.yml)) compila, roda os testes **unitários** e de **integração** (PostgreSQL e RabbitMQ reais, via Testcontainers), sobe o ambiente completo e executa os testes de **resiliência** e de **carga**. O resultado fica na aba *Actions* do repositório.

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
| http://localhost:8080/painel/ | **Painel de testes**: gera token, lança, estorna, reprocessa o dia; mostra o saldo (e se ainda está consolidando), os últimos 30 dias, as filas e o histórico da sessão, atualizando sozinho |
| http://localhost:8080/swagger | API de Lançamentos (via balanceador) |
| http://localhost:8081/swagger | API de Consolidado (via balanceador) |
| http://localhost:15672 | Painel do RabbitMQ (guest / guest) |

### Em um servidor com Docker, sem compilar (ex.: TrueNAS)
A cada push no `main`, o GitHub Actions publica imagens prontas em `ghcr.io/gnunes76/fluxo-caixa-diario` (uma etiqueta por serviço; as versões antigas são apagadas a cada publicação). O arquivo [docker-compose.servidor.yml](docker-compose.servidor.yml) usa essas imagens: basta colá-lo no TrueNAS (*Apps → Discover Apps → ⋮ → Install via YAML*) ou rodar `docker compose -f docker-compose.servidor.yml up -d` em qualquer máquina com Docker. As APIs ficam nas portas **18080** (Lançamentos) e **18081** (Consolidado); o painel de testes em **18080/painel/**; o painel do RabbitMQ na **15672**. Os dados ficam no volume `dados-postgres`, que sobrevive às atualizações; o banco só é criado (pelo `init.sql`) quando esse volume está vazio.

### Exemplo de uso (PowerShell)
```powershell
# 1. Token de desenvolvimento (só existe no ambiente Development)
$token = (Invoke-RestMethod -Method Post http://localhost:8080/dev/token -ContentType 'application/json' -Body '{"comercianteId":"loja-1"}').token
$cabecalhos = @{ Authorization = "Bearer $token" }
$hoje = (Get-Date).ToString('yyyy-MM-dd')   # o dia do caixa no seu fuso (ADR-0009)

# 2. Lançamentos
Invoke-RestMethod -Method Post http://localhost:8080/lancamentos -Headers $cabecalhos -ContentType 'application/json' -Body "{""tipo"":""Credito"",""valor"":250.00,""dataCompetencia"":""$hoje"",""descricao"":""Vendas da manhã""}"
Invoke-RestMethod -Method Post http://localhost:8080/lancamentos -Headers $cabecalhos -ContentType 'application/json' -Body "{""tipo"":""Debito"",""valor"":80.00,""dataCompetencia"":""$hoje"",""descricao"":""Fornecedor""}"

# 3. Saldo consolidado (em poucos segundos)
Invoke-RestMethod http://localhost:8081/consolidado/$hoje -Headers $cabecalhos

# 4. Reprocessar o dia (reenvia os eventos e reconstrói o saldo; repetir não muda um saldo correto)
Invoke-RestMethod -Method Post "http://localhost:8080/lancamentos/reprocessamento?data=$hoje" -Headers $cabecalhos
```

### Endpoints
| Serviço | Método e rota | Descrição |
|---|---|---|
| Lançamentos | `POST /lancamentos` | Registra crédito ou débito (`tipo`, `valor`, `dataCompetencia`, `descricao`) |
| Lançamentos | `POST /lancamentos/{id}/estorno` | Estorna um lançamento (cria o oposto, ligado ao original; uma vez só) |
| Lançamentos | `GET /lancamentos/{id}` | Consulta um lançamento |
| Lançamentos | `GET /lancamentos?data=AAAA-MM-DD` | Lista os lançamentos do dia |
| Lançamentos | `POST /lancamentos/reprocessamento?data=AAAA-MM-DD` | Reprocessa o dia: reenvia os eventos e pede a reconstrução do saldo (202; idempotente) |
| Consolidado | `GET /consolidado/{AAAA-MM-DD}` | Saldo do dia: créditos, débitos, saldo, quantidade |
| Consolidado | `GET /consolidado?inicio=AAAA-MM-DD&fim=AAAA-MM-DD` | Saldos dos dias com movimento no período (até 31 dias) |
| Ambos | `GET /health` | Saúde (usado pelo balanceador) |

### Testes
```bash
# Unitários e de integração, com o .NET 10 SDK instalado:
dotnet test
# Os de integração sobem PostgreSQL e RabbitMQ em contêineres (Testcontainers) e precisam de Docker;
# numa máquina sem Docker eles aparecem como "pulados", e os unitários rodam normalmente.

# Resiliência (derruba o consolidado, lança, sobe de novo, confere o saldo, o estorno e o reprocessamento):
pwsh ./scripts/teste-resiliencia.ps1

# Carga (50 req/s por 60 s no consolidado):
docker compose --profile carga run --rm k6
```

### Operação
- **Mensagens com erro** vão para a fila `consolidado.lancamentos.dlq` (visível no painel do RabbitMQ). Depois de corrigida a causa, podem ser movidas de volta para `consolidado.lancamentos` pelo próprio painel (*Move messages*). Reprocessar é seguro: o consumidor é idempotente.
- **Atraso da consolidação:** acompanhar a profundidade da fila e o outbox pendente (`SELECT count(*) FROM outbox WHERE publicado_em IS NULL`).
- **Saldo de um dia suspeito ou evento perdido:** `POST /lancamentos/reprocessamento?data=AAAA-MM-DD` (ou o botão *Reprocessar o dia* no painel). Reenvia os eventos do dia (os já aplicados são ignorados) e reconstrói o saldo a partir dos eventos aplicados ([ADR-0008](docs/adr/0008-reprocessamento-do-dia.md)).

## Estrutura
```
src/
  FluxoCaixa.Comum/              contratos dos eventos, topologia da fila, autenticação JWT
  FluxoCaixa.Lancamentos.Api/    API de escrita: Dominio (Lancamento, Dinheiro, interface do repositório),
                                 Aplicacao (casos de uso, relógio com o fuso do comerciante),
                                 Dados (repositório + outbox), Mensageria (publicador e envio)
  FluxoCaixa.Consolidado.Worker/ consolidador: Dominio (CalculoSaldo, interface do repositório),
                                 Aplicacao (ServicoConsolidacao), Dados (repositório idempotente), consumidor da fila
  FluxoCaixa.Consolidado.Api/    API de leitura do saldo
tests/
  FluxoCaixa.Testes/             unitários (xUnit): domínio e casos de uso, sem banco
  FluxoCaixa.Testes.Integracao/  integração (Testcontainers): SQL, fila, DLQ e reprocessamento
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
