<?php
// Recebe o formulário da loja, cria o pedido e manda o cliente para o checkout da InfinitePay.
declare(strict_types=1);
require __DIR__ . '/../../app/bootstrap.php';

function voltar_para_loja(string $erro): never
{
    header('Location: ../loja.php?erro=' . rawurlencode($erro), true, 303);
    exit;
}

if ($_SERVER['REQUEST_METHOD'] !== 'POST') {
    header('Location: ../loja.php', true, 303);
    exit;
}
if (!pagamento_configurado()) {
    voltar_para_loja('As vendas abrem em breve.');
}
if (($_POST['site'] ?? '') !== '') { // campo-isca para robôs
    voltar_para_loja('Não foi possível continuar.');
}

$email = trim((string) ($_POST['email'] ?? ''));
if (!filter_var($email, FILTER_VALIDATE_EMAIL) || strlen($email) > 255) {
    voltar_para_loja('Digite um e-mail válido. É para ele que vamos mandar a chave.');
}
if (($_POST['aceite'] ?? '') !== 'sim') {
    voltar_para_loja('Para comprar, confirme que leu a regra da licença.');
}

try {
    $pedido = Pedidos::criar($email);
    $link = InfinitePay::criarLink($pedido);
    // Guarda a URL antes de qualquer outra coisa: a API não deixa consultar o link depois.
    Banco::executar('UPDATE pedidos SET ip_link_url = ? WHERE id = ?', [$link, $pedido['id']]);
} catch (Throwable $erro) {
    registrar_erro('checkout: ' . $erro->getMessage());
    voltar_para_loja('Não conseguimos abrir o pagamento agora. Tente de novo em alguns minutos.');
}

header('Location: ' . $link, true, 303);
