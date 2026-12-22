<?php
declare(strict_types=1);

/**
 * Licenças: criação, ativação por dispositivo e assinatura do arquivo de licença.
 *
 * Regra do produto: uma chave ativa UM computador (uma instalação do Windows).
 * O app manda um hash do MachineGuid, que muda quando o Windows é reinstalado.
 * Reativar no mesmo Windows funciona; em outro dispositivo, não.
 */
final class Licenca
{
    /** Cria uma licença nova e devolve a chave em texto (só aparece aqui). */
    public static function criar(string $email, ?int $pedidoId = null, string $observacao = ''): string
    {
        $chave = Chave::gerar();
        Banco::executar(
            'INSERT INTO licencas (pedido_id, chave_hash, chave_cripto, email, status, observacao, criada_em)
             VALUES (?, ?, ?, ?, ?, ?, ?)',
            [$pedidoId, Chave::hash($chave), Chave::criptografar($chave), $email, 'ativa', $observacao, agora()]
        );
        return $chave;
    }

    /**
     * Ativa a chave no dispositivo. Devolve ['ok' => true, 'licenca' => '...']
     * ou ['ok' => false, 'status' => HTTP, 'erro' => mensagem para o cliente].
     */
    public static function ativar(string $chaveDigitada, string $dispositivo): array
    {
        $chave = Chave::normalizar($chaveDigitada);
        if ($chave === null) {
            return self::falha(400, 'Chave em formato inválido. Ela tem 20 caracteres, como XXXXX-XXXXX-XXXXX-XXXXX.');
        }
        if (!preg_match('/^[a-f0-9]{64}$/', $dispositivo)) {
            return self::falha(400, 'Identificação do dispositivo inválida.');
        }

        $hash = Chave::hash($chave);
        $licenca = Banco::linha('SELECT * FROM licencas WHERE chave_hash = ?', [$hash]);
        if ($licenca === null) {
            return self::falha(404, 'Chave não encontrada. Confira se digitou certo.');
        }
        if ($licenca['status'] !== 'ativa') {
            return self::falha(403, 'Esta chave foi cancelada (reembolso ou estorno).');
        }

        if ($licenca['dispositivo_hash'] === null) {
            // Só grava se ninguém ativou no meio do caminho (duas ativações simultâneas).
            $gravou = Banco::executar(
                'UPDATE licencas SET dispositivo_hash = ?, ativada_em = ? WHERE id = ? AND dispositivo_hash IS NULL',
                [$dispositivo, agora(), $licenca['id']]
            )->rowCount();
            if ($gravou === 0) {
                $licenca = Banco::linha('SELECT * FROM licencas WHERE id = ?', [$licenca['id']]);
            } else {
                $licenca['dispositivo_hash'] = $dispositivo;
                $licenca['ativada_em'] = agora();
            }
        }

        if (!hash_equals((string) $licenca['dispositivo_hash'], $dispositivo)) {
            return self::falha(409, 'Esta chave já foi ativada em outro computador. Pela regra da licença, ela não pode ser transferida.');
        }

        return ['ok' => true, 'licenca' => self::assinar((int) $licenca['id'], $dispositivo, (string) $licenca['ativada_em'])];
    }

    /**
     * Arquivo de licença: base64url(JSON) + "." + base64url(assinatura Ed25519 do texto anterior).
     * O app verifica com a chave pública embutida, sem internet.
     */
    public static function assinar(int $id, string $dispositivo, string $ativadaEm): string
    {
        $payload = json_encode([
            'v'           => 1,
            'produto'     => 'gaveta',
            'licenca'     => $id,
            'dispositivo' => $dispositivo,
            'ativada_em'  => gmdate('Y-m-d\TH:i:s\Z', strtotime($ativadaEm . ' UTC')),
        ], JSON_UNESCAPED_SLASHES);

        $corpo = b64url_codificar($payload);
        $assinatura = sodium_crypto_sign_detached($corpo, self::chavePrivada());
        return $corpo . '.' . b64url_codificar($assinatura);
    }

    public static function revogarPorPedido(int $pedidoId): void
    {
        Banco::executar("UPDATE licencas SET status = 'revogada' WHERE pedido_id = ?", [$pedidoId]);
    }

    public static function chavePublica(): string
    {
        return sodium_crypto_sign_publickey_from_secretkey(self::chavePrivada());
    }

    private static function chavePrivada(): string
    {
        $chave = base64_decode((string) cfg('assinatura_chave_privada'), true);
        if ($chave === false || strlen($chave) !== SODIUM_CRYPTO_SIGN_SECRETKEYBYTES) {
            throw new RuntimeException('assinatura_chave_privada ausente ou inválida no config.php');
        }
        return $chave;
    }

    private static function falha(int $status, string $erro): array
    {
        return ['ok' => false, 'status' => $status, 'erro' => $erro];
    }
}
