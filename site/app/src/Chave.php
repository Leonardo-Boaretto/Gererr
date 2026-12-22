<?php
declare(strict_types=1);

/**
 * Chave de ativação: 20 caracteres em base32 (alfabeto de Crockford, sem I, L, O, U),
 * agrupados em 4 blocos de 5. São 100 bits aleatórios: impossível de adivinhar.
 * Exemplo: 7K2QX-M9WBD-4HTNE-R8PZC
 */
final class Chave
{
    private const ALFABETO = '0123456789ABCDEFGHJKMNPQRSTVWXYZ';

    public static function gerar(): string
    {
        $chave = '';
        for ($i = 0; $i < 20; $i++) {
            $chave .= self::ALFABETO[random_int(0, 31)];
        }
        return implode('-', str_split($chave, 5));
    }

    /** Aceita o que o cliente digitar (minúsculas, sem traços, O no lugar de 0...). */
    public static function normalizar(string $entrada): ?string
    {
        $limpa = strtoupper(preg_replace('/[^0-9a-zA-Z]/', '', $entrada) ?? '');
        $limpa = strtr($limpa, ['O' => '0', 'I' => '1', 'L' => '1']);
        if (strlen($limpa) !== 20 || strspn($limpa, self::ALFABETO) !== 20) {
            return null;
        }
        return implode('-', str_split($limpa, 5));
    }

    public static function hash(string $chaveNormalizada): string
    {
        return hash('sha256', $chaveNormalizada);
    }

    /** Guarda a chave criptografada para poder reenviar ao cliente depois. */
    public static function criptografar(string $chave): string
    {
        $nonce = random_bytes(SODIUM_CRYPTO_SECRETBOX_NONCEBYTES);
        return base64_encode($nonce . sodium_crypto_secretbox($chave, $nonce, self::chaveCripto()));
    }

    public static function descriptografar(string $guardada): ?string
    {
        $bytes = base64_decode($guardada, true);
        if ($bytes === false || strlen($bytes) <= SODIUM_CRYPTO_SECRETBOX_NONCEBYTES) {
            return null;
        }
        $nonce = substr($bytes, 0, SODIUM_CRYPTO_SECRETBOX_NONCEBYTES);
        $texto = sodium_crypto_secretbox_open(substr($bytes, SODIUM_CRYPTO_SECRETBOX_NONCEBYTES), $nonce, self::chaveCripto());
        return $texto === false ? null : $texto;
    }

    private static function chaveCripto(): string
    {
        $chave = base64_decode((string) cfg('cripto_chave'), true);
        if ($chave === false || strlen($chave) !== SODIUM_CRYPTO_SECRETBOX_KEYBYTES) {
            throw new RuntimeException('cripto_chave ausente ou inválida no config.php');
        }
        return $chave;
    }
}
