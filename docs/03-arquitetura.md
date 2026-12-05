# 3. Arquitetura da solução

Organizado pelas visões de arquitetura do TOGAF (negócio, dados, aplicação, tecnologia), com as decisões registradas como ADRs em [adr/](adr/).

## Visão de arquitetura (resumo)
Dois serviços com bancos próprios, ligados por **eventos assíncronos**. O de Lançamentos grava o fato e responde; o Consolidador transforma fatos em saldo no seu tempo; a API de Consolidado só lê o saldo já calculado.

- Se o lado do consolidado cair, o de lançamentos continua: os eventos ficam guardados (outbox/fila) e são processados quando ele volta.
- O pico de 50 req/s no consolidado é uma leitura simples de uma linha, com cache.
- Cada serviço roda em N instâncias sem estado atrás de um balanceador ("farm").

Diagramas C4: [Contexto](#c4-nível-1--contexto) · [Contêineres](#c4-nível-2--contêineres) · [Componentes](#c4-nível-3--componentes-api-de-lançamentos) · [Implantação](#c4--implantação).

### C4 nível 1 – Contexto
![Contexto](https://www.plantuml.com/plantuml/svg/RPB1Ji90443l_OgH4oOYqNXIOoG5HKCeeJN6KxDqHzcutIMxMu8t_y4ly6Gu-0DU-oT-YRCj24HFtTdEl7apsKlhc755Bk6ebMdbSE5qi2TK9WkES1wUjCEJDAn_N0I3paDqbwH9D4gxqVsmkHyuuIJ2iFoS8o7W-_KDLjaQk8POM8SvEuKhMIpe1Y5aOi6WAyft8tGGZD1OhPgPpj5aWb7b0JJ2JTIWS8nFX34CUBcS2ASj86IcNFBLcL7rZAaf0msMILvrve8TDlQ3-CKBD1zzUqBjQkp09LFb1yjHhHfePRKKV0jQEs-eQM_XceBFY38oUevS6uyMd1XKo2lvJk5yc7dErfJK0ND1NwUVKLc8A6zwt8vkkg5l48nHxYvbFS6Wqlnt5MULT27T7sSlqa-IKTo-ZQCXyGcV3dORr8FywhPifU-5wlpr3kkyQEBAPGxPbCtHmgpycaWgeXEZLSwPNvnPpRR6j2i3FrpSZ-xJGU-wD-pI4xf4nUa11Zy)

### C4 nível 2 – Contêineres
![Contêineres](https://www.plantuml.com/plantuml/svg/bLNBQjj05DthAsxTZKpJlCYgAIMExBnmRDbo6heoOscS395cr7cuJakX_z0l25q40bdr4_Gd_PBUaMHPTj90GI16ztNkkUUE3fGcKfiaXjsteU2QCaubLSuhniFOH1JUUtjRtjxOGnknjWzEj_MfVp4QTpj7e_7mzFXav3OTpNHCePSzpYXcWZy_VeADo1wATE_WA3Pp0PZF8snEeCsoEyc4u_XKAi7TK2HKXemWW0reUCjJ0uz3UiMKbWHYmhDxab2kXG8AY5UPM1CGe4WSYSr6qmbkbQR9k3FNBejI3FQbcD58I5kRHHZA8XBbQVijewztj_gdRGy35v67ml28o5jtQX6ZsohoHXE-EG0L7Iv9MPVm41rR_gbrwzP0sZBUwmre1VvchpF2C4bXPzj-_aXYH89TN4aoMsrj7r8pYLc8rbdHQqfZ0SBeYPZR9clrsnCtcfG03l4bdeFW2wMl90q6NNkgMy6Tsg438fbHQPbf8gHdAmqCDTITifXOKl1bAvK0yocHoOJfyq5P8YmgB6ON2SmxfAaK8LMgi0K2csJQsjp8oEnkHfbgmXjeTmThnTqlGjvGcMk3As6fmvakwCsvtTc6ozp9VcsbENyXYHOa0YzL0lPXs0J2dmgP42kB91KQlUW-I6fbfMNscq7k29yDuHYJqeWL6bkdtq9QqY-W1l4f-q61eT0_L0m2oH57TYGJelA9BA2Ox3xx9PhhbA3ooigbyjRg_aDutjhMs4YJv9qAKnvIAhD7OUU2YuaiXjUuRKRg0iHtnndIU7LdbsjGRMjjGUCrGPwCHdwmTHRqUpZjiyiH9dqkOzdUKyJvO5v8LA6fTkDuVSlGlv0vS089LQW31CqLoSdE9uK3MqjNgjylr_D_PPuhytpWbscBR9MoErnBUaNgErLpNhXLScjfWrV8Lr9oujPKt7m2luYfOhlPmuBAGeWh0UEBPSV59LfULbhSK9u3Ao_Dohd8-xAp4vpqB_6tSTpfjV6NSK1vXFyTvoy)

### C4 nível 3 – Componentes (API de Lançamentos)
![Componentes](https://www.plantuml.com/plantuml/svg/TLNDRjj64BxpAQOwIQXZ7PfJKWInATQHeqYqgCJeIHYHOtaJSfVONIekWW1zXpv1q8E10dc1NFacUPBCyjzoUkB-pCn-CzzymvV6ehP5bi9lJsALvKgIj6IUf2XZp7YjZFUBa75Q90I_-q-d_jEjtzgzy1PdVwxURhQRLRYThQwNuubdXKq9bkNN0t5C-FxtF-3tSP_1MJW73hL0MTwt3tWXQQFac06GZWMovGcC_7utcdY-aXQ593tRZPCTkyTiSiuVTHnkn1UXCdQlARfQk5sVp0cemkxKtJ3WLK45ZMz4Ycpw1tzSG3fqiTQusmdxvefzUgVjkIfaWlglCUQ2ZNwIrcW2dppein-JJ78bf3Li7xHhzy9P59ukWmsRQe9CI95XwWfLPRAADZ0Tq742ZuwcdqJoUKh6AYtLp-urvLh5P4nRXOlWeGNdDaIAXRrrk0hBEn5ZUL_-g-3oUkCGNNwqvuIQjDkymrGa20gi-a0Ik71tLgFWWm6PymJ6fjXDJe-UCQGF8cOuewXUBGQ8sjFolc8OyxG5ugvyDCguyyAePw1fBmo_gq-WhW9gXj9dhHbF8l0KPg9YzrQz9v0ARjWRaWTOZp4coX7YCFRWu5SE96z9w0hBJ6NbLxQ1iQjMWgvzu81fGQ1sxocsawgDQA-H1S0NYd4cQBdV4ZAn5bLMBNG5vJV9jJW6mjau5FCrVurWIt5Shb1fYowTf07q74IMf-Gi6WevKPXXdjVaNMWy8AHzpt9YjJv05Xa2LrIQslCvPAXZR7LHlSArp54ZrvdaGJm2d1SxHrdYiXs5tMPL2x1IR_nXhvsEQlh97IxA_o1dfLJZ0iRHwta8YvN_EfXDkAer2Cv2GHVU73zSeN6b2jnYHi5ZBP_wgU33KO-iAasiv8tGMLCipd6dkQsrU-2pvwqfVJYYXe9-Qz15UxNPXD7qCbejsSSv36mQLGLtOa-DNWxb5zQFUcpRIyE_nSm9B4QZcePlp3kRlaTzBRYh3hKegHN3iNtJIcxgicoekQvFkzawNqR1UWFfiEjLnvsRhBNRaEREsR7OijMn-Vz-BME1j2nbbssgEbpDPJEWMxhwtbytucUw2DOF9rsas5XOlglcx9khq4tnwDNgUhi8BeBbZFzOBnaV_m2z7m)

### C4 – Implantação
![Implantação](https://www.plantuml.com/plantuml/svg/bPHBRjim48RtEiNKAmbnuhZ8iYYYs7a1ZYq_2gChWv8cCX5AL4WgGL44w1rwWhQBhBhi2NoJdgH3ILKSsmcGbSGPpZyVXpCyreOfKwG2ZlPvcWkM6HOnwRpZMIIA6E53xwZJErhqCHVoIugP-UWC_C-ZJxF5R1Gi-gFvqFKSmur0kApZLu-hNnB-VliEkP9nKIrraQ3YCGFtl1UqGM72IxCip9Abv8hOFZ9jkfxZF2LR36MCRXBbRMYTIvbGbfwGHToYzNPeouEl3i1cU2XLp2ZWn7vjP2a10ybYE6647F4iWRrA6NoLIWNkt3_pe0D-pXF4MXYW9-byF4FbYj0gbj78OeheGC8CthClDiF5R1PCxSziC6s3u2at25HDXRS5rvnAyWTr6vR8X5b2jCJefkLHXeST-Ah81fIbuPuKMLbSIhrwP7QVr3PLklgT7S1xu9asgvzqAAPtSBESrsf-S6cH1Xio_ZGu69xEA4GXT0zVmo9LlOKLaL4AkkbOlecg5gkfUizLtW0rb-e6rMjOoYfsWS5mdQeD6jESv9dXTt87utqZl25LadKFeShy8bkg4zfyXPbcTXJAJfomCEJcQWnaGOiHIv0514NOcHRXDiIum0BTQoviFv_HnzOAxvhBirTRtUM41amRHO9jc20DOeHQLwufmKVSs5nxq1-CNoJMjwAfutGyW6jgyq1gaoYaPTddVZd9CcC2t5pnTFM3JaQorumBUOVAspv3FtJZiEv1qV2M-6lYtewWkaKsEcmZwC5vS9m9Yd92dxgzRwl1mu8_ZQUtlgtMVd5RezImLmcV-UgByQ_6GUsgB4thh7d-svfZFTEhR1i-PtencYy6f-UdmpwzkiUOnVHoE_y0)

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
| `lancamentos` | `outbox` | Eventos a publicar (`LancamentoRegistrado`, `ReprocessamentoSolicitado`), gravados **na mesma transação** da operação. |
| `consolidado` | `saldo_diario` | Chave (comerciante, data): total de créditos, total de débitos, quantidade, atualizado em. |
| `consolidado` | `evento_processado` | `event_id`, comerciante, dia, tipo e valor de cada evento aplicado: idempotência e base da reconstrução do saldo. |

- **Fonte da verdade:** `lancamento`. O saldo é uma projeção: o **reprocessamento do dia** reenvia os eventos e o **reconstrói** a partir dos eventos aplicados ([ADR-0008](adr/0008-reprocessamento-do-dia.md)).
- Valores em `numeric(18,2)`; datas de competência como `date`; instantes em UTC (`timestamptz`). O "hoje" do comerciante usa o fuso dele ([ADR-0009](adr/0009-datas-utc-e-fuso-do-comerciante.md)).
- Contratos dos eventos (JSON, versionados):
  - `LancamentoRegistrado`: `eventId`, `lancamentoId`, `comercianteId`, `tipo`, `valor`, `dataCompetencia`, `ocorridoEm`, `versao`. A descrição **não** vai no evento (minimização de dados, RD02).
  - `ReprocessamentoSolicitado`: `eventId`, `comercianteId`, `data`, `ocorridoEm`, `versao`.

## Arquitetura de aplicação
| Contêiner | Responsabilidade | Escala |
|---|---|---|
| API de Lançamentos | Valida e grava o lançamento + outbox (uma transação). Um *publicador de outbox* em segundo plano envia os eventos à fila. | Horizontal, sem estado. O publicador usa `FOR UPDATE SKIP LOCKED`: várias instâncias publicam sem duplicar trabalho. |
| Consolidador (worker) | Consome `LancamentoRegistrado` e aplica no saldo de forma idempotente; ao receber `ReprocessamentoSolicitado`, reconstrói o saldo do dia. | Horizontal (consumidores concorrentes na mesma fila). |
| API de Consolidado | Lê `saldo_diario` (um dia, ou um período de até 31 dias como trecho contínuo da chave) com cache em memória de poucos segundos. | Horizontal, sem estado. |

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
| **Reprocessamento do dia** (reenvio + reconstrução) – [ADR-0008](adr/0008-reprocessamento-do-dia.md) | Recuperação de evento perdido e de saldo divergente com uma chamada, segura a qualquer momento. | `evento_processado` guarda também tipo e valor. |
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
| Banco do consolidado fora (falha transitória) | Consolidador devolve a mensagem para a fila (sem confirmar) e espera; nada se perde. |
| Erro que não se resolve repetindo (ex.: dado inválido) | Mensagem vai para a DLQ, sem travar a fila; depois de corrigida a causa, volta para a fila (idempotente). |
| Mensagem inválida (veneno) | Vai para a fila de mensagens mortas (DLQ) para análise, sem travar as demais. |
| Instância cai | Balanceador tira do rodízio pelo health check; as outras atendem. |
| Mesma mensagem entregue duas vezes | Ignorada pelo controle de `event_id` (idempotência). |
| Evento perdido ou saldo divergente | Reprocessar o dia: reenvia os eventos (os repetidos são ignorados) e reconstrói o saldo a partir dos eventos aplicados. |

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

## Estratégia de testes
| Nível | O que prova | Onde |
|---|---|---|
| Unitário | Regras do domínio (valor, data no fuso do comerciante, estorno, cálculo do saldo) e casos de uso, com repositório em memória e relógio fixo. | `tests/FluxoCaixa.Testes` |
| Integração | SQL real e mensageria real em contêineres descartáveis (Testcontainers): outbox na mesma transação, estorno simultâneo, isolamento por comerciante, idempotência sob concorrência, DLQ, reentrega e reprocessamento de ponta a ponta. | `tests/FluxoCaixa.Testes.Integracao` |
| Ponta a ponta (resiliência) | Ambiente completo com 2 réplicas: lançamentos com o consolidado fora, convergência do saldo, estorno e reprocessamento. | `scripts/teste-resiliencia.ps1` |
| Carga | 50 req/s por 60 s no consolidado, perda < 5% e p95 < 300 ms. | `infra/k6` |

Todos rodam no GitHub Actions a cada push.

## Análise de impacto por domínio
| Domínio | Impacto |
|---|---|
| Dados | Dois bancos novos; saldo é derivado e reconstruível; retenção e backup por política do banco. |
| Segurança | Novo cliente no provedor de identidade; regras de WAF/gateway; segredos no cofre. |
| Infraestrutura | 3 serviços em contêiner, 1 fila, 2 bancos, balanceador. |
| Soluções/Software | Contrato de evento versionado (`versao`) para evoluir sem quebrar consumidores. |
| Operação | Alertas de fila e DLQ; reprocessamento do dia por API; procedimento da DLQ documentado no README. |

Custos e evolução: [04-custos.md](04-custos.md) · [05-evolucao.md](05-evolucao.md).
