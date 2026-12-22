<?php
declare(strict_types=1);

final class Pedidos
{
    public static function criar(string $email): array
    {
        $pedido = [
            'token'          => bin2hex(random_bytes(16)),
            'email'          => $email,
            'valor_centavos' => (int) cfg('preco_centavos'),
        ];
        Banco::executar(
            "INSERT INTO pedidos (token, email, valor_centavos, status, criado_em) VALUES (?, ?, ?, 'pendente', ?)",
            [$pedido['token'], $email, $pedido['valor_centavos'], agora()]
        );
        $pedido['id'] = (int) Banco::pdo()->lastInsertId();
        return $pedido;
    }

    public static function porToken(string $token): ?array
    {
        return preg_match('/^[a-f0-9]{32}$/', $token)
            ? Banco::linha('SELECT * FROM pedidos WHERE token = ?', [$token])
            : null;
    }

    /**
     * Aplica um pagamento lido da API do Mercado Pago (nunca do corpo do webhook).
     * Idempotente: o Mercado Pago repete notificações, e cada pedido gera no máximo uma chave.
     * Devolve a chave criada nesta chamada, ou null se nada novo aconteceu.
     */
    public static function aplicarPagamento(array $pagamento): ?string
    {
        $pedido = self::porToken((string) ($pagamento['external_reference'] ?? ''));
        if ($pedido === null) {
            registrar_erro('Pagamento ' . ($pagamento['id'] ?? '?') . ' sem pedido correspondente.');
            return null;
        }
        $status = (string) ($pagamento['status'] ?? '');

        if (in_array($status, ['refunded', 'charged_back'], true)) {
            Banco::transacao(function () use ($pedido, $status) {
                Banco::executar('UPDATE pedidos SET status = ? WHERE id = ?', [$status === 'refunded' ? 'reembolsado' : 'estornado', $pedido['id']]);
                Licenca::revogarPorPedido((int) $pedido['id']);
            });
            return null;
        }

        if ($status !== 'approved') {
            return null; // pendente, em análise, rejeitado: espera a próxima notificação
        }

        $valorPago = (int) round(((float) ($pagamento['transaction_amount'] ?? 0)) * 100);
        if (($pagamento['currency_id'] ?? '') !== 'BRL' || $valorPago < (int) $pedido['valor_centavos']) {
            registrar_erro("Pedido {$pedido['id']}: valor ou moeda não conferem (pago $valorPago).");
            return null;
        }

        return Banco::transacao(function () use ($pedido, $pagamento) {
            // Só um processo consegue mudar pendente -> pago; os outros saem sem gerar chave.
            $mudou = Banco::executar(
                "UPDATE pedidos SET status = 'pago', mp_pagamento_id = ?, pago_em = ? WHERE id = ? AND status = 'pendente'",
                [(string) $pagamento['id'], agora(), $pedido['id']]
            )->rowCount();
            if ($mudou === 0) {
                return null;
            }
            return Licenca::criar((string) $pedido['email'], (int) $pedido['id']);
        });
    }

    /** Chave do pedido em texto, para a página de obrigado e reenvio. */
    public static function chaveDoPedido(int $pedidoId): ?string
    {
        $licenca = Banco::linha('SELECT chave_cripto FROM licencas WHERE pedido_id = ?', [$pedidoId]);
        return $licenca ? Chave::descriptografar((string) $licenca['chave_cripto']) : null;
    }
}
