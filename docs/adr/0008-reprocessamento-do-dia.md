# ADR-0008 – Reprocessamento do dia (reenvio + reconstrução do saldo)

**Situação:** Aceita

## Contexto
O saldo diário é uma projeção (ADR-0004). Outbox, reentrega da fila e DLQ já recuperam as falhas comuns, mas sobram dois casos que exigem uma ação deliberada:
1. **Evento que não chegou** à Consolidação (ex.: mensagem descartada por engano, fila restaurada de backup).
2. **Saldo guardado divergente** (ex.: correção manual errada no banco, bug corrigido depois, restauração parcial).

O enunciado pede "estratégias de recuperação" na resiliência. Recuperar precisa ser seguro a qualquer momento, sem saber de antemão o que se perdeu.

## Decisão
Um único comando de negócio: **reprocessar o dia** de um comerciante (`POST /lancamentos/reprocessamento?data=AAAA-MM-DD`). Em uma transação, a API de Lançamentos:
1. Marca para reenvio os `LancamentoRegistrado` daquele comerciante e dia que já estão no outbox (com o **mesmo `eventId`** original).
2. Grava no outbox o evento `ReprocessamentoSolicitado`.

Na Consolidação:
- Os eventos reenviados passam pelo consumidor idempotente (ADR-0003): os já aplicados são ignorados; os que faltavam entram. **Resolve o caso 1.**
- Ao receber `ReprocessamentoSolicitado`, o consolidador **reconstrói o saldo do dia** a partir da tabela `evento_processado`, que passou a guardar comerciante, dia, tipo e valor de cada evento aplicado. A soma usa a regra do domínio (`CalculoSaldo.Totais`) e substitui o valor guardado. **Resolve o caso 2.**
- A reconstrução trava a linha do saldo antes de ler os eventos: um evento aplicado ao mesmo tempo entra na leitura ou é somado por cima, nunca perdido.

A ordem de chegada não importa: cada operação é correta sozinha e idempotente.

## Alternativas consideradas
| Alternativa | Por que não |
|---|---|
| Consolidação lê o banco de Lançamentos para recalcular | Quebra a fronteira entre os contextos (cada um é dono do seu banco, ADR-0001). |
| Lançamentos envia um "retrato" do dia com todos os lançamentos | Um evento aplicado entre o retrato e a chegada dele seria apagado do saldo; exigiria ordenação global. |
| Zerar o saldo e reenviar tudo | A fila não garante ordem entre vários consumidores: um evento poderia chegar antes do "zerar" e se perder. |
| Só documentar o procedimento manual | O enunciado pede estratégias de recuperação; manual é sujeito a erro e não é verificável por teste. |

## Consequências
- (+) Recuperação de ponta a ponta com uma chamada, segura a qualquer momento (pode ser repetida).
- (+) Verificada por teste de integração (evento "perdido" + saldo corrompido → saldo correto) e pelo teste de resiliência do CI.
- (−) `evento_processado` cresce mais (guarda tipo e valor). Em produção, expurgar junto com a política de retenção.
- (−) O reenvio depende de o outbox guardar os eventos. Se o outbox for expurgado, o reenvio passa a ler a tabela `lancamento` (precisaria guardar o `eventId` nela).
- (−) Hoje o próprio comerciante pode pedir o reprocessamento do seu dia (é inofensivo). Em produção, seria uma permissão de operação (papel no token).
