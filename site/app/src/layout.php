<?php
declare(strict_types=1);

function cabecalho(string $titulo, string $descricao = ''): void
{
    $nome = e((string) cfg('produto_nome'));
    $descricao = $descricao ?: (string) cfg('produto_slogan');
    ?>
<!DOCTYPE html>
<html lang="pt-BR">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title><?= e($titulo) ?></title>
<meta name="description" content="<?= e($descricao) ?>">
<meta name="color-scheme" content="light dark">
<link rel="icon" href="assets/icone.svg" type="image/svg+xml">
<link rel="stylesheet" href="assets/estilo.css?v=1">
</head>
<body>
<header class="topo">
  <div class="container topo__linha">
    <a class="marca" href="./"><img src="assets/icone.svg" alt="" width="28" height="28"><?= $nome ?></a>
    <nav class="menu" aria-label="Principal">
      <a href="./#recursos">Recursos</a>
      <a href="./#licenca">Licença</a>
      <a href="./#perguntas">Perguntas</a>
      <a class="botao botao--pequeno" href="loja.php">Comprar</a>
    </nav>
  </div>
</header>
<main>
<?php
}

function rodape(): void
{
    $nome = e((string) cfg('produto_nome'));
    ?>
</main>
<footer class="rodape">
  <div class="container rodape__linha">
    <span>© <?= date('Y') ?> <?= $nome ?>. Feito para Windows 10 e 11.</span>
    <nav aria-label="Rodapé">
      <a href="termos.php">Termos e privacidade</a>
      <a href="mailto:<?= e((string) cfg('email_suporte')) ?>">Suporte</a>
    </nav>
  </div>
</footer>
</body>
</html>
<?php
}
