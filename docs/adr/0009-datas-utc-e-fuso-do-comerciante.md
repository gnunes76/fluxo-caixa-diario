# ADR-0009 – Instantes em UTC; "hoje" no fuso do comerciante

**Situação:** Aceita

## Contexto
Há dois tipos de data no sistema, e eles se comportam de forma diferente:
- **Instantes** (`criado_em`, `ocorridoEm`, `processado_em`, `atualizado_em`): o momento exato em que algo aconteceu.
- **Data de competência**: o **dia do caixa** da loja. Ela fecha à meia-noite **local**, e não à meia-noite de Greenwich.

Antes desta decisão, "hoje" era calculado em UTC. Entre 21h e meia-noite de Brasília (já o dia seguinte em UTC), a API aceitava lançamentos com a data de amanhã, e a regra "data de competência não pode ser futura" ficava errada nesse intervalo.

## Decisão
- **Instantes continuam em UTC**, gravados como `timestamptz` e convertidos só na exibição. É a prática que funciona para sistemas em vários fusos.
- **"Hoje" é calculado no fuso do comerciante**, usado só para validar a data de competência e o reprocessamento. O fuso vem da configuração `FusoHorario` (padrão `America/Sao_Paulo`).
- No código, isso é um `TimeProvider` com o fuso (`RelogioDoComerciante`): `GetUtcNow()` para instantes e `GetLocalNow()` para "hoje". O domínio continua recebendo "hoje" de fora, e os testes fixam o relógio e o fuso.

## Alternativas consideradas
| Alternativa | Por que não |
|---|---|
| Manter "hoje" em UTC | A regra de data futura fica errada 3 horas por dia no Brasil. |
| Gravar tudo no horário local | Instantes ficam ambíguos e difíceis de comparar entre fusos; quebra a evolução para vários países. |
| Fuso do servidor (variável `TZ`) | Implícito: depende de onde o contêiner roda e afeta o processo inteiro. |

## Consequências
- (+) A regra de data futura vale para o dia real da loja; o painel e os testes usam o mesmo "hoje".
- (+) Os instantes continuam comparáveis e sem ambiguidade.
- (−) Um fuso por implantação. Para comerciantes em fusos diferentes, o fuso viria do cadastro de cada comerciante (ou de uma *claim* no token), e não da configuração. A mudança fica restrita ao `RelogioDoComerciante`.
