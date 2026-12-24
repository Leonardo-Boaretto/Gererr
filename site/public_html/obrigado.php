<?php
declare(strict_types=1);
require __DIR__ . '/../app/bootstrap.php';

$nome = e((string) cfg('produto_nome'));
// A InfinitePay devolve o cliente com order_nsu, transaction_nsu e slug na URL.
$token = (string) ($_GET['pedido'] ?? $_GET['order_nsu'] ?? '');
if (isset($_GET['transaction_nsu'], $_GET['slug'])) {
    try {
        // Confirma já, sem esperar o webhook. Se falhar, a página continua consultando.
        Pedidos::confirmarPagamento($token, (string) $_GET['transaction_nsu'], (string) $_GET['slug']);
    } catch (Throwable $erro) {
        registrar_erro('obrigado: ' . $erro->getMessage());
    }
}
$pedido = Pedidos::porToken($token);

cabecalho("Seu pedido | $nome");
?>
<section class="pagina">
  <div class="container" style="max-width:720px">
  <?php if ($pedido === null): ?>
    <h1 style="font-size:2rem">Pedido não encontrado</h1>
    <p class="pequeno">Confira o link ou procure o e-mail com a sua chave. Se precisar, fale com <a href="mailto:<?= e((string) cfg('email_suporte')) ?>"><?= e((string) cfg('email_suporte')) ?></a>.</p>
  <?php else: ?>
    <div class="painel" id="pedido" data-token="<?= e($token) ?>">
      <div id="estado-pendente">
        <h1 style="font-size:2rem">Aguardando o pagamento</h1>
        <p><span class="carregando" aria-hidden="true"></span>Assim que a InfinitePay confirmar, sua chave aparece aqui. No Pix isso leva alguns segundos.</p>
        <p class="pequeno">Pode fechar esta página: a chave também vai para <strong><?= e((string) $pedido['email']) ?></strong>.</p>
      </div>

      <div id="estado-pago" hidden>
        <span class="kicker">Pagamento aprovado</span>
        <h1 style="font-size:2rem">Obrigado! Aqui está sua chave</h1>
        <div class="chave-caixa">
          <code id="chave">-----</code>
          <button class="botao botao--secundario botao--pequeno" type="button" id="copiar">Copiar</button>
        </div>
        <p class="pequeno">Também mandamos para <strong><?= e((string) $pedido['email']) ?></strong>. Guarde esse e-mail.</p>
        <h2 style="font-size:1.3rem;margin-top:2rem">Como ativar</h2>
        <ol class="pequeno" style="font-size:1rem">
          <li>Baixe e instale o <?= $nome ?>.</li>
          <li>Abra o programa e cole a chave.</li>
          <li>Clique em <strong>Ativar</strong>. Precisa de internet só nessa hora.</li>
        </ol>
        <div class="aviso" style="margin:1.5rem 0">
          <div><strong>Ative no computador certo.</strong><p>A chave fica presa ao primeiro computador em que for ativada e não pode ser transferida.</p></div>
        </div>
        <a class="botao botao--grande" href="<?= e((string) cfg('download_url')) ?>">Baixar o <?= $nome ?></a>
      </div>

      <div id="estado-cancelado" hidden>
        <h1 style="font-size:2rem">Pedido cancelado</h1>
        <p class="pequeno">Este pedido foi reembolsado, e a chave foi cancelada.</p>
      </div>

      <div id="estado-erro" class="alerta alerta--erro" role="alert" hidden>Não conseguimos consultar o pedido agora. Vamos tentar de novo em instantes.</div>
    </div>
  <?php endif; ?>
  </div>
</section>
<script src="assets/obrigado.js?v=1" defer></script>
<?php rodape(); ?>
