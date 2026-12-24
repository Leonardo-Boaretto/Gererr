<?php
// Teste de ponta a ponta do site: php tests/rodar.php
// Sobe o site e uma InfinitePay falsa com o servidor embutido do PHP, usando SQLite.
declare(strict_types=1);

$raiz = dirname(__DIR__);
$tmp = sys_get_temp_dir() . '/gaveta-teste-' . bin2hex(random_bytes(4));
mkdir($tmp);

$par = sodium_crypto_sign_keypair();
$publica = sodium_crypto_sign_publickey($par);
$portaSite = 18080;
$portaIp = 18081;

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
    'ip_handle' => 'loja-teste', 'ip_api_key' => 'inchk_teste',
    'ip_api_base' => "http://127.0.0.1:$portaIp",
];
file_put_contents("$tmp/config.php", '<?php return ' . var_export($config, true) . ';');
$dadosIp = "$tmp/pagamentos.json";

// sendmail falso: o mail() grava o e-mail num arquivo em vez de enviar.
file_put_contents("$tmp/sendmail.sh", "#!/bin/sh\ncat >> $tmp/emails.txt\n");
chmod("$tmp/sendmail.sh", 0755);

$env = ['GAVETA_CONFIG' => "$tmp/config.php", 'MOCK_IP_DADOS' => $dadosIp, 'PATH' => getenv('PATH')];
$ini = "-d sendmail_path=$tmp/sendmail.sh -d error_log=$tmp/erros.log -d log_errors=1";
$site = proc_open("exec php $ini -S 127.0.0.1:$portaSite -t $raiz/public_html", [1 => ['file', "$tmp/site.log", 'a'], 2 => ['file', "$tmp/site.log", 'a']], $p1, null, $env);
$ip = proc_open("exec php -S 127.0.0.1:$portaIp $raiz/tests/mock-infinitepay.php", [1 => ['file', "$tmp/ip.log", 'a'], 2 => ['file', "$tmp/ip.log", 'a']], $p2, null, $env);
register_shutdown_function(function () use ($site, $ip) { proc_terminate($site); proc_terminate($ip); });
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

function webhook(string $corpo): array
{
    global $portaSite;
    return http('POST', "http://127.0.0.1:$portaSite/api/webhook.php", ['corpo' => $corpo, 'headers' => ['Content-Type: application/json']]);
}

function aviso(string $token, string $transacao, string $slug): string
{
    return json_encode(['invoice_slug' => $slug, 'amount' => 2990, 'paid_amount' => 2990, 'installments' => 1, 'capture_method' => 'pix',
        'transaction_nsu' => $transacao, 'order_nsu' => $token, 'receipt_url' => 'https://comprovante.exemplo/1', 'items' => []]);
}

