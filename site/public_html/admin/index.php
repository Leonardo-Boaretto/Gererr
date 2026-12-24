<?php
// Painel do dono: criar chaves manualmente, cancelar e liberar ativação em caso extremo.
declare(strict_types=1);
require __DIR__ . '/../../app/bootstrap.php';

session_set_cookie_params(['httponly' => true, 'samesite' => 'Strict', 'secure' => !empty($_SERVER['HTTPS'])]);
session_start();
header('X-Robots-Tag: noindex');

$hashSenha = (string) cfg('admin_senha_hash');
$mensagem = null;
$erro = null;

if (isset($_POST['sair'])) {
    session_destroy();
    header('Location: ./', true, 303);
    exit;
}

if (empty($_SESSION['admin'])) {
    if ($_SERVER['REQUEST_METHOD'] === 'POST' && isset($_POST['senha'])) {
        sleep(1); // atrasa tentativas de adivinhar a senha
        if ($hashSenha !== '' && password_verify((string) $_POST['senha'], $hashSenha)) {
            session_regenerate_id(true);
            $_SESSION['admin'] = true;
            $_SESSION['csrf'] = bin2hex(random_bytes(16));
            header('Location: ./', true, 303);
            exit;
        }
        $erro = 'Senha incorreta.';
    }
    tela_login($hashSenha === '' ? 'Defina admin_senha_hash no config.php para usar o painel.' : $erro);
    exit;
}

if ($_SERVER['REQUEST_METHOD'] === 'POST') {
    if (!hash_equals((string) $_SESSION['csrf'], (string) ($_POST['csrf'] ?? ''))) {
        $erro = 'Sessão expirada. Tente de novo.';
    } else {
        try {
            $acao = (string) ($_POST['acao'] ?? '');
            $id = (int) ($_POST['id'] ?? 0);
            if ($acao === 'criar') {
                $email = trim((string) ($_POST['email'] ?? ''));
                if (!filter_var($email, FILTER_VALIDATE_EMAIL)) {
                    throw new InvalidArgumentException('E-mail inválido.');
                }
                $chave = Licenca::criar($email, null, trim((string) ($_POST['observacao'] ?? '')));
                $mensagem = "Chave criada para $email: $chave";
            } elseif ($acao === 'revogar') {
                Banco::executar("UPDATE licencas SET status = 'revogada' WHERE id = ?", [$id]);
                $mensagem = "Licença #$id cancelada.";
            } elseif ($acao === 'reembolsar') {
                $linha = Banco::linha('SELECT pedido_id FROM licencas WHERE id = ?', [$id]);
                if (!$linha || !$linha['pedido_id']) {
                    throw new InvalidArgumentException('Essa chave não veio de uma compra.');
                }
                Pedidos::marcarReembolsado((int) $linha['pedido_id']);
                $mensagem = "Pedido #{$linha['pedido_id']} marcado como reembolsado e chave #$id cancelada.";
            } elseif ($acao === 'reativar') {
                Banco::executar("UPDATE licencas SET status = 'ativa' WHERE id = ?", [$id]);
                $mensagem = "Licença #$id ativa de novo.";
            } elseif ($acao === 'liberar') {
                Banco::executar('UPDATE licencas SET dispositivo_hash = NULL, ativada_em = NULL WHERE id = ?', [$id]);
                $mensagem = "Licença #$id liberada: pode ser ativada em outro computador uma vez.";
            } elseif ($acao === 'ver') {
                $linha = Banco::linha('SELECT chave_cripto FROM licencas WHERE id = ?', [$id]);
                $mensagem = "Chave da licença #$id: " . ($linha ? Chave::descriptografar((string) $linha['chave_cripto']) : '?');
            }
        } catch (Throwable $e) {
            $erro = $e instanceof InvalidArgumentException ? $e->getMessage() : 'Erro: ' . $e->getMessage();
        }
    }
}

