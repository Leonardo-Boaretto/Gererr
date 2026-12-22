namespace Gaveta.Core.Arquivos;

public enum Coluna { Nome, Modificado, Tipo, Tamanho }

public sealed record ResultadoListagem(IReadOnlyList<ItemArquivo> Itens, string? Erro);

public static class Listador
{
    private static readonly EnumerationOptions Opcoes = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
        RecurseSubdirectories = false,
    };

    public static ResultadoListagem Listar(string pasta, bool mostrarOcultos)
    {
        try
        {
            var dir = new DirectoryInfo(pasta);
            if (!dir.Exists)
                return new([], "Essa pasta não existe mais.");
            var itens = new List<ItemArquivo>();
            foreach (var info in dir.EnumerateFileSystemInfos("*", Opcoes))
            {
                try
                {
                    var item = ItemArquivo.De(info);
                    if (mostrarOcultos || !item.Oculto)
                        itens.Add(item);
                }
                catch (IOException)
                {
                    // arquivo sumiu no meio da listagem: ignora
                }
            }
            return new(itens, null);
        }
        catch (UnauthorizedAccessException)
        {
            return new([], "Você não tem permissão para abrir essa pasta.");
        }
        catch (IOException e)
        {
            return new([], "Não foi possível ler essa pasta: " + e.Message);
        }
    }

    /// <summary>Busca por nome nesta pasta e em todas as subpastas. Para em "limite" resultados.</summary>
    public static IEnumerable<ItemArquivo> Buscar(string pasta, string termo, bool mostrarOcultos, int limite, CancellationToken cancelar)
    {
        var opcoes = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = true,
            AttributesToSkip = mostrarOcultos ? 0 : FileAttributes.Hidden | FileAttributes.System,
            MatchCasing = MatchCasing.CaseInsensitive,
        };
        var encontrados = 0;
        IEnumerator<FileSystemInfo> enumerador;
        try
        {
            enumerador = new DirectoryInfo(pasta).EnumerateFileSystemInfos("*", opcoes).GetEnumerator();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        using (enumerador)
        {
            while (encontrados < limite && !cancelar.IsCancellationRequested)
            {
                bool tem;
                try
                {
                    tem = enumerador.MoveNext();
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    yield break;
                }
                if (!tem)
                    yield break;
                if (!Combina(enumerador.Current.Name, termo))
                    continue;
                ItemArquivo item;
                try
                {
                    item = ItemArquivo.De(enumerador.Current);
                }
                catch (IOException)
                {
                    continue;
                }
                encontrados++;
                yield return item;
            }
        }
    }

    /// <summary>Todas as palavras do termo precisam aparecer no nome, sem ligar para maiúsculas e acentos.</summary>
    public static bool Combina(string nome, string termo)
    {
        if (string.IsNullOrWhiteSpace(termo))
            return true;
        var alvo = SemAcento(nome);
        return termo.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(palavra => alvo.Contains(SemAcento(palavra), StringComparison.OrdinalIgnoreCase));
    }

    private static string SemAcento(string texto)
    {
        var decomposto = texto.Normalize(System.Text.NormalizationForm.FormD);
        return new string(decomposto.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
    }

    /// <summary>Pastas sempre primeiro; nomes em ordem "natural" (arquivo2 antes de arquivo10).</summary>
    public static List<ItemArquivo> Ordenar(IEnumerable<ItemArquivo> itens, Coluna coluna, bool crescente)
    {
        var natural = ComparadorNatural.Instancia;
        Comparison<ItemArquivo> porColuna = coluna switch
        {
            Coluna.Modificado => (a, b) => a.Modificado.CompareTo(b.Modificado),
            Coluna.Tipo => (a, b) => string.Compare(a.DescricaoTipo, b.DescricaoTipo, StringComparison.CurrentCultureIgnoreCase),
            Coluna.Tamanho => (a, b) => a.Tamanho.CompareTo(b.Tamanho),
            _ => (a, b) => natural.Compare(a.Nome, b.Nome),
        };
        var lista = itens.ToList();
        lista.Sort((a, b) =>
        {
            if (a.EhPasta != b.EhPasta)
                return a.EhPasta ? -1 : 1;
            var r = porColuna(a, b);
            if (r == 0 && coluna != Coluna.Nome)
                r = natural.Compare(a.Nome, b.Nome);
            return crescente ? r : -r;
        });
        return lista;
    }
}

/// <summary>Compara trechos numéricos pelo valor: "foto 2" vem antes de "foto 10".</summary>
public sealed class ComparadorNatural : IComparer<string>
{
    public static readonly ComparadorNatural Instancia = new();

    public int Compare(string? x, string? y)
    {
        if (x is null || y is null)
            return string.Compare(x, y, StringComparison.Ordinal);
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                int ii = i, jj = j;
                while (ii < x.Length && x[ii] == '0') ii++;
                while (jj < y.Length && y[jj] == '0') jj++;
                int fimX = ii, fimY = jj;
                while (fimX < x.Length && char.IsAsciiDigit(x[fimX])) fimX++;
                while (fimY < y.Length && char.IsAsciiDigit(y[fimY])) fimY++;
                var tamanho = (fimX - ii).CompareTo(fimY - jj);
                if (tamanho != 0)
                    return tamanho;
                var valor = string.CompareOrdinal(x, ii, y, jj, fimX - ii);
                if (valor != 0)
                    return valor;
                i = fimX;
                j = fimY;
            }
            else
            {
                var r = string.Compare(x, i, y, j, 1, StringComparison.CurrentCultureIgnoreCase);
                if (r != 0)
                    return r;
                i++;
                j++;
            }
        }
        return (x.Length - i).CompareTo(y.Length - j);
    }
}
