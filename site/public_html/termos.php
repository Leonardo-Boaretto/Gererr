<?php
declare(strict_types=1);
require __DIR__ . '/../app/bootstrap.php';

$nome = e((string) cfg('produto_nome'));
$suporte = e((string) cfg('email_suporte'));
cabecalho("Termos e privacidade | $nome");
?>
<section class="pagina">
  <div class="container texto-longo">
    <h1 style="font-size:2.4rem">Termos de uso e privacidade</h1>
    <p>Texto curto e direto. Se algo não ficar claro, escreva para <a href="mailto:<?= $suporte ?>"><?= $suporte ?></a>.</p>

    <h2>1. O que você compra</h2>
    <p>Uma licença de uso do <?= $nome ?> para <strong>um computador</strong>, com pagamento único. Ela inclui as atualizações da versão 1.</p>

    <h2>2. Regra da ativação</h2>
    <ul>
      <li>A chave é ativada uma única vez e fica presa à instalação do Windows em que foi ativada.</li>
      <li>Reinstalar só o <?= $nome ?> no mesmo Windows não tem problema: a mesma chave é aceita de novo.</li>
      <li>Se o Windows for reinstalado (formatado), ou se você trocar de computador, a ativação é perdida. A chave não funciona em outra instalação e não pode ser transferida.</li>
      <li>A ativação precisa de internet uma vez. Depois o programa funciona offline.</li>
    </ul>

    <h2>3. Reembolso</h2>
    <p>Você pode pedir reembolso em até 7 dias corridos depois da compra (art. 49 do Código de Defesa do Consumidor). Quando o reembolso ou um estorno acontece, a chave é cancelada.</p>

    <h2>4. Dados que guardamos</h2>
    <ul>
      <li><strong>E-mail</strong>: para mandar a chave e atender você no suporte.</li>
      <li><strong>Dados do pagamento</strong>: processados pelo Mercado Pago. Nós não vemos nem guardamos dados de cartão.</li>
      <li><strong>Identificador do computador</strong>: um código embaralhado (hash) gerado na ativação. Ele não revela seu nome, seus arquivos nem nada do que está no PC.</li>
    </ul>
    <p>O <?= $nome ?> não coleta dados de uso e não envia informações sobre seus arquivos. Você pode pedir a exclusão dos seus dados pelo e-mail de suporte, sabendo que, sem eles, não conseguimos reenviar sua chave.</p>

    <h2>5. Garantia</h2>
    <p>O programa é fornecido como está. Fazemos o possível para que ele funcione bem, mas mantenha backup dos seus arquivos importantes, como em qualquer programa.</p>
  </div>
</section>
<?php rodape(); ?>
