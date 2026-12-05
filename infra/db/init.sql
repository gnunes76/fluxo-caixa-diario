-- Um banco por domínio. Localmente ficam na mesma instância do PostgreSQL;
-- em produção podem ser instâncias separadas sem mudar o código.
CREATE DATABASE lancamentos;
CREATE DATABASE consolidado;

\connect lancamentos

-- Fonte da verdade: fatos imutáveis.
CREATE TABLE lancamento (
    id               uuid          PRIMARY KEY,
    comerciante_id   text          NOT NULL,
    tipo             text          NOT NULL CHECK (tipo IN ('Credito', 'Debito')),
    valor            numeric(18,2) NOT NULL CHECK (valor > 0),
    data_competencia date          NOT NULL,
    descricao        varchar(200),
    criado_em        timestamptz   NOT NULL,
    estorno_de       uuid          REFERENCES lancamento (id)  -- preenchido só nos estornos
);
CREATE INDEX ix_lancamento_comerciante_data ON lancamento (comerciante_id, data_competencia);
-- Um lançamento só pode ser estornado uma vez (vale mesmo com pedidos simultâneos).
CREATE UNIQUE INDEX ux_lancamento_estorno_de ON lancamento (estorno_de) WHERE estorno_de IS NOT NULL;

-- Outbox: gravado na mesma transação do lançamento (ADR-0002).
CREATE TABLE outbox (
    id           bigserial   PRIMARY KEY,
    event_id     uuid        NOT NULL UNIQUE,
    tipo_evento  text        NOT NULL,
    payload      jsonb       NOT NULL,
    criado_em    timestamptz NOT NULL,
    publicado_em timestamptz
);
CREATE INDEX ix_outbox_pendentes ON outbox (id) WHERE publicado_em IS NULL;

\connect consolidado

-- Projeção de leitura: uma linha por comerciante e dia (ADR-0004).
CREATE TABLE saldo_diario (
    comerciante_id         text          NOT NULL,
    data                   date          NOT NULL,
    total_creditos         numeric(18,2) NOT NULL DEFAULT 0,
    total_debitos          numeric(18,2) NOT NULL DEFAULT 0,
    quantidade_lancamentos integer       NOT NULL DEFAULT 0,
    atualizado_em          timestamptz   NOT NULL,
    PRIMARY KEY (comerciante_id, data)
);

-- Idempotência do consumidor (ADR-0003) e registro do que entrou no saldo:
-- com comerciante, dia, tipo e valor, o saldo do dia pode ser reconstruído (ADR-0008).
CREATE TABLE evento_processado (
    event_id       uuid          PRIMARY KEY,
    comerciante_id text          NOT NULL,
    data           date          NOT NULL,
    tipo           text          NOT NULL CHECK (tipo IN ('Credito', 'Debito')),
    valor          numeric(18,2) NOT NULL,
    processado_em  timestamptz   NOT NULL
);
CREATE INDEX ix_evento_processado_comerciante_data ON evento_processado (comerciante_id, data);
