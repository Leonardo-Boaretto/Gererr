<?php
// Teste de ponta a ponta do site: php tests/rodar.php
// Sobe o site e um Mercado Pago falso com o servidor embutido do PHP, usando SQLite.
declare(strict_types=1);

$raiz = dirname(__DIR__);
$tmp = sys_get_temp_dir() . '/gaveta-teste-' . bin2hex(random_bytes(4));
mkdir($tmp);

$par = sodium_crypto_sign_keypair();
$publica = sodium_crypto_sign_publickey($par);
$segredoWebhook = 'segredo-de-teste';
$portaSite = 18080;
$portaMp = 18081;

$pdo = new PDO("sqlite:$tmp/banco.sqlite");
$pdo->exec(file_get_contents("$raiz/app/sql/sqlite.sql"));

$config = [
    'produto_nome' => 'Gaveta', 'produto_slogan' => 'teste', 'preco_centavos' => 2990,
    'versao_app' => '1.0.0', 'download_url' => '/download/Gaveta-Setup.exe', 'email_suporte' => 'suporte@exemplo.com',
    'url_base' => "http://127.0.0.1:$portaSite",
    'db_dsn' => "sqlite:$tmp/banco.sqlite", 'db_usuario' => '', 'db_senha' => '',
    'assinatura_chave_privada' => base64_encode(sodium_crypto_sign_secretkey($par)),
    'cripto_chave' => base64_encode(sodium_crypto_secretbox_keygen()),
    'admin_senha_hash' => password_hash('admin123', PASSWORD_DEFAULT),
    'email_remetente' => 'nao-responda@exemplo.com',
    'mp_access_token' => 'TEST-token', 'mp_webhook_secret' => $segredoWebhook,
    'mp_api_base' => "http://127.0.0.1:$portaMp",
];
file_put_contents("$tmp/config.php", '<?php return ' . var_export($config, true) . ';');
$dadosMp = "$tmp/pagamentos.json";

// sendmail falso: o mail() grava o e-mail num arquivo em vez de enviar.
file_put_contents("$tmp/sendmail.sh", "#!/bin/sh\ncat >> $tmp/emails.txt\n");
chmod("$tmp/sendmail.sh", 0755);

$env = ['GAVETA_CONFIG' => "$tmp/config.php", 'MOCK_MP_DADOS' => $dadosMp, 'PATH' => getenv('PATH')];
$ini = "-d sendmail_path=$tmp/sendmail.sh -d error_log=$tmp/erros.log -d log_errors=1";
$site = proc_open("exec php $ini -S 127.0.0.1:$portaSite -t $raiz/public_html", [1 => ['file', "$tmp/site.log", 'a'], 2 => ['file', "$tmp/site.log", 'a']], $p1, null, $env);
$mp = proc_open("exec php -S 127.0.0.1:$portaMp $raiz/tests/mock-mp.php", [1 => ['file', "$tmp/mp.log", 'a'], 2 => ['file', "$tmp/mp.log", 'a']], $p2, null, $env);
register_shutdown_function(function () use ($site, $mp) { proc_terminate($site); proc_terminate($mp); });
usleep(600_000);

$falhas = 0;
$total = 0;
function confere(bool $ok, string $descricao): void
{
    global $falhas, $total;
    $total++;
    if (!$ok) $falhas++;
    echo ($ok ? '  ok   ' : '  FALHA ') . $descricao . "\n";
}

function http(string $metodo, string $url, array $opcoes = []): array
{
    $c = curl_init($url);
    curl_setopt_array($c, [CURLOPT_CUSTOMREQUEST => $metodo, CURLOPT_RETURNTRANSFER => true, CURLOPT_HEADER => true, CURLOPT_FOLLOWLOCATION => false]);
    if (isset($opcoes['corpo'])) curl_setopt($c, CURLOPT_POSTFIELDS, $opcoes['corpo']);
    if (isset($opcoes['headers'])) curl_setopt($c, CURLOPT_HTTPHEADER, $opcoes['headers']);
    if (isset($opcoes['cookie'])) curl_setopt($c, CURLOPT_COOKIE, $opcoes['cookie']);
    $r = curl_exec($c);
    $tam = curl_getinfo($c, CURLINFO_HEADER_SIZE);
    $res = ['status' => curl_getinfo($c, CURLINFO_RESPONSE_CODE), 'headers' => substr($r, 0, $tam), 'corpo' => substr($r, $tam)];
    curl_close($c);
    $res['json'] = json_decode($res['corpo'], true);
    return $res;
}

