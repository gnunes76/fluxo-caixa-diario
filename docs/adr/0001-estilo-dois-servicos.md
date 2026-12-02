# ADR-0001 – Dois serviços e um worker, cada um com seu banco

**Situação:** Aceita

## Contexto
O enunciado pede dois serviços (lançamentos e consolidado diário) e exige que o de lançamentos não fique indisponível se o consolidado cair. Isolamento de falha só existe com processos separados.

## Decisão
- **API de Lançamentos** (escrita) com banco próprio.
- **Consolidador** (worker, sem HTTP de negócio) que transforma eventos em saldo.
- **API de Consolidado** (leitura) que lê o saldo calculado. Compartilha o banco com o Consolidador, porque os dois pertencem ao mesmo domínio.

## Alternativas consideradas
| Alternativa | Por que não |
|---|---|
| Monolito com dois módulos | Uma falha ou pico no relatório afetaria os lançamentos (mesmo processo). |
| Consolidado calculado na API de leitura (sem worker) | Somar lançamentos a cada consulta é caro no pico e mistura leitura com processamento. |
| Mais microsserviços (por entidade, por operação) | Complexidade sem requisito que a justifique. |

## Consequências
- (+) Cada lado escala e falha de forma independente.
- (+) Consolidador e API de consulta escalam separadamente (processamento × leitura).
- (−) Três implantações e dois bancos lógicos para operar.
