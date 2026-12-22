# Gaveta

Gerenciador de arquivos para Windows, 100% local, sem conta. Pagamento único, licença presa a um computador.

```
site/      landing page, loja, ativação e painel admin (PHP + MySQL, roda na Hostinger)
desktop/   o app (WinUI 3 + .NET 10)
```

"Gaveta" e o preço (R$ 29,90) são provisórios: mude em `site/app/config.php` e em `desktop/src/Gaveta.Core/Configuracao.cs`.

## Como a licença funciona

1. O cliente paga no Mercado Pago. O webhook confirma o pagamento direto na API e gera uma chave (`XXXXX-XXXXX-XXXXX-XXXXX`), mostrada na tela e enviada por e-mail.
2. No app, a chave é enviada junto com uma identificação do Windows (hash do `MachineGuid`).
3. Na primeira ativação a chave fica presa àquele computador. O site devolve uma licença assinada (Ed25519) que o app guarda e confere sem internet.
4. Formatar o Windows gera outro `MachineGuid`, e a licença deixa de valer. A mesma chave não ativa em outro PC (o site responde 409).
5. Reembolso ou estorno revoga a chave. No painel admin dá pra liberar uma chave à mão, se você quiser abrir uma exceção.

## Colocar o site no ar (Hostinger, plano compartilhado)

1. No hPanel, crie um banco MySQL e rode `site/app/sql/mysql.sql` no phpMyAdmin.
2. Envie o conteúdo de `site/public_html/` para o `public_html` do domínio.
3. Envie `site/app/` para **fora** do `public_html` (na pasta acima dele, ficando `~/app`). É lá que ficam as chaves.
4. Copie `app/config.example.php` para `app/config.php` e preencha banco, domínio e e-mail.
5. Gere as chaves de assinatura (pelo terminal SSH da Hostinger ou no seu PC com PHP 8.2+):
   ```bash
   php app/bin/gerar-chaves.php
   ```
   Cole `assinatura_chave_privada` e `cripto_chave` no `config.php`. Guarde uma cópia em lugar seguro: se perder a chave privada, as licenças já emitidas continuam valendo, mas você não consegue emitir novas compatíveis com o app já distribuído.
6. Senha do admin (`/admin`):
   ```bash
   php -r "echo password_hash('sua-senha-forte', PASSWORD_DEFAULT), PHP_EOL;"
   ```
   Cole o resultado em `admin_senha_hash`.

Enquanto o Mercado Pago não estiver configurado, a loja mostra "As vendas abrem em breve" e o resto do site funciona.

## Mercado Pago (depois)

1. Em mercadopago.com.br/developers, crie uma aplicação (Checkout Pro).
2. Copie o **Access Token de produção** para `mp_access_token`.
3. Em Webhooks, cadastre `https://seudominio.com.br/api/webhook.php`, marque o evento **Pagamentos** e copie a **assinatura secreta** para `mp_webhook_secret`.
4. Teste com as credenciais de teste antes de trocar pelas de produção.

## O app

### Antes de lançar uma versão

Em `desktop/src/Gaveta.Core/`:
- `Licenciamento/ChavePublica.cs`: cole a linha que o `gerar-chaves.php` imprimiu. **Enquanto ela não estiver lá, o app abre sem pedir ativação** (é o modo de desenvolvimento, com um aviso amarelo no topo).
- `Configuracao.cs`: troque `UrlSite` pelo seu domínio.

### Compilar (de graça, no GitHub)

WinUI só compila no Windows. O workflow `.github/workflows/build.yml` faz isso no GitHub Actions, que é gratuito para repositórios públicos e tem cota mensal grátis nos privados:

- todo push na `main` roda os testes do site e do app e gera o instalador como artefato;
- uma tag `v1.0.0` gera a versão 1.0.0 e falha se a chave pública ou a URL do site ainda forem as de exemplo.

Baixe o artefato `Gaveta-x.y.z` na aba Actions. Dentro dele:
- `Gaveta-win-Setup.exe`: renomeie para `Gaveta-Setup.exe` e envie para `public_html/download/`;
- todos os arquivos: envie para `public_html/atualizacoes/` (é dali que o botão "Procurar atualizações" baixa versões novas).

### Compilar no seu PC

Precisa do Windows 10/11 e do Visual Studio 2026 com a carga "Desenvolvimento de aplicativos do Windows" (a Community é grátis). Abra `desktop/Gaveta.slnx` ou rode:

```bash
dotnet test --project desktop/tests/Gaveta.Core.Tests
```

### Sem assinatura digital

O instalador não é assinado, então o Windows mostra "O Windows protegeu o computador" nos primeiros downloads (o cliente clica em "Mais informações" e depois em "Executar assim mesmo"). O site já explica isso nas perguntas frequentes. Dá pra assinar depois, quando as vendas pagarem um certificado.

## Testes

```bash
php site/tests/rodar.php
```
```bash
dotnet test --project desktop/tests/Gaveta.Core.Tests
```

O teste do site sobe um Mercado Pago falso e passa pela compra inteira: checkout, webhook com assinatura, geração da chave, ativação, troca de PC e reembolso. O do app inclui uma licença assinada pelo PHP de verdade, conferida pelo C#.
