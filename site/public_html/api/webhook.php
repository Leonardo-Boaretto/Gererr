<?php
// Notificações do Mercado Pago. Cadastre esta URL em:
// Suas integrações > Webhooks > Configurar notificações, evento "Pagamentos".
declare(strict_types=1);
require __DIR__ . '/../../app/bootstrap.php';

// O PHP transforma "data.id" da URL em "data_id".
$dataId = (string) ($_GET['data_id'] ?? '');
$tipo = (string) ($_GET['type'] ?? '');
if ($dataId === '') {
    $corpo = json_decode((string) file_get_contents('php://input'), true);
    $dataId = (string) ($corpo['data']['id'] ?? '');
    $tipo = $tipo ?: (string) ($corpo['type'] ?? '');
}

$valida = MercadoPago::assinaturaValida(
    (string) ($_SERVER['HTTP_X_SIGNATURE'] ?? ''),
    (string) ($_SERVER['HTTP_X_REQUEST_ID'] ?? ''),
    $dataId,
    (string) cfg('mp_webhook_secret')
);
if (!$valida) {
    responder_json(401, ['erro' => 'assinatura inválida']);
}

if ($tipo !== 'payment' || $dataId === '') {
    responder_json(200, ['ok' => true, 'ignorado' => true]);
}

try {
    // Nunca confia no corpo: busca o pagamento direto na API.
    $pagamento = MercadoPago::buscarPagamento($dataId);
    $chave = Pedidos::aplicarPagamento($pagamento);
    if ($chave !== null) {
        $pedido = Pedidos::porToken((string) $pagamento['external_reference']);
        Email::enviarChave((string) $pedido['email'], $chave);
    }
} catch (Throwable $erro) {
    registrar_erro('webhook: ' . $erro->getMessage());
    // 500 faz o Mercado Pago tentar de novo mais tarde.
    responder_json(500, ['erro' => 'falha temporária']);
}

responder_json(200, ['ok' => true]);
