<?php
declare(strict_types=1);

// Ponto de entrada comum de todas as páginas e da API.
// Em testes, GAVETA_CONFIG aponta para outro arquivo de configuração.
$arquivoConfig = getenv('GAVETA_CONFIG') ?: __DIR__ . '/config.php';
if (!is_file($arquivoConfig)) {
    http_response_code(500);
    exit('Configuração ausente: copie app/config.example.php para app/config.php.');
}
$GLOBALS['gaveta_config'] = require $arquivoConfig;

date_default_timezone_set('America/Sao_Paulo');

require __DIR__ . '/src/funcoes.php';
require __DIR__ . '/src/Banco.php';
require __DIR__ . '/src/Chave.php';
require __DIR__ . '/src/Licenca.php';
require __DIR__ . '/src/InfinitePay.php';
require __DIR__ . '/src/Pedidos.php';
require __DIR__ . '/src/Email.php';
require __DIR__ . '/src/layout.php';
