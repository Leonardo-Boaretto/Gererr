namespace Gaveta.Core.Licenciamento;

/// <summary>
/// Chave pública Ed25519 do servidor. Gere o par com "php app/bin/gerar-chaves.php"
/// e cole aqui a linha que o script mostra. Só a chave privada (no config.php) assina licenças.
/// </summary>
public static class ChavePublica
{
    public const string Base64 = "COLE_AQUI_A_CHAVE_PUBLICA";
}