function webhook(string $pagamentoId, string $segredo, ?string $assinaturaForcada = null): array
{
    global $portaSite;
    $ts = (string) (time() * 1000);
    $requestId = bin2hex(random_bytes(8));
    $v1 = $assinaturaForcada ?? hash_hmac('sha256', "id:$pagamentoId;request-id:$requestId;ts:$ts;", $segredo);
    return http('POST', "http://127.0.0.1:$portaSite/api/webhook.php?data.id=$pagamentoId&type=payment", [
        'corpo' => json_encode(['action' => 'payment.updated', 'type' => 'payment', 'data' => ['id' => $pagamentoId]]),
        'headers' => ['Content-Type: application/json', "x-signature: ts=$ts,v1=$v1", "x-request-id: $requestId"],
    ]);
}

function verificar_licenca(string $licenca, string $publica): ?array
{
    [$corpo, $assinatura] = array_pad(explode('.', $licenca), 2, '');
    $b = fn ($t) => base64_decode(strtr($t, '-_', '+/') . str_repeat('=', (4 - strlen($t) % 4) % 4));
    if (!sodium_crypto_sign_verify_detached($b($assinatura), $corpo, $publica)) return null;
    return json_decode($b($corpo), true);
}

$base = "http://127.0.0.1:$portaSite";

echo "Páginas\n";
foreach (['/', '/loja.php', '/termos.php', '/obrigado.php?pedido=x', '/admin/'] as $pagina) {
    $r = http('GET', $base . $pagina);
    confere($r['status'] === 200 && str_contains($r['corpo'], '</html>'), "GET $pagina responde 200");
}

echo "Checkout\n";
$r = http('POST', "$base/api/checkout.php", ['corpo' => 'email=ana@exemplo.com']);
confere($r['status'] === 303 && str_contains($r['headers'], 'erro='), 'sem aceitar a regra, volta pra loja com erro');
$r = http('POST', "$base/api/checkout.php", ['corpo' => 'email=ana@exemplo.com&aceite=sim']);
confere($r['status'] === 303 && str_contains($r['headers'], 'https://mp.exemplo/checkout'), 'redireciona para o Mercado Pago');
$pedido = $pdo->query('SELECT * FROM pedidos ORDER BY id DESC LIMIT 1')->fetch(PDO::FETCH_ASSOC);
confere($pedido['status'] === 'pendente' && $pedido['mp_preferencia_id'] === 'pref-123', 'pedido criado como pendente');
$preferencia = json_decode(file_get_contents("$dadosMp.preferencia"), true);
confere($preferencia['external_reference'] === $pedido['token'] && $preferencia['items'][0]['unit_price'] == 29.9, 'preferência leva o token e o preço');

$r = http('GET', "$base/api/pedido.php?token={$pedido['token']}");
confere($r['json']['status'] === 'pendente' && !isset($r['json']['chave']), 'pedido pendente não mostra chave');

echo "Webhook\n";
file_put_contents($dadosMp, json_encode([
    '111' => ['id' => 111, 'status' => 'approved', 'transaction_amount' => 29.9, 'currency_id' => 'BRL', 'external_reference' => $pedido['token']],
    '222' => ['id' => 222, 'status' => 'approved', 'transaction_amount' => 1.0, 'currency_id' => 'BRL', 'external_reference' => $pedido['token']],
]));
confere(webhook('111', $segredoWebhook, str_repeat('0', 64))['status'] === 401, 'assinatura falsa é recusada (401)');
confere(webhook('111', 'outro-segredo')['status'] === 401, 'segredo errado é recusado (401)');
confere(webhook('222', $segredoWebhook)['status'] === 200, 'pagamento com valor menor é aceito sem liberar');
$n = (int) $pdo->query('SELECT COUNT(*) FROM licencas')->fetchColumn();
confere($n === 0, 'valor menor não gera chave');
confere(webhook('111', $segredoWebhook)['status'] === 200, 'pagamento aprovado responde 200');
confere(webhook('111', $segredoWebhook)['status'] === 200, 'notificação repetida responde 200');
$n = (int) $pdo->query('SELECT COUNT(*) FROM licencas')->fetchColumn();
confere($n === 1, 'notificação repetida não gera segunda chave');
$emails = (string) @file_get_contents("$tmp/emails.txt");
confere(substr_count($emails, 'To: ana@exemplo.com') === 1, 'e-mail com a chave enviado uma vez');

