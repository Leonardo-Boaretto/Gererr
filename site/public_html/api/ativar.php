<?php
// POST {"chave": "...", "dispositivo": "<sha256 hex>"} -> {"licenca": "..."}
// Chamado pelo app Windows na primeira abertura.
declare(strict_types=1);
require __DIR__ . '/../../app/bootstrap.php';

if ($_SERVER['REQUEST_METHOD'] !== 'POST') {
    responder_json(405, ['erro' => 'Use POST.']);
}

$entrada = json_decode((string) file_get_contents('php://input'), true);
if (!is_array($entrada)) {
    responder_json(400, ['erro' => 'Corpo da requisição inválido.']);
}

try {
    $resultado = Licenca::ativar((string) ($entrada['chave'] ?? ''), strtolower((string) ($entrada['dispositivo'] ?? '')));
} catch (Throwable $erro) {
    registrar_erro('ativar: ' . $erro->getMessage());
    responder_json(500, ['erro' => 'Erro no servidor. Tente de novo em alguns minutos.']);
}

if (!$resultado['ok']) {
    responder_json($resultado['status'], ['erro' => $resultado['erro']]);
}
responder_json(200, ['licenca' => $resultado['licenca']]);
