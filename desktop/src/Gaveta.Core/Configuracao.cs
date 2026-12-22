namespace Gaveta.Core;

/// <summary>Valores que mudam por instalação do produto. Troque antes de publicar.</summary>
public static class Configuracao
{
    public const string NomeProduto = "Gaveta";

    /// <summary>Endereço do site, sem barra no final (o mesmo url_base do config.php).</summary>
    public const string UrlSite = "https://seudominio.com.br";

    public static string UrlLoja => UrlSite + "/loja.php";
    public static string UrlAtivacao => UrlSite + "/api/ativar.php";
    public static string UrlAtualizacoes => UrlSite + "/atualizacoes";

    /// <summary>%LOCALAPPDATA%\Gaveta: licença, favoritos e preferências.</summary>
    public static string PastaDados { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), NomeProduto);
}
