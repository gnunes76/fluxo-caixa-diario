# 3. Arquitetura da solução

Organizado pelas visões de arquitetura do TOGAF (negócio, dados, aplicação, tecnologia), com as decisões registradas como ADRs em [adr/](adr/).

## Visão de arquitetura (resumo)
Dois serviços com bancos próprios, ligados por **eventos assíncronos**. O de Lançamentos grava o fato e responde; o Consolidador transforma fatos em saldo no seu tempo; a API de Consolidado só lê o saldo já calculado.

- Se o lado do consolidado cair, o de lançamentos continua: os eventos ficam guardados (outbox/fila) e são processados quando ele volta.
- O pico de 50 req/s no consolidado é uma leitura simples de uma linha, com cache.
- Cada serviço roda em N instâncias sem estado atrás de um balanceador ("farm").

Diagramas C4: [Contexto](#c4-nível-1--contexto) · [Contêineres](#c4-nível-2--contêineres) · [Componentes](#c4-nível-3--componentes-api-de-lançamentos) · [Implantação](#c4--implantação).

### C4 nível 1 – Contexto
![Contexto](diagramas/img/1-contexto.svg)

### C4 nível 2 – Contêineres
![Contêineres](diagramas/img/2-conteineres.svg)

### C4 nível 3 – Componentes (API de Lançamentos)
![Componentes](diagramas/img/3-componentes-lancamentos.svg)

### C4 – Implantação
![Implantação](diagramas/img/4-implantacao.svg)

Fontes dos diagramas (C4-PlantUML): [docs/diagramas](diagramas/).

## Arquitetura de negócio
Ver [02-dominios-e-capacidades.md](02-dominios-e-capacidades.md): domínios Lançamentos e Consolidação, mapeados para os service domains BIAN *Position Keeping* e *Customer Position*.

Fluxo principal:
1. O comerciante registra um lançamento → recebe confirmação imediata (201).
2. Em segundos, o saldo do dia é atualizado.
3. O comerciante consulta o saldo do dia a qualquer momento.

## Arquitetura de dados
| Banco | Tabela | Conteúdo |
|---|---|---|
| `lancamentos` | `lancamento` | Fato imutável: id, comerciante, tipo, valor, data de competência, descrição, data de criação. |
| `lancamentos` | `outbox` | Evento a publicar, gravado **na mesma transação** do lançamento. |
| `consolidado` | `saldo_diario` | Chave (comerciante, data): total de créditos, total de débitos, quantidade, atualizado em. |
| `consolidado` | `evento_processado` | `event_id` de cada evento já aplicado (idempotência). |

- **Fonte da verdade:** `lancamento`. O saldo é uma projeção e pode ser **reconstruída** a partir dos lançamentos (reprocessamento).
- Valores em `numeric(18,2)`; datas de competência como `date`; instantes em UTC (`timestamptz`).
- Contrato do evento (JSON): `eventId`, `lancamentoId`, `comercianteId`, `tipo`, `valor`, `dataCompetencia`, `ocorridoEm`, `versao`.

## Arquitetura de aplicação
| Contêiner | Responsabilidade | Escala |
|---|---|---|
| API de Lançamentos | Valida e grava o lançamento + outbox (uma transação). Um *publicador de outbox* em segundo plano envia os eventos à fila. | Horizontal, sem estado. O publicador usa `FOR UPDATE SKIP LOCKED`: várias instâncias publicam sem duplicar trabalho. |
| Consolidador (worker) | Consome `LancamentoRegistrado`, aplica no saldo de forma idempotente. | Horizontal (consumidores concorrentes na mesma fila). |
| API de Consolidado | Lê `saldo_diario` com cache em memória de poucos segundos. | Horizontal, sem estado. |

### Comunicação
| De → para | Protocolo / formato | Síncrono? |
|---|---|---|
| Comerciante → APIs | HTTPS + JSON, token Bearer (JWT) | Sim |
| API de Lançamentos → fila | AMQP 0-9-1, mensagem persistente, *publisher confirms* | Assíncrono para o negócio |
| Fila → Consolidador | AMQP, *ack* manual após gravar no banco | Assíncrono |
| Serviços → bancos | Protocolo do PostgreSQL (TCP/TLS) | Sim |

### Padrões e estilo (e por que)
| Escolha | Motivo | Trade-off aceito |
|---|---|---|
| Dois serviços + worker (não monolito, não "microsserviço por entidade") | Requisito de isolamento de falha exige processos separados; mais que isso seria desperdício. | Dois deploys e dois bancos para manter. |
| Mensageria assíncrona + **Outbox** | Lançamentos não depende do consolidado; nenhum evento se perde mesmo com a fila fora. | Consistência eventual (segundos). |
| **Consumidor idempotente** | Entrega "pelo menos uma vez" vira efeito "exatamente uma vez". | Tabela extra de eventos processados. |
| **CQRS leve** (escrita em lançamentos, leitura em saldo pré-calculado) | Leitura O(1) atende o pico com folga. | Projeção a manter; reconstruível. |
| Código simples em camadas finas (endpoint → regra de domínio → repositório SQL) | Pouco código, fácil de ler e testar. | Sem frameworks de mediador/ORM. |

## Arquitetura de tecnologia
| Necessidade | Local (este repositório) | Produção sugerida (GCP) |
|---|---|---|
| Runtime | .NET 8 (LTS) em contêiner | Cloud Run (ou GKE) |
| Banco | PostgreSQL 16 | Cloud SQL for PostgreSQL (alta disponibilidade regional) |
| Mensageria | RabbitMQ 3 | RabbitMQ gerenciado **ou** Pub/Sub (ver ADR-0005) |
| Balanceador | Nginx | Cloud Load Balancing + Cloud Armor (WAF) / Apigee como gateway |
| Identidade | Emissor de teste (só em Development) | Provedor OIDC corporativo (ex.: Google Identity / Keycloak / Entra ID) |
| Observabilidade | Logs JSON no console + `/health` | OpenTelemetry → Cloud Logging, Monitoring e Trace |

## Escalabilidade
- APIs e consolidador sem estado → escalam por número de instâncias (autoscaling por CPU/latência; consolidador também pela profundidade da fila).
- 50 req/s numa consulta por chave primária com cache é carga baixa: 2 instâncias pequenas já atendem com folga; a segunda instância existe para **disponibilidade**.
- Gargalo futuro previsível: escrita no banco de lançamentos → particionar `lancamento` por data e, se necessário, réplicas de leitura para as consultas.

## Resiliência e alta disponibilidade
| Falha | Comportamento |
|---|---|
| Consolidador ou API de Consolidado fora | Lançamentos continua 100%. Eventos acumulam na fila; o saldo converge quando volta. |
| Fila fora | Lançamentos continua (grava no outbox). O publicador tenta de novo com espera crescente. |
| Banco do consolidado fora | Consolidador devolve a mensagem para a fila (sem confirmar) e espera; nada se perde. |
| Mensagem inválida (veneno) | Vai para a fila de mensagens mortas (DLQ) para análise, sem travar as demais. |
| Instância cai | Balanceador tira do rodízio pelo health check; as outras atendem. |
| Mesma mensagem entregue duas vezes | Ignorada pelo controle de `event_id` (idempotência). |

## Segurança
- **Autenticação/autorização:** OAuth2/OIDC; as APIs validam o JWT (assinatura, emissor, público, validade). O `comercianteId` vem do token (`sub`), nunca do corpo da requisição → um comerciante não acessa dados de outro.
- **Na borda:** gateway de APIs (ex.: Apigee) com limite de requisições por cliente e WAF (ex.: Cloud Armor) contra injeção, bots e DDoS.
- **Em trânsito:** TLS do cliente ao balanceador e entre serviços/bancos/fila.
- **Em repouso:** criptografia de disco do provedor; segredos (senhas, chaves) no Secret Manager, nunca no código.
- **Aplicação:** SQL sempre parametrizado (Dapper), validação de entrada, mensagens de erro sem detalhes internos, menor privilégio nos usuários de banco.
- **Neste repositório:** o emissor de token de teste (`POST /dev/token`) existe só no ambiente Development, para rodar localmente sem um provedor real.

## Observabilidade
| O quê | Como | Alerta |
|---|---|---|
| Saúde | `/health` em cada serviço (usado pelo balanceador) | Instância fora do rodízio |
| Métricas RED (taxa, erros, duração) por endpoint | OpenTelemetry | p95 > 300 ms ou erro > 1% por 5 min |
| **Atraso da consolidação** | Profundidade da fila e idade da mensagem mais antiga; idade do outbox não publicado | Fila > 1.000 msgs ou mais antiga > 60 s |
| DLQ | Contagem de mensagens | Qualquer mensagem na DLQ |
| Rastreio | `eventId` e `lancamentoId` nos logs dos dois lados; trace distribuído com OpenTelemetry | — |
| Logs | JSON estruturado no console (coletado pela plataforma) | Erros por serviço |

## Análise de impacto por domínio
| Domínio | Impacto |
|---|---|
| Dados | Dois bancos novos; saldo é derivado e reconstruível; retenção e backup por política do banco. |
| Segurança | Novo cliente no provedor de identidade; regras de WAF/gateway; segredos no cofre. |
| Infraestrutura | 3 serviços em contêiner, 1 fila, 2 bancos, balanceador. |
| Soluções/Software | Contrato de evento versionado (`versao`) para evoluir sem quebrar consumidores. |
| Operação | Alertas de fila e DLQ; procedimento de reprocessamento documentado no README. |

Custos e evolução: [04-custos.md](04-custos.md) · [05-evolucao.md](05-evolucao.md).