function licencas(): int
{
    global $pdo;
    return (int) $pdo->query('SELECT COUNT(*) FROM licencas')->fetchColumn();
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
confere($r['status'] === 303 && str_contains($r['headers'], 'Location: https://checkout.infinitepay.io/loja-teste/'), 'redireciona para o checkout da InfinitePay');
$pedido = $pdo->query('SELECT * FROM pedidos ORDER BY id DESC LIMIT 1')->fetch(PDO::FETCH_ASSOC);
confere($pedido['status'] === 'pendente' && str_starts_with((string) $pedido['ip_link_url'], 'https://checkout.infinitepay.io/'), 'pedido pendente com a URL do link guardada');
$links = array_map(fn ($l) => json_decode($l, true), array_filter(explode("\n", (string) file_get_contents("$dadosIp.links"))));
$link = end($links);
confere($link['order_nsu'] === $pedido['token'] && $link['items'][0]['price'] === 2990 && $link['customer']['email'] === 'ana@exemplo.com', 'link leva o pedido, o preço em centavos e o e-mail');
confere($link['redirect_url'] === "$base/obrigado.php" && $link['webhook']['url'] === "$base/api/webhook.php", 'link leva a volta e o webhook');
confere($link['options']['single_payment'] === true && strtotime($link['options']['valid_until']) > time(), 'link de uso único e com validade');

$r = http('GET', "$base/api/pedido.php?token={$pedido['token']}");
confere($r['json']['status'] === 'pendente' && !isset($r['json']['chave']), 'pedido pendente não mostra chave');

echo "Webhook\n";
file_put_contents($dadosIp, json_encode([
    't-ok|s-ok'       => ['order_nsu' => $pedido['token'], 'amount' => 2990],
    't-baixo|s-baixo' => ['order_nsu' => $pedido['token'], 'amount' => 100],
]));
confere(webhook('isso não é json')['status'] === 400, 'corpo inválido: 400');
confere(webhook(aviso(str_repeat('a', 32), 't-ok', 's-ok'))['status'] === 200 && licencas() === 0, 'pedido desconhecido é ignorado (200)');
confere(webhook(aviso($pedido['token'], 't-falso', 's-falso'))['status'] === 200 && licencas() === 0, 'aviso forjado não libera chave (a InfinitePay não confirma)');
confere(webhook(aviso($pedido['token'], 't-baixo', 's-baixo'))['status'] === 200 && licencas() === 0, 'pagamento com valor menor não libera chave');
confere(webhook(aviso($pedido['token'], 't-erro', 's-erro'))['status'] === 503, 'InfinitePay fora do ar: 503 para ela reenviar');
confere(webhook(aviso($pedido['token'], 't-ok', 's-ok'))['status'] === 200, 'pagamento confirmado responde 200');
$consultas = strlen((string) file_get_contents("$dadosIp.consultas"));
confere(webhook(aviso($pedido['token'], 't-ok', 's-ok'))['status'] === 200 && licencas() === 1, 'aviso repetido não gera segunda chave');
confere(strlen((string) file_get_contents("$dadosIp.consultas")) === $consultas, 'pedido já pago nem consulta a InfinitePay de novo');
$emails = (string) @file_get_contents("$tmp/emails.txt");
confere(substr_count($emails, 'To: ana@exemplo.com') === 1, 'e-mail com a chave enviado uma vez');

$r = http('GET', "$base/api/pedido.php?token={$pedido['token']}");
$chave = $r['json']['chave'] ?? '';
confere($r['json']['status'] === 'pago' && preg_match('/^[0-9A-Z]{5}(-[0-9A-Z]{5}){3}$/', $chave) === 1, 'pedido pago mostra a chave');
confere(str_contains($emails, $chave), 'a chave do e-mail é a mesma da página');

echo "Volta do checkout\n";
http('POST', "$base/api/checkout.php", ['corpo' => 'email=bia@exemplo.com&aceite=sim']);
$pedido2 = $pdo->query('SELECT * FROM pedidos ORDER BY id DESC LIMIT 1')->fetch(PDO::FETCH_ASSOC);
file_put_contents($dadosIp, json_encode(['t-bia|s-bia' => ['order_nsu' => $pedido2['token'], 'amount' => 2990]]));
$r = http('GET', "$base/obrigado.php?order_nsu={$pedido2['token']}&transaction_nsu=t-falso&slug=s-falso&capture_method=pix");
confere($r['status'] === 200 && licencas() === 1, 'volta com dados falsos não libera chave');
$r = http('GET', "$base/obrigado.php?receipt_url=x&order_nsu={$pedido2['token']}&slug=s-bia&capture_method=pix&transaction_nsu=t-bia");
confere($r['status'] === 200 && str_contains($r['corpo'], "data-token=\"{$pedido2['token']}\"") && licencas() === 2, 'volta do checkout confirma na hora, sem esperar o webhook');
$r = http('GET', "$base/api/pedido.php?token={$pedido2['token']}");
confere($r['json']['status'] === 'pago' && isset($r['json']['chave']), 'a chave já aparece na página de obrigado');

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

echo "Reembolso (marcado no admin)\n";
$idLicenca = (int) $pdo->query("SELECT id FROM licencas WHERE pedido_id = {$pedido['id']}")->fetchColumn();
$r = http('POST', "$base/admin/", ['cookie' => $cookie, 'corpo' => "acao=reembolsar&id=$idLicenca&csrf=$csrf"]);
confere(str_contains($r['corpo'], 'marcado como reembolsado'), 'admin marca o pedido como reembolsado');
confere($ativar($chave, $pc1)['status'] === 403, 'chave reembolsada não ativa mais (403)');
$r = http('GET', "$base/api/pedido.php?token={$pedido['token']}");
confere($r['json']['status'] === 'reembolsado', 'pedido aparece como reembolsado');

$erros = trim((string) @file_get_contents("$tmp/erros.log"));
$avisosPhp = preg_match('/PHP (Warning|Notice|Deprecated|Fatal)/', $erros . (string) @file_get_contents("$tmp/site.log"));
confere($avisosPhp === 0, 'nenhum aviso ou erro do PHP nos logs');

echo "\n" . ($total - $falhas) . "/$total verificações passaram.\n";
if ($falhas) {
    echo "Logs em $tmp\n";
    exit(1);
}
exec('rm -rf ' . escapeshellarg($tmp));
