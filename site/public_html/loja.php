<?php
declare(strict_types=1);
require __DIR__ . '/../app/bootstrap.php';

$nome = e((string) cfg('produto_nome'));
$aberta = pagamento_configurado();
$erro = (string) ($_GET['erro'] ?? '');

cabecalho("Loja | $nome");
?>
<section class="pagina">
  <div class="container loja">
    <div>
      <span class="kicker">Loja</span>
      <h1 style="font-size:clamp(2rem,4vw,2.8rem)">Comprar o <?= $nome ?></h1>
      <p class="pequeno" style="font-size:1.15rem">Você paga uma vez e recebe uma chave de ativação para um computador. A chave aparece na tela assim que o pagamento é aprovado e também chega no seu e-mail.</p>

      <div class="painel" style="margin-top:2rem;box-shadow:none">
        <div class="resumo-linha"><span><?= $nome ?>, licença para 1 PC</span><span><?= e(preco_formatado()) ?></span></div>
        <div class="resumo-linha"><span>Mensalidade</span><span>Nenhuma</span></div>
        <div class="resumo-linha"><span>Total</span><span><?= e(preco_formatado()) ?></span></div>
      </div>
    </div>

    <div class="painel">
      <?php if ($erro !== ''): ?>
        <div class="alerta alerta--erro" role="alert"><?= e($erro) ?></div>
      <?php endif; ?>
      <?php if (!$aberta): ?>
        <div class="alerta alerta--info" role="status"><strong>As vendas abrem em breve.</strong> Estamos terminando de configurar o pagamento.</div>
      <?php endif; ?>

      <form method="post" action="api/checkout.php">
        <label class="rotulo" for="email">Seu e-mail</label>
        <input class="campo" id="email" name="email" type="email" required autocomplete="email" placeholder="voce@exemplo.com" <?= $aberta ? '' : 'disabled' ?>>
        <span class="ajuda">A chave vai para este e-mail. Não criamos conta nem mandamos propaganda.</span>

        <input class="isca" type="text" name="site" tabindex="-1" autocomplete="off" aria-hidden="true">

        <label class="marcar">
          <input type="checkbox" name="aceite" value="sim" required <?= $aberta ? '' : 'disabled' ?>>
          <span>Entendi que a chave ativa <strong>um único computador</strong> e que, se o Windows for reinstalado, a ativação é perdida e a chave não pode ser transferida. <a href="termos.php" target="_blank">Ler os termos</a></span>
        </label>

        <button class="botao botao--grande" type="submit" style="width:100%" <?= $aberta ? '' : 'disabled' ?>>Ir para o pagamento</button>
        <p class="pequeno" style="margin:1rem 0 0;text-align:center">Você vai para a página de pagamento da InfinitePay e pode pagar com Pix ou cartão.</p>
      </form>
    </div>
  </div>
</section>
<?php rodape(); ?>
