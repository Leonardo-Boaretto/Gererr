using System.Text.Json;

namespace Gaveta.Core.Arquivos;

public sealed record Favorito(string Nome, string Caminho);

public sealed class DadosPreferencias
{
    public List<Favorito> Favoritos { get; set; } = [];
    public bool MostrarOcultos { get; set; }
    public Coluna OrdenarPor { get; set; } = Coluna.Nome;
    public bool OrdemCrescente { get; set; } = true;
}

/// <summary>Favoritos e preferências em %LOCALAPPDATA%\Gaveta\preferencias.json.</summary>
public sealed class Preferencias(string arquivo)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public DadosPreferencias Dados { get; private set; } = new();

    public event EventHandler? FavoritosMudaram;

    public static Preferencias Carregar(string arquivo, Func<IEnumerable<Favorito>> favoritosIniciais)
    {
        var p = new Preferencias(arquivo);
        try
        {
            if (File.Exists(arquivo))
            {
                p.Dados = JsonSerializer.Deserialize<DadosPreferencias>(File.ReadAllText(arquivo), Json) ?? new();
                return p;
            }
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            // arquivo estragado: começa do zero
        }
        p.Dados.Favoritos.AddRange(favoritosIniciais());
        return p;
    }

    public bool EhFavorito(string caminho) =>
        Dados.Favoritos.Any(f => string.Equals(f.Caminho, caminho, StringComparison.OrdinalIgnoreCase));

    public void AdicionarFavorito(string caminho)
    {
        if (EhFavorito(caminho))
            return;
        var nome = Path.GetFileName(caminho.TrimEnd(Path.DirectorySeparatorChar));
        Dados.Favoritos.Add(new Favorito(string.IsNullOrEmpty(nome) ? caminho : nome, caminho));
        Salvar();
        FavoritosMudaram?.Invoke(this, EventArgs.Empty);
    }

    public void RemoverFavorito(string caminho)
    {
        Dados.Favoritos.RemoveAll(f => string.Equals(f.Caminho, caminho, StringComparison.OrdinalIgnoreCase));
        Salvar();
        FavoritosMudaram?.Invoke(this, EventArgs.Empty);
    }

    public void Salvar()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
        var temporario = arquivo + ".tmp";
        File.WriteAllText(temporario, JsonSerializer.Serialize(Dados, Json));
        File.Move(temporario, arquivo, overwrite: true);
    }
}
