<?php
// GET ?token=... -> situação do pedido; a chave só aparece depois do pagamento.
// A página de obrigado consulta isto a cada poucos segundos.
declare(strict_types=1);
require __DIR__ . '/../../app/bootstrap.php';

$pedido = Pedidos::porToken((string) ($_GET['token'] ?? ''));
if ($pedido === null) {
    responder_json(404, ['erro' => 'Pedido não encontrado.']);
}

$resposta = ['status' => $pedido['status'], 'email' => $pedido['email']];
if ($pedido['status'] === 'pago') {
    $resposta['chave'] = Pedidos::chaveDoPedido((int) $pedido['id']);
}
responder_json(200, $resposta);