$busca = trim((string) ($_GET['q'] ?? ''));
if ($busca !== '') {
    $porChave = Chave::normalizar($busca);
    $licencas = Banco::linhas(
        'SELECT * FROM licencas WHERE email LIKE ? OR chave_hash = ? ORDER BY id DESC LIMIT 100',
        ['%' . $busca . '%', $porChave ? Chave::hash($porChave) : '']
    );
} else {
    $licencas = Banco::linhas('SELECT * FROM licencas ORDER BY id DESC LIMIT 50');
}
$totais = Banco::linha("SELECT
    (SELECT COUNT(*) FROM pedidos WHERE status = 'pago') AS pagos,
    (SELECT COALESCE(SUM(valor_centavos), 0) FROM pedidos WHERE status = 'pago') AS receita,
    (SELECT COUNT(*) FROM licencas WHERE dispositivo_hash IS NOT NULL) AS ativadas");

function tela_login(?string $erro): void
{
    ?>
<!DOCTYPE html><html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Admin</title><meta name="color-scheme" content="light dark"><link rel="stylesheet" href="../assets/estilo.css?v=1"></head>
<body><section class="pagina"><div class="container" style="max-width:420px"><div class="painel">
<h1 style="font-size:1.6rem">Painel</h1>
<?php if ($erro): ?><div class="alerta alerta--erro" role="alert"><?= e($erro) ?></div><?php endif; ?>
<form method="post"><label class="rotulo" for="senha">Senha</label>
<input class="campo" id="senha" name="senha" type="password" required autofocus autocomplete="current-password">
<button class="botao" type="submit" style="width:100%">Entrar</button></form>
</div></div></section></body></html>
<?php
}

function botao_acao(string $acao, int $id, string $texto, string $confirmar = ''): string
{
    $onsubmit = $confirmar ? ' onsubmit="return confirm(' . e(json_encode($confirmar)) . ')"' : '';
    return '<form method="post" style="display:inline"' . $onsubmit . '>'
        . '<input type="hidden" name="csrf" value="' . e($_SESSION['csrf']) . '">'
        . '<input type="hidden" name="acao" value="' . $acao . '"><input type="hidden" name="id" value="' . $id . '">'
        . '<button class="botao botao--secundario botao--pequeno" type="submit">' . e($texto) . '</button></form> ';
}
?>
<!DOCTYPE html>
<html lang="pt-BR">
<head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Admin | <?= e((string) cfg('produto_nome')) ?></title>
<meta name="color-scheme" content="light dark">
<link rel="stylesheet" href="../assets/estilo.css?v=1">
<style>
  table { width: 100%; border-collapse: collapse; font-size: .95rem; }
  th, td { text-align: left; padding: .6rem .5rem; border-bottom: 1px solid var(--borda); vertical-align: top; }
  th { color: var(--texto-suave); font-weight: 600; }
  .selo { display: inline-block; padding: .1rem .6rem; border-radius: 99px; font-size: .85rem; font-weight: 600; }
  .selo--ok { background: var(--ok-fundo); color: var(--ok-texto); }
  .selo--erro { background: var(--erro-fundo); color: var(--erro-texto); }
  .selo--neutro { background: var(--fundo-alt); color: var(--texto-suave); border: 1px solid var(--borda); }
  .numeros { display: flex; gap: 1rem; flex-wrap: wrap; margin-bottom: 2rem; }
  .numeros .painel { flex: 1; min-width: 180px; padding: 1.2rem; box-shadow: none; }
  .numeros strong { display: block; font-size: 1.8rem; }
</style>
</head>
<body>
<section class="pagina" style="padding-top:2rem">
  <div class="container">
    <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:1.5rem">
      <h1 style="font-size:1.8rem;margin:0">Painel</h1>
      <form method="post"><button class="botao botao--secundario botao--pequeno" name="sair" value="1">Sair</button></form>
    </div>

    <?php if ($mensagem): ?><div class="alerta alerta--ok" role="status"><?= e($mensagem) ?></div><?php endif; ?>
    <?php if ($erro): ?><div class="alerta alerta--erro" role="alert"><?= e($erro) ?></div><?php endif; ?>
    <?php if (!pagamento_configurado()): ?><div class="alerta alerta--info">InfinitePay ainda não configurada: a loja mostra "vendas em breve". Chaves criadas aqui funcionam normalmente.</div><?php endif; ?>

    <div class="numeros">
      <div class="painel"><span class="pequeno">Vendas pagas</span><strong><?= (int) $totais['pagos'] ?></strong></div>
      <div class="painel"><span class="pequeno">Receita bruta</span><strong><?= e(preco_formatado((int) $totais['receita'])) ?></strong></div>
      <div class="painel"><span class="pequeno">Chaves ativadas</span><strong><?= (int) $totais['ativadas'] ?></strong></div>
    </div>

    <div class="painel" style="margin-bottom:2rem;box-shadow:none">
      <h2 style="font-size:1.2rem">Criar chave manualmente</h2>
      <form method="post" style="display:flex;gap:.8rem;flex-wrap:wrap;align-items:flex-end">
        <input type="hidden" name="csrf" value="<?= e($_SESSION['csrf']) ?>"><input type="hidden" name="acao" value="criar">
        <div style="flex:1;min-width:220px"><label class="rotulo" for="email">E-mail</label><input class="campo" id="email" name="email" type="email" required style="margin:0"></div>
        <div style="flex:1;min-width:220px"><label class="rotulo" for="obs">Observação</label><input class="campo" id="obs" name="observacao" maxlength="255" placeholder="teste, cortesia..." style="margin:0"></div>
        <button class="botao" type="submit">Criar chave</button>
      </form>
    </div>

    <form method="get" style="display:flex;gap:.8rem;margin-bottom:1rem">
      <input class="campo" name="q" value="<?= e($busca) ?>" placeholder="Buscar por e-mail ou chave" style="margin:0">
      <button class="botao botao--secundario" type="submit">Buscar</button>
    </form>

    <div style="overflow-x:auto">
    <table>
      <thead><tr><th>#</th><th>E-mail</th><th>Situação</th><th>Ativação</th><th>Origem</th><th>Ações</th></tr></thead>
      <tbody>
      <?php if (!$licencas): ?>
        <tr><td colspan="6" class="pequeno">Nenhuma licença<?= $busca ? ' para essa busca' : ' ainda' ?>.</td></tr>
      <?php endif; ?>
      <?php foreach ($licencas as $l): $id = (int) $l['id']; ?>
        <tr>
          <td><?= $id ?></td>
          <td><?= e($l['email']) ?><?php if ($l['observacao']): ?><br><span class="pequeno"><?= e($l['observacao']) ?></span><?php endif; ?></td>
          <td><?= $l['status'] === 'ativa' ? '<span class="selo selo--ok">Ativa</span>' : '<span class="selo selo--erro">Cancelada</span>' ?></td>
          <td><?= $l['dispositivo_hash'] ? '<span class="selo selo--neutro">Ativada</span><br><span class="pequeno">' . e(substr((string) $l['ativada_em'], 0, 16)) . ' UTC</span>' : '<span class="selo selo--neutro">Não usada</span>' ?></td>
          <td class="pequeno"><?= $l['pedido_id'] ? 'Pedido #' . (int) $l['pedido_id'] : 'Manual' ?></td>
          <td>
            <?= botao_acao('ver', $id, 'Ver chave') ?>
            <?= $l['status'] === 'ativa'
                ? botao_acao('revogar', $id, 'Cancelar', 'Cancelar esta chave? O app não vai mais aceitar ela em novas ativações.')
                : botao_acao('reativar', $id, 'Reativar') ?>
            <?= $l['pedido_id'] && $l['status'] === 'ativa' ? botao_acao('reembolsar', $id, 'Reembolsei', 'Você já devolveu o dinheiro pelo app da InfinitePay? Isso cancela a chave e marca o pedido como reembolsado.') : '' ?>
            <?= $l['dispositivo_hash'] ? botao_acao('liberar', $id, 'Liberar PC', 'Liberar esta chave para ser ativada em outro computador? Use só em casos excepcionais.') : '' ?>
          </td>
        </tr>
      <?php endforeach; ?>
      </tbody>
    </table>
    </div>
  </div>
</section>
</body>
</html>
