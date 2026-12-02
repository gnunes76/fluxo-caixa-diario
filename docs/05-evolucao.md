# 5. Arquitetura de transição e evolução

## Transição (se houver um controle de caixa legado)
O enunciado não descreve sistema legado. Se o comerciante já usa um controle (planilha ou sistema antigo), a migração segue o padrão **strangler** (estrangulamento gradual), sem "virada única":

| Fase | O que acontece | Risco controlado |
|---|---|---|
| 1. Carga inicial | Importar o histórico como lançamentos (lote), gerando eventos para montar os saldos. | Conferir saldo calculado × saldo do legado por dia. |
| 2. Convivência | Novos lançamentos entram pelo sistema novo; um adaptador replica para o legado enquanto relatórios antigos existirem. | Divergência detectada por conciliação diária automática. |
| 3. Corte | Relatórios passam a ler só o consolidado novo; adaptador desligado. | Volta atrás possível até o corte (legado ainda atualizado). |

## Melhorias e expansões
| Evolução | Por quê |
|---|---|
| Papéis distintos (operador de caixa lança; gestor consulta) | Controle interno; basta um *claim* de papel no token. |
| Saldo acumulado e relatórios por período | Usa a mesma projeção (soma de dias). |
| Integração com PDV, adquirentes e extrato bancário | Lançamentos automáticos; conciliação (BIAN *Account Reconciliation*). |
| Contabilização (BIAN *Financial Accounting*) | Enviar o resumo diário ao razão contábil. |
| Reprocessamento sob demanda | Reconstruir `saldo_diario` a partir de `lancamento` (comando operacional). |
| Particionar `lancamento` por data | Volume alto de escrita e retenção. |
| Pub/Sub em vez de RabbitMQ em produção | Menos operação e custo no GCP (ADR-0005). |

## Trade-offs e desafios enfrentados
- **Consistência eventual:** o saldo pode atrasar alguns segundos em relação ao lançamento. Aceitável para um relatório diário; a alternativa (atualizar o saldo de forma síncrona) violaria o requisito de isolamento de falha.
- **Simplicidade × flexibilidade:** dois serviços e um worker, sem orquestrador, sem ORM, sem mediadores. Cada peça a mais teria de pagar a própria complexidade.
- **Fila dentro do Docker local × serviço gerenciado em produção:** o código depende de um publicador e de um consumidor pequenos, isolados, para facilitar a troca.
