# 4. Estimativa de custos (infraestrutura e licenças)

> **Ordem de grandeza** para a carga do enunciado (pico de 50 req/s no consolidado), em GCP, região São Paulo. Valores de referência para comparar alternativas; **confirmar na [calculadora oficial do GCP](https://cloud.google.com/products/calculator)** antes de qualquer decisão.

## Licenças
| Item | Custo |
|---|---|
| .NET 10, PostgreSQL, RabbitMQ, Nginx | **Zero** (código aberto) |
| SQL Server (alternativa avaliada) | Licença paga por núcleo — um dos motivos da escolha do PostgreSQL (ADR-0005) |

## Infraestrutura mensal (produção mínima com alta disponibilidade)
| Componente | Dimensionamento | Faixa estimada (US$/mês) |
|---|---|---|
| API de Lançamentos (Cloud Run) | mín. 2 instâncias de 0,5 vCPU / 512 MB | 30 – 60 |
| API de Consolidado (Cloud Run) | mín. 2 instâncias de 0,5 vCPU / 512 MB | 30 – 60 |
| Consolidador (Cloud Run, sempre ativo) | 1–2 instâncias pequenas | 15 – 40 |
| Cloud SQL PostgreSQL, HA regional | 2 bancos lógicos em 1 instância pequena (2 vCPU) com réplica de failover | 150 – 250 |
| Mensageria | Pub/Sub (volume baixo) **ou** RabbitMQ em VM pequena / plano gerenciado | 5 – 60 |
| Balanceador + Cloud Armor | 1 regra de encaminhamento + política básica | 25 – 40 |
| Logs e monitoramento | dentro da cota gratuita na maior parte | 0 – 20 |
| **Total** | | **~ 255 – 530** |

## Onde está o custo e como reduzir
- **O banco é o item mais caro** (alta disponibilidade dobra a instância). Começar com uma instância HA com os dois bancos lógicos e separar fisicamente só quando a carga exigir.
- Pub/Sub custa menos que manter RabbitMQ em produção nesse volume; a troca é limitada ao publicador e ao consumidor (ADR-0005).
- Apigee tem custo próprio relevante; só se justifica se o banco já o usa como gateway corporativo (provável). Caso contrário, Cloud Load Balancing + Cloud Armor bastam.
- Ambientes de desenvolvimento/homologação: Cloud Run com mínimo 0 instâncias e banco sem HA → custo de poucas dezenas de dólares.