$r = http('GET', "$base/api/pedido.php?token={$pedido['token']}");
$chave = $r['json']['chave'] ?? '';
confere($r['json']['status'] === 'pago' && preg_match('/^[0-9A-Z]{5}(-[0-9A-Z]{5}){3}$/', $chave) === 1, 'pedido pago mostra a chave');
confere(str_contains($emails, $chave), 'a chave do e-mail é a mesma da página');

echo "Ativação\n";
$pc1 = hash('sha256', 'pc-1');
$pc2 = hash('sha256', 'pc-2');
$ativar = fn ($c, $d) => http('POST', "$base/api/ativar.php", ['corpo' => json_encode(['chave' => $c, 'dispositivo' => $d]), 'headers' => ['Content-Type: application/json']]);

$r = $ativar('AAAAA-AAAAA-AAAAA-AAAAA', $pc1);
confere($r['status'] === 404, 'chave inexistente: 404');
$r = $ativar('curta', $pc1);
confere($r['status'] === 400, 'chave mal formatada: 400');
$r = $ativar(strtolower(str_replace('-', '', $chave)), $pc1);
confere($r['status'] === 200, 'ativa no PC 1 (aceita minúsculas e sem traço)');
$dados = verificar_licenca($r['json']['licenca'] ?? '', $publica);
confere($dados !== null && $dados['dispositivo'] === $pc1 && $dados['produto'] === 'gaveta', 'licença assinada e presa ao PC 1');
$adulterada = 'x' . ($r['json']['licenca'] ?? '');
confere(verificar_licenca($adulterada, $publica) === null, 'licença adulterada não passa na verificação');
confere($ativar($chave, $pc1)['status'] === 200, 'reativar no mesmo PC funciona');
$r = $ativar($chave, $pc2);
confere($r['status'] === 409 && str_contains($r['json']['erro'], 'outro computador'), 'outro PC é recusado (409)');

echo "Reembolso\n";
file_put_contents($dadosMp, json_encode([
    '111' => ['id' => 111, 'status' => 'refunded', 'transaction_amount' => 29.9, 'currency_id' => 'BRL', 'external_reference' => $pedido['token']],
]));
confere(webhook('111', $segredoWebhook)['status'] === 200, 'webhook de reembolso responde 200');
confere($ativar($chave, $pc1)['status'] === 403, 'chave reembolsada não ativa mais (403)');
$r = http('GET', "$base/api/pedido.php?token={$pedido['token']}");
confere($r['json']['status'] === 'reembolsado', 'pedido marcado como reembolsado');

echo "Admin\n";
$r = http('POST', "$base/admin/", ['corpo' => 'senha=errada']);
confere(str_contains($r['corpo'], 'Senha incorreta'), 'senha errada é recusada');
$r = http('POST', "$base/admin/", ['corpo' => 'senha=admin123']);
preg_match('/PHPSESSID=([^;]+)/', $r['headers'], $m);
$cookie = 'PHPSESSID=' . ($m[1] ?? '');
$r = http('GET', "$base/admin/", ['cookie' => $cookie]);
confere(str_contains($r['corpo'], 'Criar chave manualmente') && str_contains($r['corpo'], 'ana@exemplo.com'), 'painel lista as licenças');
preg_match('/name="csrf" value="([a-f0-9]+)"/', $r['corpo'], $m);
$csrf = $m[1] ?? '';
$r = http('POST', "$base/admin/", ['cookie' => $cookie, 'corpo' => 'acao=criar&email=teste@exemplo.com&observacao=teste&csrf=x']);
confere(str_contains($r['corpo'], 'Sessão expirada'), 'ação sem CSRF válido é recusada');
$r = http('POST', "$base/admin/", ['cookie' => $cookie, 'corpo' => "acao=criar&email=teste@exemplo.com&observacao=teste&csrf=$csrf"]);
confere(preg_match('/Chave criada para teste@exemplo.com: ([0-9A-Z-]{23})/', $r['corpo'], $m) === 1, 'cria chave manual');
confere($ativar($m[1] ?? '', $pc2)['status'] === 200, 'chave manual ativa normalmente');

$erros = trim((string) @file_get_contents("$tmp/erros.log"));
$avisosPhp = preg_match('/PHP (Warning|Notice|Deprecated|Fatal)/', $erros . (string) @file_get_contents("$tmp/site.log"));
confere($avisosPhp === 0, 'nenhum aviso ou erro do PHP nos logs');

echo "\n" . ($total - $falhas) . "/$total verificações passaram.\n";
if ($falhas) {
    echo "Logs em $tmp\n";
    exit(1);
}
exec('rm -rf ' . escapeshellarg($tmp));
