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
     * Confirma na InfinitePay um pagamento avisado pelo webhook ou pela volta do cliente
     * e, se estiver tudo certo, libera a chave e manda o e-mail.
     *
     * Nada do que chega de fora é aceito sem /payment_check: o webhook não é assinado.
     * Idempotente: só um processo consegue mudar pendente -> pago, então cada pedido
     * gera no máximo uma chave, mesmo com avisos repetidos ou chegando juntos.
     * Devolve true se liberou a chave agora.
     */
    public static function confirmarPagamento(string $token, string $transacao, string $slug): bool
    {
        $pedido = self::porToken($token);
        if ($pedido === null || $pedido['status'] !== 'pendente') {
            return false; // pedido desconhecido ou já resolvido: não precisa perguntar de novo
        }
        $formato = '/^[A-Za-z0-9._:-]{1,80}$/';
        if (!preg_match($formato, $transacao) || !preg_match($formato, $slug)) {
            return false;
        }

        $retorno = InfinitePay::confirmar($token, $transacao, $slug);
        if (($retorno['success'] ?? false) !== true || ($retorno['paid'] ?? false) !== true) {
            return false; // não pago, ou os dados não batem
        }
        // amount é o valor cobrado; paid_amount pode ser maior (juros do parcelamento).
        $valor = (int) ($retorno['amount'] ?? 0);
        if ($valor < (int) $pedido['valor_centavos']) {
            registrar_erro("Pedido {$pedido['id']}: valor confirmado ($valor) menor que o preço.");
            return false;
        }

        $chave = Banco::transacao(function () use ($pedido, $transacao, $slug) {
            $mudou = Banco::executar(
                "UPDATE pedidos SET status = 'pago', ip_transacao = ?, ip_slug = ?, pago_em = ? WHERE id = ? AND status = 'pendente'",
                [$transacao, $slug, agora(), $pedido['id']]
            )->rowCount();
            return $mudou === 0 ? null : Licenca::criar((string) $pedido['email'], (int) $pedido['id']);
        });
        if ($chave === null) {
            return false;
        }
        try {
            Email::enviarChave((string) $pedido['email'], $chave);
        } catch (Throwable $erro) {
            // A chave já está salva e aparece na página; o e-mail é só uma cópia.
            registrar_erro("Pedido {$pedido['id']}: e-mail não enviado: " . $erro->getMessage());
        }
        return true;
    }

    /** Reembolso feito pelo app da InfinitePay: o admin marca aqui e a chave é cancelada. */
    public static function marcarReembolsado(int $pedidoId): void
    {
        Banco::transacao(function () use ($pedidoId) {
            Banco::executar("UPDATE pedidos SET status = 'reembolsado' WHERE id = ?", [$pedidoId]);
            Licenca::revogarPorPedido($pedidoId);
        });
    }

    /** Chave do pedido em texto, para a página de obrigado e reenvio. */
    public static function chaveDoPedido(int $pedidoId): ?string
    {
        $licenca = Banco::linha('SELECT chave_cripto FROM licencas WHERE pedido_id = ?', [$pedidoId]);
        return $licenca ? Chave::descriptografar((string) $licenca['chave_cripto']) : null;
    }
}
