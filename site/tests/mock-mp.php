<?php
// Imita as duas rotas da API do Mercado Pago que o site usa.
// Os pagamentos ficam em MOCK_MP_DADOS (JSON), escritos pelo teste.
$dados = getenv('MOCK_MP_DADOS');
$caminho = parse_url($_SERVER['REQUEST_URI'], PHP_URL_PATH);
header('Content-Type: application/json');

if (($_SERVER['HTTP_AUTHORIZATION'] ?? '') !== 'Bearer TEST-token') {
    http_response_code(401);
    echo '{"message":"invalid token"}';
    return;
}

if ($_SERVER['REQUEST_METHOD'] === 'POST' && $caminho === '/checkout/preferences') {
    $corpo = json_decode(file_get_contents('php://input'), true);
    file_put_contents($dados . '.preferencia', json_encode($corpo));
    echo json_encode(['id' => 'pref-123', 'init_point' => 'https://mp.exemplo/checkout?pref=pref-123']);
    return;
}

if (preg_match('#^/v1/payments/(\w+)$#', $caminho, $m)) {
    $pagamentos = json_decode((string) @file_get_contents($dados), true) ?: [];
    if (!isset($pagamentos[$m[1]])) {
        http_response_code(404);
        echo '{"message":"not found"}';
        return;
    }
    echo json_encode($pagamentos[$m[1]]);
    return;
}

http_response_code(404);
echo '{"message":"rota desconhecida"}';
