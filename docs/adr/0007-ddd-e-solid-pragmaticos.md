# ADR-0007 – DDD e SOLID aplicados de forma pragmática

**Situação:** Aceita

## Contexto
O sistema é pequeno (dois contextos, poucas regras), mas lida com dinheiro e precisa ser fácil de evoluir e de testar. Aplicar todos os padrões táticos de DDD e todas as abstrações possíveis tornaria o código maior que o problema.

## Decisão
**DDD estratégico – completo:**
- Dois contextos delimitados (*bounded contexts*): **Lançamentos** e **Consolidação**, cada um dono do próprio banco.
- Linguagem do negócio no código (`Lancamento`, `Dinheiro`, `DataCompetencia`, `Estornar`, `SaldoDiario`).
- Integração só por evento de domínio publicado (`LancamentoRegistrado`), como *published language*.

**DDD tático – onde há regra de negócio:**
- `Lancamento`: entidade imutável e raiz de agregado; valida as próprias regras (`Criar`) e sabe se estornar (`Estornar`).
- `Dinheiro`: *value object* (sempre positivo, até 2 casas, igualdade por valor).
- Estorno como operação de domínio: lançamento oposto, ligado ao original, uma única vez.
- `ServicoLancamentos`: serviço de aplicação que orquestra os casos de uso; o domínio não conhece banco nem HTTP.
- **Consolidação fica como projeção**, não como agregado rico: o saldo é derivado e reconstruível; a regra é uma soma (`CalculoSaldo`) aplicada de forma idempotente e atômica no banco (`ON CONFLICT ... DO UPDATE`). Modelar um agregado `SaldoDiario` carregado e salvo a cada evento só acrescentaria leitura e concorrência sem ganho de regra.

**SOLID:**
- **S:** domínio (regras), aplicação (casos de uso), dados (SQL), mensageria (envio) e endpoints (HTTP) em classes separadas.
- **D:** fronteiras atrás de interfaces – `IRepositorioLancamentos`, `IEnvioDeEventos`, `IAplicadorDeEventos`, `IConsultaSaldos`; relógio via `TimeProvider`. A composição acontece só no `Program.cs`.
- **O/L/I:** interfaces pequenas, uma por necessidade; trocar RabbitMQ por Pub/Sub é uma nova implementação de `IEnvioDeEventos`, sem alterar quem a usa.

## Alternativas consideradas
| Alternativa | Por que não |
|---|---|
| DDD tático completo (agregado de saldo, repositório genérico, mediator, domain events internos) | Muito código para pouca regra; mais difícil de ler e operar. |
| Sem camadas (SQL nos endpoints) | Rápido, mas sem testes de caso de uso e com troca de tecnologia cara. |

## Consequências
- (+) Casos de uso testados sem banco e sem fila (repositório em memória e relógio fixo nos testes).
- (+) Pontos de troca de tecnologia explícitos.
- (−) Algumas classes a mais (interfaces e serviço) em relação à versão mínima.
