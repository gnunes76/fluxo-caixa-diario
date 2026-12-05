# 2. Domínios funcionais e capacidades de negócio

## Domínios
| Domínio | Responsabilidade | Dono dos dados | Serviço |
|---|---|---|---|
| **Lançamentos** (registro de movimentações) | Receber, validar e guardar cada débito e crédito como fato imutável. | Lançamentos e outbox | API de Lançamentos |
| **Consolidação** (posição diária) | Transformar fatos em posição: totais e saldo por comerciante e dia. | Saldo diário e eventos processados | Consolidador + API de Consolidado |
| **Identidade e acesso** (suporte, externo) | Autenticar o comerciante e emitir tokens. | Credenciais | Provedor de identidade |

A fronteira entre os dois domínios principais é o **evento `LancamentoRegistrado`**: o único contrato entre eles. Cada domínio tem o próprio banco; nenhum lê o banco do outro.

## Capacidades de negócio e valor
| Capacidade | Domínio | Valor gerado |
|---|---|---|
| Registrar movimentação financeira | Lançamentos | Registro confiável do caixa; base de toda informação financeira. |
| Estornar movimentação | Lançamentos | Corrige erros mantendo trilha de auditoria (nada é apagado). |
| Consultar movimentações do dia | Lançamentos | Conferência do caixa pelo comerciante. |
| Consolidar posição diária | Consolidação | Visão do resultado do dia sem esforço manual. |
| Consultar saldo diário | Consolidação | Decisão rápida (repor estoque, pagar fornecedor, sangria). |
| Consultar saldos de um período | Consolidação | Ver a evolução do caixa no mês (até 31 dias por consulta). |
| Reprocessar a posição do dia | Consolidação (pedido por Lançamentos) | Corrige divergências e recupera eventos perdidos sem mexer à mão no banco. |
| Autenticar e autorizar | Identidade | Cada comerciante vê só os próprios dados. |

## Referência BIAN
O BIAN organiza o banco em *service domains*. Os dois domínios deste sistema correspondem a dois service domains do BIAN, o que facilita encaixar a solução no mapa de capacidades de um banco:

| Domínio deste sistema | Service domain BIAN | Por que |
|---|---|---|
| Lançamentos | **Position Keeping** | Mantém o registro (log) das transações financeiras para controle, rastreio e conciliação; os produtos delegam a ele o registro das transações. |
| Consolidação | **Customer Position** | Consolida a posição financeira do cliente e deriva posições de saldo e fluxo de caixa. |
| (evolução) contabilização | **Financial Accounting** | No fim do dia, gera lançamentos-resumo no razão a partir do Position Keeping. Fora do escopo. |
| (evolução) conciliação | **Account Reconciliation** | Conferir o caixa contra o extrato bancário. Fora do escopo. |

> Uso do BIAN como **referência de vocabulário e fronteiras**, não como implementação literal das APIs semânticas do BIAN.

Fontes: [BIAN – Position Keeping](https://bian.org/semantic-apis/position-keeping/), [BIAN – Customer Position](https://bian.org/semantic-apis/customer-position/), [BIAN – Financial Accounting](https://bian.org/semantic-apis/financial-accounting/).
