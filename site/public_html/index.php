<?php
declare(strict_types=1);
require __DIR__ . '/../app/bootstrap.php';

$nome = e((string) cfg('produto_nome'));
$preco = e(preco_formatado());

/** Ícones de traço simples, 24x24. */
function icone(string $nome): string
{
    $caminhos = [
        'abas'    => '<rect x="3" y="7" width="18" height="13" rx="2"/><path d="M3 11h18M7 7V5a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2"/>',
        'busca'   => '<circle cx="11" cy="11" r="6"/><path d="m20 20-4.2-4.2"/>',
        'estrela' => '<path d="m12 4 2.4 4.9 5.4.8-3.9 3.8.9 5.4L12 16.4l-4.8 2.5.9-5.4-3.9-3.8 5.4-.8z"/>',
        'teclado' => '<rect x="3" y="6" width="18" height="12" rx="2"/><path d="M7 10h.01M11 10h.01M15 10h.01M7 14h10"/>',
        'raio'    => '<path d="M13 3 5 14h6l-1 7 8-11h-6z"/>',
        'cadeado' => '<rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>',
    ];
    return '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">'
        . $caminhos[$nome] . '</svg>';
}

cabecalho("$nome: gerenciador de arquivos para Windows, sem conta e sem nuvem");
?>

<section class="hero">
  <div class="container hero__grade">
    <div class="hero__texto">
      <span class="kicker">Para Windows 10 e 11</span>
      <h1>Seus arquivos no seu PC. Só isso.</h1>
      <p>O <?= $nome ?> é um gerenciador de arquivos com abas, favoritos e busca rápida. Não pede conta, não manda nada pra nuvem e não cobra mensalidade.</p>
      <div class="hero__acoes">
        <a class="botao botao--grande" href="loja.php">Comprar por <?= $preco ?></a>
        <a class="botao botao--grande botao--secundario" href="#recursos">Ver recursos</a>
      </div>
      <p class="hero__nota">Pagamento único, no Pix ou no cartão.</p>
    </div>

    <div class="janela" role="img" aria-label="Exemplo da janela do <?= $nome ?> mostrando a pasta Documentos">
      <div class="janela__barra">
        <span class="janela__aba">Documentos</span>
        <span class="janela__aba janela__aba--inativa">Downloads</span>
        <span class="janela__controles">— ▢ ✕</span>
      </div>
      <div class="janela__endereco">
        <span>←</span><span>→</span><span>↑</span>
        <span class="janela__caminho">C:\Users\Ana\Documentos</span>
      </div>
      <div class="janela__corpo">
        <div class="janela__lateral">
          <div class="janela__grupo">Favoritos</div>
          <div class="janela__item">Área de trabalho</div>
          <div class="janela__item janela__item--ativo">Documentos</div>
          <div class="janela__item">Downloads</div>
          <div class="janela__item">Fotos 2026</div>
          <div class="janela__grupo">Este computador</div>
          <div class="janela__item">Disco local (C:)</div>
          <div class="janela__item">Backup (D:)</div>
        </div>
        <div class="janela__lista">
          <div class="janela__linha janela__linha--cab"><span>Nome</span><span>Modificado</span><span>Tamanho</span></div>
          <div class="janela__linha"><span><i class="ico ico--pasta"></i>Contratos</span><span>18/12/2026</span><span></span></div>
          <div class="janela__linha"><span><i class="ico ico--pasta"></i>Notas fiscais</span><span>02/12/2026</span><span></span></div>
          <div class="janela__linha janela__linha--sel"><span><i class="ico ico--doc"></i>Orçamento.xlsx</span><span>21/12/2026</span><span>48 KB</span></div>
          <div class="janela__linha"><span><i class="ico ico--doc"></i>Currículo.pdf</span><span>15/11/2026</span><span>212 KB</span></div>
          <div class="janela__linha"><span><i class="ico ico--img"></i>Logo.png</span><span>09/10/2026</span><span>1,2 MB</span></div>
          <div class="janela__linha"><span><i class="ico ico--zip"></i>Backup-site.zip</span><span>30/09/2026</span><span>84 MB</span></div>
        </div>
      </div>
      <div class="janela__status">6 itens · 1 selecionado (48 KB)</div>
    </div>
  </div>
</section>

<section class="secao secao--alt" id="recursos">
  <div class="container">
    <div class="secao__titulo">
      <h2>O que você precisa no dia a dia</h2>
      <p>Sem painel de controle de nave espacial. As coisas que você usa toda hora, rápidas e no lugar certo.</p>
    </div>
    <div class="grade-3">
      <div class="cartao"><div class="cartao__icone"><?= icone('abas') ?></div><h3>Abas</h3><p>Várias pastas abertas na mesma janela. Ctrl+T abre uma nova, Ctrl+W fecha.</p></div>
      <div class="cartao"><div class="cartao__icone"><?= icone('estrela') ?></div><h3>Favoritos</h3><p>Fixe as pastas que você mais usa na barra lateral e chegue nelas com um clique.</p></div>
      <div class="cartao"><div class="cartao__icone"><?= icone('busca') ?></div><h3>Busca na pasta</h3><p>Comece a digitar e a lista filtra na hora. Dá pra buscar também nas subpastas.</p></div>
      <div class="cartao"><div class="cartao__icone"><?= icone('teclado') ?></div><h3>Atalhos de teclado</h3><p>Copiar, recortar, colar, renomear (F2), excluir pra lixeira, voltar e avançar: tudo no teclado.</p></div>
      <div class="cartao"><div class="cartao__icone"><?= icone('raio') ?></div><h3>Leve</h3><p>Programa nativo do Windows. Abre rápido e não fica pesando no seu computador.</p></div>
      <div class="cartao"><div class="cartao__icone"><?= icone('cadeado') ?></div><h3>Seguro na exclusão</h3><p>Excluir manda pra Lixeira do Windows e sempre pede confirmação. Nada some sem querer.</p></div>
    </div>
  </div>
