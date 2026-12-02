# ADR-0002 – Comunicação assíncrona por fila com padrão Outbox

**Situação:** Aceita

## Contexto
O consolidado precisa saber de cada lançamento, mas o lançamento não pode depender da disponibilidade do consolidado. Gravar no banco e publicar na fila são duas operações em sistemas diferentes: sem cuidado, uma pode acontecer sem a outra (lançamento gravado e evento perdido, ou o contrário).

## Decisão
- A API de Lançamentos grava o lançamento **e** uma linha na tabela `outbox` **na mesma transação** de banco.
- Um publicador em segundo plano (dentro da própria API) lê o outbox, publica na fila com mensagem persistente e *publisher confirms*, e só então marca a linha como publicada.
- Várias instâncias da API publicam em paralelo sem duplicar trabalho: `SELECT ... FOR UPDATE SKIP LOCKED`.

## Alternativas consideradas
| Alternativa | Por que não |
|---|---|
| Chamada HTTP síncrona ao consolidado | Viola o requisito: consolidado fora → lançamento falha ou fica lento. |
| Publicar na fila direto, sem outbox | Se a fila estiver fora ou o processo cair entre o commit e a publicação, o evento se perde. |
| Consolidador lendo o outbox por *polling*, sem fila (avaliada) | Ainda mais enxuta, mas acopla o consolidador ao banco de lançamentos e perde a DLQ e o escalonamento natural por consumidores. Fica como alternativa válida para volume muito baixo. |
| CDC (Debezium) | Infraestrutura pesada para dois serviços. |

## Consequências
- (+) Nenhum evento perdido; lançamentos funciona com fila ou consolidado fora.
- (−) Entrega "pelo menos uma vez": o mesmo evento pode chegar duas vezes → exige idempotência (ADR-0003).
- (−) Consistência eventual: segundos de atraso no saldo.
