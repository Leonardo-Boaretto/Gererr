<?php
// Imita as duas rotas do Checkout Integrado da InfinitePay que o site usa.
// Os pagamentos "existentes" ficam em MOCK_IP_DADOS (JSON), escritos pelo teste:
// { "transacao|slug": {"order_nsu": "...", "amount": 2990} }
$dados = getenv('MOCK_IP_DADOS');
$caminho = parse_url($_SERVER['REQUEST_URI'], PHP_URL_PATH);
$corpo = json_decode((string) file_get_contents('php://input'), true) ?: [];
header('Content-Type: application/json');

if (($_SERVER['HTTP_X_API_KEY'] ?? '') !== 'inchk_teste' || ($corpo['handle'] ?? '') !== 'loja-teste') {
    http_response_code(403);
    echo '{"error":"forbidden"}';
    return;
}

if ($_SERVER['REQUEST_METHOD'] === 'POST' && $caminho === '/links') {
    file_put_contents($dados . '.links', json_encode($corpo) . "\n", FILE_APPEND);
    echo json_encode(['url' => 'https://checkout.infinitepay.io/loja-teste/' . substr(md5((string) $corpo['order_nsu']), 0, 8)]);
    return;
}

if ($_SERVER['REQUEST_METHOD'] === 'POST' && $caminho === '/payment_check') {
    file_put_contents($dados . '.consultas', "x", FILE_APPEND);
    $chave = ($corpo['transaction_nsu'] ?? '') . '|' . ($corpo['slug'] ?? '');
    if ($chave === 't-erro|s-erro') {
        http_response_code(500);
        echo '{"error":"internal"}';
        return;
    }
    $pagamentos = json_decode((string) @file_get_contents($dados), true) ?: [];
    $p = $pagamentos[$chave] ?? null;
    // Como a API real: dados que não batem dão 200 com success/paid false, não erro.
    if ($p === null || $p['order_nsu'] !== ($corpo['order_nsu'] ?? '')) {
        echo json_encode(['success' => false, 'paid' => false]);
        return;
    }
    echo json_encode(['success' => true, 'paid' => true, 'amount' => $p['amount'], 'paid_amount' => $p['amount'] + 10, 'installments' => 1, 'capture_method' => 'pix']);
    return;
}

http_response_code(404);
echo '{"error":"rota desconhecida"}';
