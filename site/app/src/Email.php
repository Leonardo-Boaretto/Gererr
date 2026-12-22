<?php
declare(strict_types=1);

final class Email
{
    public static function enviarChave(string $para, string $chave): bool
    {
        $nome = (string) cfg('produto_nome');
        $assunto = "Sua chave de ativação do $nome";
        $site = rtrim(url(''), '/');
        $corpo = <<<TXT
        Oi! Obrigado pela compra.

        Sua chave de ativação:

            $chave

        Como ativar:
        1. Baixe o $nome em $site
        2. Abra o programa, cole a chave e clique em Ativar.

        Importante: a chave ativa um único computador. Se o Windows for
        reinstalado (formatado), a ativação é perdida e a chave não funciona
        em outra instalação.

        Guarde este e-mail.
        TXT;

        $headers = [
            'From: ' . $nome . ' <' . cfg('email_remetente') . '>',
            'Reply-To: ' . cfg('email_suporte'),
            'Content-Type: text/plain; charset=UTF-8',
        ];
        $ok = @mail($para, '=?UTF-8?B?' . base64_encode($assunto) . '?=', $corpo, implode("\r\n", $headers));
        if (!$ok) {
            registrar_erro("Falha ao enviar e-mail da chave para $para");
        }
        return $ok;
    }
}
