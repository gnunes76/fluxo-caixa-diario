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
- Consolidação com as mesmas camadas do lado de lançamentos: `ServicoConsolidacao` (aplicação) usa `CalculoSaldo` (domínio) e `IRepositorioSaldos`; o consumidor da fila só traduz a mensagem e chama o serviço.
- **Repositórios como portas do domínio:** as interfaces (`IRepositorioLancamentos`, `IRepositorioSaldos`) ficam em `Dominio/`, e as implementações em PostgreSQL em `Dados/`. O domínio diz do que precisa; a infraestrutura obedece. As dependências apontam para o domínio: `Aplicacao → Dominio ← Dados`.
- **Consolidação fica como projeção**, não como agregado rico: o saldo é derivado e reconstruível; a regra é uma soma (`CalculoSaldo`) aplicada de forma idempotente e atômica no banco (`ON CONFLICT ... DO UPDATE`). Modelar um agregado `SaldoDiario` carregado e salvo a cada evento só acrescentaria leitura e concorrência sem ganho de regra.

**SOLID:**
- **S:** domínio (regras), aplicação (casos de uso), dados (SQL), mensageria (envio) e endpoints (HTTP) em classes separadas.
- **D:** fronteiras atrás de interfaces – `IRepositorioLancamentos`, `IEnvioDeEventos`, `IRepositorioSaldos`, `IConsultaSaldos`; relógio via `TimeProvider`. A composição acontece só no `Program.cs`.
- **O/L/I:** interfaces pequenas, uma por necessidade; trocar RabbitMQ por Pub/Sub é uma nova implementação de `IEnvioDeEventos`, sem alterar quem a usa.

**Projeto compartilhado (`FluxoCaixa.Comum`) sem domínio – de propósito:**
- Cada contexto tem o próprio modelo; um domínio compartilhado acoplaria Lançamentos e Consolidação (mudar um quebraria o outro).
- O `Comum` guarda só a *linguagem publicada* (o contrato do evento `LancamentoRegistrado`) e código técnico transversal (topologia da fila e validação de JWT).
- Evolução prevista: separar em `FluxoCaixa.Contratos` (só o evento) e `FluxoCaixa.Infra` (fila e autenticação).

**API de Consolidado sem domínio – de propósito:** é o lado de leitura do CQRS; não há regra de negócio, só a consulta (`IConsultaSaldos`).

## Alternativas consideradas
| Alternativa | Por que não |
|---|---|
| Um projeto por camada em cada contexto (Domain, Application, Infrastructure, Api) | O compilador garantiria a direção das dependências, mas seriam ~8 projetos a mais para um sistema deste tamanho; aqui as camadas são pastas. |
| DDD tático completo (agregado de saldo, repositório genérico, mediator, domain events internos) | Muito código para pouca regra; mais difícil de ler e operar. |
| Sem camadas (SQL nos endpoints) | Rápido, mas sem testes de caso de uso e com troca de tecnologia cara. |

## Consequências
- (+) Casos de uso testados sem banco e sem fila (repositório em memória e relógio fixo nos testes); o SQL e a mensageria reais são verificados à parte, em testes de integração com PostgreSQL e RabbitMQ em contêiner (Testcontainers).
- (+) Pontos de troca de tecnologia explícitos.
- (−) Algumas classes a mais (interfaces e serviço) em relação à versão mínima.
