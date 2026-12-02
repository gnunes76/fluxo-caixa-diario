# ADR-0004 – Saldo diário pré-calculado + cache curto

**Situação:** Aceita

## Contexto
Em dias de pico o consolidado recebe 50 req/s com no máximo 5% de perda.

## Decisão
- O saldo de cada (comerciante, dia) fica numa linha de `saldo_diario`, atualizada pelo Consolidador a cada evento (CQRS leve: modelo de escrita ≠ modelo de leitura).
- A API de Consolidado lê essa linha pela chave primária, com cache em memória de 5 segundos por (comerciante, dia).
- Mínimo de 2 instâncias atrás do balanceador.

## Alternativas consideradas
| Alternativa | Por que não |
|---|---|
| `SUM()` sobre os lançamentos a cada consulta | Custo cresce com o volume do dia; acopla leitura ao banco de escrita. |
| Cache distribuído (Redis) | Mais um componente para operar; o cache local de poucos segundos já basta para essa carga. Entra se houver muitas instâncias ou necessidade de invalidação imediata. |

## Consequências
- (+) Consulta O(1); 50 req/s é carga baixa mesmo sem cache.
- (+) O cache absorve rajadas de consultas iguais.
- (−) O saldo exibido pode ter até ~5 s de atraso adicional (além da consistência eventual). Aceitável para relatório diário.
