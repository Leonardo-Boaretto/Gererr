<?php
// Copie este arquivo para config.php (na mesma pasta) e preencha.
// config.php nunca vai pro Git: ele guarda segredos.

return [
    // --- Produto ---
    'produto_nome'   => 'Gaveta',
    'produto_slogan' => 'O gerenciador de arquivos que fica no seu PC.',
    'preco_centavos' => 2990,                 // R$ 29,90
    'versao_app'     => '1.0.0',
    'download_url'   => '/download/Gaveta-Setup.exe', // link do instalador
    'email_suporte'  => 'suporte@seudominio.com.br',

    // Endereço público do site, sem barra no final.
    'url_base' => 'https://seudominio.com.br',

    // --- Banco de dados (Hostinger: hPanel > Bancos de dados MySQL) ---
    'db_dsn'     => 'mysql:host=localhost;dbname=u000000000_gaveta;charset=utf8mb4',
    'db_usuario' => 'u000000000_gaveta',
    'db_senha'   => '',

    // --- Chaves do servidor (gere com: php app/bin/gerar-chaves.php) ---
    // Chave privada Ed25519 que assina as licenças. NUNCA compartilhe.
    'assinatura_chave_privada' => '',
    // Chave que criptografa as chaves de ativação guardadas no banco.
    'cripto_chave' => '',

    // --- Painel admin (/admin) ---
    // Gere o hash com: php -r "echo password_hash('SUA_SENHA', PASSWORD_DEFAULT);"
    'admin_senha_hash' => '',

    // --- E-mail ---
    'email_remetente' => 'nao-responda@seudominio.com.br',

    // --- InfinitePay (deixe vazio até configurar a parte paga) ---
    // App ou Conta Web > Configurações do Checkout > Habilitar checkout integrado.
    'ip_handle'   => '',  // sua InfiniteTag, sem o "$"
    'ip_api_key'  => '',  // opcional, recomendado: inchk_... (link de uso único e com validade)
    'ip_api_base' => 'https://api.checkout.infinitepay.io',
];
