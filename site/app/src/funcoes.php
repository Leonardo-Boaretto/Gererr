<?php
declare(strict_types=1);

function cfg(string $nome, mixed $padrao = null): mixed
{
    return $GLOBALS['gaveta_config'][$nome] ?? $padrao;
}

/** Escapa texto para HTML. */
function e(?string $texto): string
{
    return htmlspecialchars($texto ?? '', ENT_QUOTES | ENT_SUBSTITUTE, 'UTF-8');
}

function preco_formatado(?int $centavos = null): string
{
    $centavos ??= (int) cfg('preco_centavos');
    return 'R$ ' . number_format($centavos / 100, 2, ',', '.');
}

function url(string $caminho = ''): string
{
    return rtrim((string) cfg('url_base'), '/') . '/' . ltrim($caminho, '/');
}

function mercado_pago_configurado(): bool
{
    return cfg('mp_access_token') !== '' && cfg('mp_webhook_secret') !== '';
}

function responder_json(int $status, array $dados): never
{
    http_response_code($status);
    header('Content-Type: application/json; charset=utf-8');
    header('Cache-Control: no-store');
    echo json_encode($dados, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES);
    exit;
}

function agora(): string
{
    return gmdate('Y-m-d H:i:s');
}

function b64url_codificar(string $bytes): string
{
    return rtrim(strtr(base64_encode($bytes), '+/', '-_'), '=');
}

function b64url_decodificar(string $texto): string|false
{
    $resto = strlen($texto) % 4;
    if ($resto) {
        $texto .= str_repeat('=', 4 - $resto);
    }
    return base64_decode(strtr($texto, '-_', '+/'), true);
}

function registrar_erro(string $mensagem): void
{
    error_log('[gaveta] ' . $mensagem);
}