</section>

<section class="secao">
  <div class="container dupla">
    <div>
      <span class="kicker">Privacidade</span>
      <h2>Sem conta. Sem nuvem. Sem assinatura.</h2>
      <p class="pequeno" style="font-size:1.1rem">O <?= $nome ?> trabalha só com os arquivos do seu computador. Ele não sabe quem você é e não precisa saber.</p>
    </div>
    <ul class="lista-check">
      <li>Nenhum cadastro, login ou senha.</li>
      <li>Seus arquivos e nomes de pastas nunca saem do seu PC.</li>
      <li>Funciona sem internet. Ele só se conecta para ativar a chave, uma vez, e quando você pede para procurar atualizações.</li>
      <li>Você paga uma vez e usa sem mensalidade.</li>
    </ul>
  </div>
</section>

<section class="secao secao--alt" id="licenca">
  <div class="container">
    <div class="secao__titulo">
      <h2>Como funciona a licença</h2>
      <p>Simples, e é bom saber a regra antes de comprar.</p>
    </div>
    <div class="passos">
      <div class="passo"><h3>Compre na loja</h3><p>Pague com Pix ou cartão (em até 12x) pela InfinitePay. A chave aparece na tela e chega no seu e-mail.</p></div>
      <div class="passo"><h3>Instale e cole a chave</h3><p>Baixe o instalador, abra o <?= $nome ?> e cole a chave. Precisa de internet só nesse momento.</p></div>
      <div class="passo"><h3>Pronto, é seu</h3><p>A partir daí o programa funciona offline nesse computador, sem prazo de validade.</p></div>
    </div>
    <div class="aviso" role="note">
      <svg class="aviso__icone" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 4 2.5 20h19z"/><path d="M12 10v4M12 17h.01"/></svg>
      <div>
        <strong>Uma chave, um computador.</strong>
        <p>A chave fica presa à instalação do Windows em que foi ativada. Se o Windows for reinstalado (formatado) ou você trocar de PC, a ativação é perdida e a chave não pode ser usada de novo nem transferida.</p>
      </div>
    </div>
  </div>
</section>

<section class="secao" id="preco">
  <div class="container">
    <div class="preco">
      <h2 style="font-size:1.5rem;margin:0"><?= $nome ?></h2>
      <div class="preco__valor"><?= $preco ?> <small>uma vez</small></div>
      <p class="pequeno">Licença para 1 computador</p>
      <ul class="lista-check">
        <li>Todos os recursos, sem versão limitada</li>
        <li>Atualizações da versão 1 inclusas</li>
        <li>Pix ou cartão pela InfinitePay</li>
      </ul>
      <a class="botao botao--grande" href="loja.php">Comprar agora</a>
    </div>
  </div>
</section>

<section class="secao secao--alt" id="perguntas">
  <div class="container perguntas">
    <h2>Perguntas frequentes</h2>
    <details><summary>Preciso criar conta?</summary><p>Não. Você informa só um e-mail na compra, para receber a chave. Dentro do programa não existe login.</p></details>
    <details><summary>E se eu formatar o computador?</summary><p>A ativação é perdida. A chave vale para a instalação do Windows em que foi ativada, e não funciona numa instalação nova. Leve isso em conta antes de comprar.</p></details>
    <details><summary>Posso usar em dois computadores?</summary><p>Cada computador precisa da sua própria chave.</p></details>
    <details><summary>Reinstalei só o <?= $nome ?>, e agora?</summary><p>Sem problema. Se o Windows é o mesmo, é só colar a mesma chave de novo que ela é aceita.</p></details>
    <details><summary>Funciona sem internet?</summary><p>Sim. A internet só é usada para ativar a chave (uma vez) e quando você pede para procurar atualizações.</p></details>
    <details><summary>O Windows mostrou um aviso ao abrir o instalador.</summary><p>Programas novos de desenvolvedores independentes às vezes mostram o aviso "O Windows protegeu o computador". Clique em "Mais informações" e depois em "Executar assim mesmo".</p></details>
    <details><summary>Posso pedir reembolso?</summary><p>Sim, em até 7 dias após a compra, como manda o Código de Defesa do Consumidor. A chave é cancelada quando o reembolso é feito. Fale com <a href="mailto:<?= e((string) cfg('email_suporte')) ?>"><?= e((string) cfg('email_suporte')) ?></a>.</p></details>
  </div>
</section>

<?php rodape(); ?>
