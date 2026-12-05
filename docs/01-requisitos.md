# 1. Requisitos refinados

## Problema
Um comerciante precisa controlar o fluxo de caixa diário com lançamentos (débitos e créditos) e obter um relatório com o saldo diário consolidado.

## Atores
| Ator | Papel |
|---|---|
| Comerciante | Registra débitos e créditos e consulta o saldo consolidado do dia. |
| Provedor de identidade (externo) | Autentica o comerciante e emite tokens OAuth2/OIDC. |

> Premissa: o enunciado trata lançar e consultar como a mesma pessoa. Separar "operador de caixa" e "gestor" é uma evolução simples (papéis no token), registrada em [05-evolucao.md](05-evolucao.md).

## Requisitos funcionais
| ID | Requisito | Serviço |
|---|---|---|
| RF01 | Registrar um lançamento de **crédito** ou **débito** com valor, data de competência e descrição. | Lançamentos |
| RF02 | Consultar um lançamento pelo identificador e listar os lançamentos de um dia. | Lançamentos |
| RF03 | Lançamento registrado é **imutável**: correção é feita por **estorno** – lançamento do tipo oposto, mesmo valor e mesma data de competência, ligado ao original; cada lançamento pode ser estornado uma única vez e um estorno não pode ser estornado. | Lançamentos |
| RF04 | Consolidar, por comerciante e por dia, o total de créditos, o total de débitos e o saldo do dia (créditos − débitos). | Consolidado |
| RF05 | Consultar o saldo diário consolidado de uma data. | Consolidado |
| RF08 | Consultar os saldos diários de um período de até 31 dias (só os dias com movimento). | Consolidado |
| RF06 | Cada comerciante só enxerga os próprios lançamentos e saldos (identificado pelo token). | Ambos |
| RF07 | **Reprocessar o dia:** reenviar os eventos de um dia e reconstruir o saldo consolidado desse dia, de forma segura a qualquer momento (repetir não altera um saldo correto). | Ambos |

### Regras de negócio
- Valor > 0, com no máximo 2 casas decimais; o tipo (crédito/débito) define o sinal.
- Data de competência obrigatória; não aceita datas futuras. "Hoje" é o dia do caixa **no fuso do comerciante** (padrão: horário de Brasília), e não o dia em UTC ([ADR-0009](adr/0009-datas-utc-e-fuso-do-comerciante.md)).
- Descrição de até 200 caracteres.
- Saldo diário = Σ créditos − Σ débitos dos lançamentos com aquela data de competência.

## Requisitos não funcionais (com métrica)
| ID | Requisito | Métrica / critério de aceite | Como a arquitetura atende |
|---|---|---|---|
| RNF01 | **Isolamento de falha:** o serviço de lançamentos não pode ficar indisponível se o consolidado cair. | Com todo o lado do consolidado parado, 100% dos POST /lancamentos válidos continuam retornando 201. | Comunicação assíncrona (fila) + padrão Outbox. Lançamentos não chama o consolidado. ([ADR-0002](adr/0002-comunicacao-assincrona-outbox.md)) |
| RNF02 | **Vazão do consolidado em pico:** 50 requisições/s. | ≥ 50 req/s sustentados por 60 s. | Leitura de saldo pré-calculado + cache curto + instâncias atrás de balanceador. ([ADR-0004](adr/0004-saldo-pre-calculado.md)) |
| RNF03 | **Perda máxima** de 5% das requisições no pico. | Taxa de erro ≤ 5% (meta interna: ≤ 1%) e p95 ≤ 300 ms no teste de carga. | Mesmo do RNF02; verificado com k6 (`infra/k6`). |
| RNF04 | **Consistência eventual** do saldo. | Saldo reflete um novo lançamento em até 5 s em operação normal; após queda do consolidado, converge sem perda quando ele volta. | Fila durável, mensagens persistentes, consumidor idempotente. |
| RNF05 | **Nenhum lançamento perdido nem contado duas vezes.** | Soma dos lançamentos = saldo consolidado, mesmo com reentregas, mensagens devolvidas da DLQ e reprocessamentos; verificado por testes de integração. | Outbox (entrega pelo menos uma vez) + idempotência por `EventId` (efeito exatamente uma vez) + reprocessamento do dia. ([ADR-0003](adr/0003-idempotencia.md), [ADR-0008](adr/0008-reprocessamento-do-dia.md)) |
| RNF06 | **Disponibilidade** de cada serviço. | Meta 99,9% ao mês por serviço. | Instâncias sem estado (N ≥ 2) atrás de balanceador com health check. |
| RNF07 | **Segurança.** | 100% dos endpoints de negócio exigem token válido; tráfego em TLS; dados por comerciante isolados. | OAuth2/OIDC + JWT, gateway/WAF na borda. ([03-arquitetura.md](03-arquitetura.md#segurança)) |
| RNF08 | **Observabilidade.** | Logs estruturados, health checks, métricas RED por serviço e alerta de fila acumulada. | [03-arquitetura.md](03-arquitetura.md#observabilidade) |

## Requisitos de dados e de conformidade
| ID | Requisito | Como a solução atende |
|---|---|---|
| RD01 | **Trilha de auditoria:** nenhum lançamento é apagado ou alterado; toda correção fica registrada. | Lançamento imutável; correção por estorno ligado ao original, uma única vez (RF03). Instantes gravados em UTC. |
| RD02 | **LGPD – minimização de dados pessoais:** a descrição é texto livre e pode conter dado pessoal (ex.: nome de um cliente). | A descrição só é visível ao próprio comerciante, não vai no evento entre os serviços e não é registrada em logs. |
| RD03 | **Isolamento por comerciante.** | O comerciante vem só do token; toda leitura e escrita filtra por ele (RF06). |
| RD04 | **Prazo de guarda dos lançamentos.** | A definir com o jurídico e o compliance (obrigações fiscais e contábeis do comerciante). A fonte da verdade é imutável; retenção e expurgo seriam política do banco, fora do código. |
| RD05 | **Saldo reconstruível.** | O saldo é derivado: pode ser recalculado a partir dos eventos aplicados (RF07). |

## Prioridade (valor × restrição)
1. RNF01 e RNF05 (com o RF07 como recuperação): são o centro do problema e definem a arquitetura.
2. RF01, RF04, RF05: o valor de negócio.
3. RNF02/RNF03: carga baixa, atendida com pouca infraestrutura.
4. RNF07/RNF08: obrigatórios em produção; aqui, implementados no essencial e descritos por completo.

## Fora do escopo (consciente)
Multimoeda, fechamento de caixa/conciliação bancária, edição de lançamentos, relatórios de períodos acima de 31 dias e saldo acumulado. Ver [05-evolucao.md](05-evolucao.md).
