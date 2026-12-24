<?php
// Avisos da InfinitePay. Não precisa cadastrar: o endereço vai junto em cada link criado.
// O aviso não é assinado, então só serve de gatilho: o pagamento é confirmado em /payment_check.
declare(strict_types=1);
require __DIR__ . '/../../app/bootstrap.php';

if ($_SERVER['REQUEST_METHOD'] !== 'POST') {
    responder_json(405, ['erro' => 'use POST']);
}
$aviso = json_decode((string) file_get_contents('php://input'), true);
if (!is_array($aviso)) {
    responder_json(400, ['erro' => 'corpo inválido']);
}

$token = (string) ($aviso['order_nsu'] ?? '');
$transacao = (string) ($aviso['transaction_nsu'] ?? '');
$slug = (string) ($aviso['invoice_slug'] ?? $aviso['slug'] ?? '');

if (Pedidos::porToken($token) === null) {
    // Não é um pedido nosso: 200 para a InfinitePay não ficar reenviando.
    responder_json(200, ['ok' => true, 'ignorado' => true]);
}

try {
    Pedidos::confirmarPagamento($token, $transacao, $slug);
} catch (Throwable $erro) {
    registrar_erro('webhook: ' . $erro->getMessage());
    // Fora de 2xx a InfinitePay tenta de novo mais tarde.
    responder_json(503, ['erro' => 'falha temporária']);
}

responder_json(200, ['ok' => true]);
