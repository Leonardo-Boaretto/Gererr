-- Mesmo esquema do mysql.sql, para rodar e testar localmente.

CREATE TABLE IF NOT EXISTS pedidos (
    id               INTEGER PRIMARY KEY AUTOINCREMENT,
    token            TEXT NOT NULL UNIQUE,
    email            TEXT NOT NULL,
    valor_centavos   INTEGER NOT NULL,
    status           TEXT NOT NULL,
    ip_link_url      TEXT NULL,
    ip_slug          TEXT NULL,
    ip_transacao     TEXT NULL,
    criado_em        TEXT NOT NULL,
    pago_em          TEXT NULL
);

CREATE TABLE IF NOT EXISTS licencas (
    id               INTEGER PRIMARY KEY AUTOINCREMENT,
    pedido_id        INTEGER NULL UNIQUE REFERENCES pedidos(id),
    chave_hash       TEXT NOT NULL UNIQUE,
    chave_cripto     TEXT NOT NULL,
    email            TEXT NOT NULL,
    status           TEXT NOT NULL,
    dispositivo_hash TEXT NULL,
    ativada_em       TEXT NULL,
    observacao       TEXT NOT NULL DEFAULT '',
    criada_em        TEXT NOT NULL
);
