# Registro de decisões de arquitetura (ADR)

Cada decisão relevante tem uma página: contexto, decisão, alternativas consideradas e consequências.

| ADR | Decisão | Situação |
|---|---|---|
| [0001](0001-estilo-dois-servicos.md) | Dois serviços e um worker, cada um com seu banco | Aceita |
| [0002](0002-comunicacao-assincrona-outbox.md) | Comunicação assíncrona por fila com padrão Outbox | Aceita |
| [0003](0003-idempotencia.md) | Consumidor idempotente por `eventId` | Aceita |
| [0004](0004-saldo-pre-calculado.md) | Saldo diário pré-calculado + cache curto | Aceita |
| [0005](0005-stack-tecnologica.md) | .NET 10, PostgreSQL, RabbitMQ, Dapper | Aceita |
| [0006](0006-seguranca-oidc-jwt.md) | OAuth2/OIDC com JWT; gateway e WAF na borda | Aceita |
| [0007](0007-ddd-e-solid-pragmaticos.md) | DDD e SOLID aplicados de forma pragmática | Aceita |
| [0008](0008-reprocessamento-do-dia.md) | Reprocessamento do dia: reenvio dos eventos + reconstrução do saldo | Aceita |
| [0009](0009-datas-utc-e-fuso-do-comerciante.md) | Instantes em UTC; "hoje" no fuso do comerciante | Aceita |
