# ADR-0003 – Consumidor idempotente por eventId

**Situação:** Aceita

## Contexto
Com outbox e reentregas da fila, o mesmo `LancamentoRegistrado` pode ser processado mais de uma vez. Somar duas vezes o mesmo lançamento corromperia o saldo.

## Decisão
Em **uma transação** no banco do consolidado:
1. `INSERT INTO evento_processado (event_id) ... ON CONFLICT DO NOTHING`.
2. Se nenhuma linha foi inserida → evento repetido → só confirma (*ack*) a mensagem.
3. Senão → `INSERT ... ON CONFLICT (comerciante_id, data) DO UPDATE` somando ao saldo do dia; *commit*; *ack*.

A confirmação para a fila acontece **depois** do commit. Se o processo cair no meio, a mensagem volta e o passo 1 impede a soma em dobro.

## Alternativas consideradas
| Alternativa | Por que não |
|---|---|
| Recalcular o saldo do dia inteiro a cada evento | Idempotente por natureza, mas exigiria ler os lançamentos (banco do outro domínio) ou guardar cópia deles. |
| Confiar em "exatamente uma vez" do broker | Não existe garantia prática ponta a ponta. |

## Consequências
- (+) Efeito exatamente uma vez sobre o saldo; reentregas são seguras, o que permite *retry* sem medo.
- (−) Tabela `evento_processado` cresce; pode ser expurgada após o período máximo de reentrega (ex.: 30 dias).
