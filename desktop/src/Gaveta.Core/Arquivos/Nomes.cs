namespace Gaveta.Core.Arquivos;

public static class Nomes
{
    private static readonly char[] Proibidos = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    private static readonly HashSet<string> Reservados = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Devolve null se o nome serve no Windows, ou a explicação do problema.</summary>
    public static string? Validar(string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            return "O nome não pode ficar vazio.";
        if (nome.IndexOfAny(Proibidos) >= 0 || nome.Any(char.IsControl))
            return "O nome não pode ter nenhum destes caracteres: \\ / : * ? \" < > |";
        if (nome.EndsWith('.') || nome.EndsWith(' '))
            return "O nome não pode terminar com ponto ou espaço.";
        if (nome == "." || nome == "..")
            return "Esse nome não é permitido.";
        if (Reservados.Contains(Path.GetFileNameWithoutExtension(nome).TrimEnd()))
            return $"\"{nome}\" é um nome reservado do Windows.";
        if (nome.Length > 255)
            return "O nome é longo demais.";
        return null;
    }

    /// <summary>"Nova pasta" -> "Nova pasta (2)" -> "Nova pasta (3)"; "foto.png" -> "foto (2).png".</summary>
    public static string ProximoLivre(string pasta, string nomeDesejado)
    {
        if (!Existe(Path.Combine(pasta, nomeDesejado)))
            return nomeDesejado;

        var ehPasta = Directory.Exists(Path.Combine(pasta, nomeDesejado));
        var baseNome = ehPasta ? nomeDesejado : Path.GetFileNameWithoutExtension(nomeDesejado);
        var extensao = ehPasta ? "" : Path.GetExtension(nomeDesejado);
        for (var n = 2; ; n++)
        {
            var candidato = $"{baseNome} ({n}){extensao}";
            if (!Existe(Path.Combine(pasta, candidato)))
                return candidato;
        }
    }

    private static bool Existe(string caminho) => File.Exists(caminho) || Directory.Exists(caminho);

    /// <summary>Verdadeiro se "destino" é a própria pasta ou está dentro dela (não dá pra mover uma pasta pra dentro de si).</summary>
    public static bool EstaDentroDe(string destino, string pasta)
    {
        var a = Path.GetFullPath(destino).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var b = Path.GetFullPath(pasta).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return a.StartsWith(b, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}
