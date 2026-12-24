-- Rode uma vez no phpMyAdmin da Hostinger (aba SQL).

CREATE TABLE IF NOT EXISTS pedidos (
    id               INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    token            CHAR(32)     NOT NULL UNIQUE,
    email            VARCHAR(255) NOT NULL,
    valor_centavos   INT UNSIGNED NOT NULL,
    status           VARCHAR(20)  NOT NULL, -- pendente, pago, reembolsado
    ip_link_url      VARCHAR(500) NULL,
    ip_slug          VARCHAR(80)  NULL,
    ip_transacao     VARCHAR(80)  NULL,
    criado_em        DATETIME     NOT NULL,
    pago_em          DATETIME     NULL,
    INDEX (email)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS licencas (
    id               INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    pedido_id        INT UNSIGNED NULL UNIQUE, -- NULL = chave criada no painel admin
    chave_hash       CHAR(64)     NOT NULL UNIQUE,
    chave_cripto     TEXT         NOT NULL,
    email            VARCHAR(255) NOT NULL,
    status           VARCHAR(20)  NOT NULL,    -- ativa, revogada
    dispositivo_hash CHAR(64)     NULL,
    ativada_em       DATETIME     NULL,
    observacao       VARCHAR(255) NOT NULL DEFAULT '',
    criada_em        DATETIME     NOT NULL,
    INDEX (email),
    FOREIGN KEY (pedido_id) REFERENCES pedidos(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
