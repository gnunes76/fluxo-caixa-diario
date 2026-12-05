# ADR-0005 – .NET 10, PostgreSQL, RabbitMQ, Dapper

**Situação:** Aceita

## Decisão e motivos
| Item | Escolha | Motivo | Alternativas |
|---|---|---|---|
| Linguagem/runtime | **C# / .NET 10 (LTS)**, ASP.NET Core *minimal APIs* | Linguagem de domínio do autor; LTS com suporte até novembro de 2028 (o .NET 8 saiu de suporte em 10/11/2026); ótimo desempenho; contêiner pequeno. | Java/Spring (equivalente; sem vantagem aqui). |
| Acesso a dados | **Dapper** + SQL explícito | SQL visível e revisável; pouco código; controle de `ON CONFLICT` e `SKIP LOCKED`. | EF Core (produtivo, mas esconde o SQL justamente nos pontos críticos). |
| Banco | **PostgreSQL 16** | Sem licença; `ON CONFLICT` e `SKIP LOCKED` nativos; gerenciado no GCP (Cloud SQL). | SQL Server (licença), NoSQL (sem necessidade; dados são relacionais e transacionais). |
| Mensageria | **RabbitMQ** (AMQP), filas duráveis, DLQ | Simples de rodar localmente e de explicar; confirmações e DLQ prontas. | **Pub/Sub** em produção no GCP (menos operação e custo); Kafka (desproporcional ao volume). |
| Balanceador local | **Nginx** | Mostra a "farm" no Docker Compose com uma configuração de poucas linhas. | Traefik, HAProxy. |
| Testes | xUnit (unitários); **Testcontainers** (integração com PostgreSQL e RabbitMQ reais); k6 para carga | Padrão de mercado. O Testcontainers sobe contêineres descartáveis com as mesmas imagens do ambiente; o k6 roda em contêiner, sem instalação. | NUnit; banco em memória (não testa o SQL real); JMeter. |

## Consequências
- (+) Tudo gratuito e reproduzível com `docker compose up`.
- (−) Em produção no GCP, trocar RabbitMQ por Pub/Sub exige reescrever o publicador e o consumidor (código pequeno e isolado: `PublicadorOutbox` e `ConsumidorLancamentos`).
