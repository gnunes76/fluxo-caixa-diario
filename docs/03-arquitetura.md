# 3. Arquitetura da solução

Organizado pelas visões de arquitetura do TOGAF (negócio, dados, aplicação, tecnologia), com as decisões registradas como ADRs em [adr/](adr/).

## Visão de arquitetura (resumo)
Dois serviços com bancos próprios, ligados por **eventos assíncronos**. O de Lançamentos grava o fato e responde; o Consolidador transforma fatos em saldo no seu tempo; a API de Consolidado só lê o saldo já calculado.

- Se o lado do consolidado cair, o de lançamentos continua: os eventos ficam guardados (outbox/fila) e são processados quando ele volta.
- O pico de 50 req/s no consolidado é uma leitura simples de uma linha, com cache.
- Cada serviço roda em N instâncias sem estado atrás de um balanceador ("farm").

Diagramas C4: [Contexto](#c4-nível-1--contexto) · [Contêineres](#c4-nível-2--contêineres) · [Componentes](#c4-nível-3--componentes-api-de-lançamentos) · [Implantação](#c4--implantação).

### C4 nível 1 – Contexto
![Contexto](https://www.plantuml.com/plantuml/svg/RPB1Ji90443l_OgH4oOYqNXIOoG5HKCeeJN6KxDqHzcutIMxMu8t_y4ly6Gu-0DU-oT-YRCj24HFtTdEl7apsKlhc755Bk6ebMdbSE5qi2TK9WkES1wUjCEJDAn_N0I3paDqbwH9D4gxqVsmkHyuuIJ2iFoS8o7W-_KDLjaQk8POM8SvEuKhMIpe1Y5aOi6WAyft8tGGZD1OhPgPpj5aWb7b0JJ2JTIWS8nFX34CUBcS2ASj86IcNFBLcL7rZAaf0msMILvrve8TDlQ3-CKBD1zzUqBjQkp09LFb1yjHhHfePRKKV0jQEs-eQM_XceBFY38oUevS6uyMd1XKo2lvJk5yc7dErfJK0ND1NwUVKLc8A6zwt8vkkg5l48nHxYvbFS6Wqlnt5MULT27T7sSlqa-IKTo-ZQCXyGcV3dORr8FywhPifU-5wlpr3kkyQEBAPGxPbCtHmgpycaWgeXEZLSwPNvnPpRR6j2i3FrpSZ-xJGU-wD-pI4xf4nUa11Zy0)

### C4 nível 2 – Contêineres
![Contêineres](https://www.plantuml.com/plantuml/svg/VLHTQjj047xNAQRkYqJJ148UGbjA7DdvGx5bIsdearbBQsU9j6jsLwxJKkWTUeBGXq2Wfz1DUfBEIh8iAoOW4DBEpFVDDz_iYT94wYnDuF1z9BYcZ5D9bVM6yIZ9OWgVtAC3zsZYuXanPvyjh_jrU1DElFvPE1bVdb-4jcDffXCAW_plac8b-FVhDvYC_Baizm7Eacmb0EkvXAq8z5Z-A9cmB9zA9RWTYPJAY14ai0STT_FLmSyndJEb9O64yFo9f9HheO02ybLPeWa8K2I9nNx7iO87fMawwQ-qpU859ljIB6aifC5cCQQocCH5sM4tqtU71yFBdek9wynJaV6Oo0TxPXXZs3RpZWC_B81Q3fiic4TuX85T_zA4UGsI1iPzkmVTmDyVz4DCanIEpTyl944YsCHSakLsPnzXaKqJ5k7ficnrGHC18jDJiJ8zDk1xKpkULlYd-1Ax6FX2wRcamSWpNyrJi6Tcve1CbbGQOHoaj1DfbD6CsZEM4AC9lWnIHR0O4fbEcRuULH1HYR0UNIp0ZZEPFw8_77W7FM_Kgcz_4_AUocBwN0cZ3avjBM2XtZ7S5Z7cPtTHA1IHU2qJyCe6O1w6D97WJCYKcBcd2w4nYkxIpm1kz1FG8F1Ilg24AFqBT3CZAIAg5EQeTcTeaGgYiaWBOBT3t9QxQqopBDXuT8SRa4aj78FtqxB6DDdUeuqrwmrgB4tISib56Fh1mLKm7E1yhcv3BBghOjN9ItQ5wAyKgjdKXZrlMn_ZI-y19v1IXQD3qboH_2d_KqXbXj0gLrdIhtPcb_SAmroF_2grpAZzrkTQqZbfchaHl0whRTBL6UxkTrBrRJVCvRoWMERKkLx-l3tChOJ9pQQhylAgRWajxYalY5MNLHrSrdqzs0ekXhTuNP_t1psygayeZ_6-j_u3)

### C4 nível 3 – Componentes (API de Lançamentos)
![Componentes](https://www.plantuml.com/plantuml/svg/TLLDRfj05DvpYbUliEh4YsOLLLKIJ1CdhesDqwWhQu29CmtCe9c1feeYzGuzGTL5f4gvGBVSf2Vf6y10IBkmc9_tyxttVMzyf3IHEajYUBCNYYGLd79DrLvCU4WIN0jblM8yZBE8mbldOEmSR9oTtJjhTlnfSRdUh1VUPhAucjj3IpCTKvWNJpd5cF3dstTmshY7SEnD0KFD22yUTmaiZqebk8q0g0mPGSiH39nsDnXQZk2QC4xb9B2Z0Dr3D3d1Z-Y76-259vJUIkelPsRN5ZC2aUb0t7K3BZEQKVkQnGHDt-F71AHv4sj5We3f3qlqQPqs9oBZ4P5VRP8oDFf7MOCXt5lGLczJ7gM2SQtGtjsjJOPZtzkVksiqbHGInbb2OjEeifA5luPnXuuHl3WQtxFeOKoL5f9ZYQVkysi4teL1CdrZacOQTomanMFnKy3vrTgaE_-YJoYHL9hDHnApY800BMuf1-pAdPQ4uK67gMa4jig2uNulZQ8oPo726VZLQjP1j3ij7alwI1hlW9WhXoYXp7ccn258kcKAyqe3eAoHo7woI9YscMHj5dWD4yPlA9Dbq8b8YYUq0TkK7H53CkGapYY8u3CDzR0acsubGPdYXP0ZY8X6LKHKXPALy4Or1075Ruv5zO58cXeKqnL-5KDBrgzxGjAqQk-f93c1k9KC8gxa2JnB263DN5LTwQT9iy1qB38O1rwpMLJYBYSZlDrAez6g-zGSpefVaA8Aor44sx-OUZ1RE1VkP8YzI8WCYM5MG1DUzHDJdfTjdhfcCQ7kopdPTsA6XuCMcGcAFtxDP5BBBH8GI5HLoUI3PQre_7pykyDogOY9ThPUU_xut5_CqSSuT6ngKRjtR4jhkUR53vIlU6dRAjEv8OdHTuY2g_LMcpSshR8SoL0BUJKJZHJxzhK0p8k6ggNrTNNQl5lJkU-krX1tjIeQxiohLRbrQMwS3OixjXes_--tOypb6YV9L1kB1bTzMJz-ExfQnQxgsOlA4Jh-iFJCA-YVBQusC_VKdK_mnJz23FW7Olq5)

### C4 – Implantação
![Implantação](https://www.plantuml.com/plantuml/svg/bPHBRjim48RtEiNKAmbnOgJ88ekYY6Bd1IYs_2YChWnAciX4A57X8q4G1EWTUeAsYwowx0byavwafAGgVWRjIk8Cvv-FmncUI4M4qXc3etsQ5OpaYiI4E-ze7ZET87pe7dMwHxCU5em_PfYhZqxWVnvycimcWt3M6qpxhkSegXZ2LHs_U5dyuF3xorSe14zqjPGwHK4J0kv5Dso3m9IMPgxLd6J65PDz958TUexpccpMvmcwQLoqeNN1UMgoT1dNISkiDqDR7Zmv0ElX4HS9CG6dzciZIma8E4dWb1ZacEOfx5NAu8kC2t2d_ha77V0BcYBMmW1TRiv7SnGkYwnY6OqaCH4TI8d21_9eCrnE9k7O_ao2SHiOpQX2CDKKUAUffAOalr2sOOw4gJd4SunlMvx9yBm5N-WyC5aQxf7Eo-AQr8iNOlTnQLDbYv_v0Rm7cakr-6uEHUGMRbBGMiqFhonIi2RZZyE3_jd4X0Y4uxUeZAZSe8gDaJDpqGd_BwXQh8RghghyEzEKYriKRr49AtW81FhBK6sGc1L6dIXwpxSWFZJ2Qr8bs35KYNUYPJ8rUwynbyJEGTc68n95L5qFmLZGKYGSk8PGHvsnZZOPXXerkZUKsMO-DnzRARnlRixUQtMH8pDTKWahk0UzOBWJIzwnfbRZOG0tff53BbKgq2pBJlRBMUKvOU0MWcQBRmRVoDuGolWz2cyJj1UvILHt6MkWIiObSMzBKDq5Qqsq5lJiF3lE25avWw_ztBD7ff6chmFeBM-hjNTkQvGQzYhXYg-kldyz36jNPMdQOydprzOSQqMligtvdF7bO3eBpYxE-ZtphfvWdfYtsVa3)

Fontes dos diagramas (C4-PlantUML): [docs/diagramas](diagramas/). As imagens são geradas pelo servidor público do PlantUML a partir dessas fontes; para gerar localmente, use a extensão PlantUML do VS Code.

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
| DDD estratégico completo + tático onde há regra (entidade `Lancamento`, value object `Dinheiro`, estorno) e SOLID nas fronteiras (interfaces de repositório, envio de eventos e consulta) – ver [ADR-0007](adr/0007-ddd-e-solid-pragmaticos.md) | Regras no domínio; casos de uso testáveis sem banco/fila; troca de tecnologia isolada. | Algumas classes a mais; consolidação mantida como projeção, não agregado. |

## Arquitetura de tecnologia
| Necessidade | Local (este repositório) | Produção sugerida (GCP) |
|---|---|---|
| Runtime | .NET 10 (LTS, suporte até nov/2028) em contêiner | Cloud Run (ou GKE) |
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
