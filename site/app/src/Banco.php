<?php
declare(strict_types=1);

final class Banco
{
    private static ?PDO $pdo = null;

    public static function pdo(): PDO
    {
        if (self::$pdo === null) {
            self::$pdo = new PDO(
                (string) cfg('db_dsn'),
                cfg('db_usuario') ?: null,
                cfg('db_senha') ?: null,
                [
                    PDO::ATTR_ERRMODE            => PDO::ERRMODE_EXCEPTION,
                    PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
                    PDO::ATTR_EMULATE_PREPARES   => false,
                ]
            );
        }
        return self::$pdo;
    }

    public static function executar(string $sql, array $params = []): PDOStatement
    {
        $stmt = self::pdo()->prepare($sql);
        $stmt->execute($params);
        return $stmt;
    }

    public static function linha(string $sql, array $params = []): ?array
    {
        $linha = self::executar($sql, $params)->fetch();
        return $linha === false ? null : $linha;
    }

    public static function linhas(string $sql, array $params = []): array
    {
        return self::executar($sql, $params)->fetchAll();
    }

    /** Roda $fn numa transação; desfaz tudo se der erro. */
    public static function transacao(callable $fn): mixed
    {
        $pdo = self::pdo();
        $pdo->beginTransaction();
        try {
            $resultado = $fn();
            $pdo->commit();
            return $resultado;
        } catch (Throwable $erro) {
            $pdo->rollBack();
            throw $erro;
        }
    }
}
