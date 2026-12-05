# 5. Arquitetura de transição e evolução

## Transição (se houver um controle de caixa legado)
O enunciado não descreve sistema legado. Se o comerciante já usa um controle (planilha ou sistema antigo), a migração segue o padrão **strangler** (estrangulamento gradual), sem "virada única":

| Fase | O que acontece | Risco controlado |
|---|---|---|
| 1. Carga inicial | Importar o histórico como lançamentos (lote), gerando eventos para montar os saldos. | Conferir saldo calculado × saldo do legado por dia. |
| 2. Convivência | Novos lançamentos entram pelo sistema novo; um adaptador replica para o legado enquanto relatórios antigos existirem. | Divergência detectada por conciliação diária automática. |
| 3. Corte | Relatórios passam a ler só o consolidado novo; adaptador desligado. | Volta atrás possível até o corte (legado ainda atualizado). |

## Melhorias e expansões
| Evolução | Por quê |
|---|---|
| Papéis distintos (operador de caixa lança; gestor consulta) | Controle interno; basta um *claim* de papel no token. |
| Saldo acumulado e relatórios de períodos longos (mensal, anual) | A consulta por período (até 31 dias) já existe; períodos longos usariam uma projeção mensal, para não ler centenas de linhas por consulta. |
| Integração com PDV, adquirentes e extrato bancário | Lançamentos automáticos; conciliação (BIAN *Account Reconciliation*). |
| Contabilização (BIAN *Financial Accounting*) | Enviar o resumo diário ao razão contábil. |
| Fuso por comerciante | Hoje o fuso é por implantação ([ADR-0009](adr/0009-datas-utc-e-fuso-do-comerciante.md)); com lojas em vários fusos, viria do cadastro do comerciante ou do token. |
| Permissão de operação para reprocessar | Hoje o próprio comerciante pode reprocessar o seu dia (é inofensivo); em produção, um papel de operação no token. |
| Testes de mutação (Stryker.NET) | Medir se os testes unitários detectam mudanças nas regras de negócio. |
| Particionar `lancamento` por data | Volume alto de escrita e retenção. |
| Pub/Sub em vez de RabbitMQ em produção | Menos operação e custo no GCP (ADR-0005). |

## Riscos e mitigações
| Risco | Impacto | Mitigação |
|---|---|---|
| Consolidador parado ou lento (fila acumulando) | Saldo atrasado; Lançamentos não é afetado. | Fila durável; alerta de profundidade e idade da fila (> 60 s); consolidador escala pelo tamanho da fila. |
| Mensagem com erro na DLQ | Saldo sem aquele lançamento. | Alerta para qualquer mensagem na DLQ; corrigir a causa e devolver à fila (idempotente) ou reprocessar o dia. |
| Evento perdido ou saldo divergente | Relatório errado. | Reprocessamento do dia ([ADR-0008](adr/0008-reprocessamento-do-dia.md)), coberto por teste de integração. |
| Fila fora do ar | Eventos atrasam. | Outbox guarda os eventos; o publicador tenta de novo com espera crescente. |
| Vazamento de dados entre comerciantes | Exposição de dados (LGPD). | Comerciante só do token; toda consulta filtra por ele; teste de integração cobre. |
| Banco de Lançamentos como ponto único | Lançamentos indisponível. | Banco gerenciado com alta disponibilidade (failover) e backup; particionar por data quando o volume crescer. |
| Pico acima do previsto no consolidado | Perda acima de 5%. | Cache + escala horizontal; limite de requisições por cliente no gateway; teste de carga no CI. |
| Provedor de identidade fora do ar | Novos logins falham. | As APIs validam o JWT localmente, com as chaves do provedor em cache; provedor gerenciado com SLA. |
| Equipe sem experiência em operar RabbitMQ | Custo e risco de operação. | Em produção, Pub/Sub gerenciado; a troca fica isolada em `IEnvioDeEventos` e no consumidor. |

## Trade-offs e desafios enfrentados
- **Consistência eventual:** o saldo pode atrasar alguns segundos em relação ao lançamento. Aceitável para um relatório diário; a alternativa (atualizar o saldo de forma síncrona) violaria o requisito de isolamento de falha.
- **Simplicidade × flexibilidade:** dois serviços e um worker, sem orquestrador, sem ORM, sem mediadores. Cada peça a mais teria de pagar a própria complexidade.
- **Fila dentro do Docker local × serviço gerenciado em produção:** o código depende de um publicador e de um consumidor pequenos, isolados, para facilitar a troca.
- **Como reconstruir o saldo sem ler o banco do outro domínio:** a Consolidação passou a guardar tipo e valor de cada evento aplicado. A alternativa de enviar um "retrato" do dia foi descartada, porque um evento aplicado entre o retrato e a chegada dele seria apagado ([ADR-0008](adr/0008-reprocessamento-do-dia.md)).
- **UTC × dia do caixa:** instantes em UTC funcionam em qualquer fuso, mas o dia do caixa é local. Por isso, só o cálculo de "hoje" usa o fuso do comerciante ([ADR-0009](adr/0009-datas-utc-e-fuso-do-comerciante.md)).
