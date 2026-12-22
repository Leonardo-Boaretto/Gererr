namespace Gaveta.Core.Arquivos;

public enum TipoItem
{
    Pasta,
    Documento,
    Planilha,
    Apresentacao,
    Pdf,
    Imagem,
    Audio,
    Video,
    Compactado,
    Codigo,
    Executavel,
    Texto,
    Outro,
}

/// <summary>Uma linha da lista de arquivos.</summary>
public sealed record ItemArquivo(
    string Nome,
    string Caminho,
    bool EhPasta,
    long Tamanho,
    DateTime Modificado,
    bool Oculto,
    TipoItem Tipo)
{
    public string Extensao => EhPasta ? "" : Path.GetExtension(Nome).TrimStart('.').ToLowerInvariant();

    public string DescricaoTipo => EhPasta ? "Pasta" : Classificador.Descrever(Tipo, Extensao);

    public string TamanhoFormatado => EhPasta ? "" : Formatos.Tamanho(Tamanho);

    public string ModificadoFormatado => Formatos.Data(Modificado);

    /// <summary>Pasta onde o item está (usado na busca em subpastas).</summary>
    public string PastaPai => Path.GetDirectoryName(Caminho) ?? "";

    public static ItemArquivo De(FileSystemInfo info)
    {
        var pasta = info is DirectoryInfo;
        return new ItemArquivo(
            info.Name,
            info.FullName,
            pasta,
            pasta ? 0 : ((FileInfo)info).Length,
            info.LastWriteTime,
            info.Attributes.HasFlag(FileAttributes.Hidden) || info.Attributes.HasFlag(FileAttributes.System),
            pasta ? TipoItem.Pasta : Classificador.Classificar(info.Extension));
    }
}

public static class Classificador
{
    private static readonly Dictionary<string, TipoItem> PorExtensao = new(StringComparer.OrdinalIgnoreCase)
    {
        ["doc"] = TipoItem.Documento, ["docx"] = TipoItem.Documento, ["odt"] = TipoItem.Documento, ["rtf"] = TipoItem.Documento,
        ["xls"] = TipoItem.Planilha, ["xlsx"] = TipoItem.Planilha, ["ods"] = TipoItem.Planilha, ["csv"] = TipoItem.Planilha,
        ["ppt"] = TipoItem.Apresentacao, ["pptx"] = TipoItem.Apresentacao, ["odp"] = TipoItem.Apresentacao,
        ["pdf"] = TipoItem.Pdf,
        ["jpg"] = TipoItem.Imagem, ["jpeg"] = TipoItem.Imagem, ["png"] = TipoItem.Imagem, ["gif"] = TipoItem.Imagem,
        ["bmp"] = TipoItem.Imagem, ["webp"] = TipoItem.Imagem, ["svg"] = TipoItem.Imagem, ["heic"] = TipoItem.Imagem, ["ico"] = TipoItem.Imagem,
        ["mp3"] = TipoItem.Audio, ["wav"] = TipoItem.Audio, ["flac"] = TipoItem.Audio, ["m4a"] = TipoItem.Audio, ["ogg"] = TipoItem.Audio,
        ["mp4"] = TipoItem.Video, ["mkv"] = TipoItem.Video, ["avi"] = TipoItem.Video, ["mov"] = TipoItem.Video, ["webm"] = TipoItem.Video,
        ["zip"] = TipoItem.Compactado, ["rar"] = TipoItem.Compactado, ["7z"] = TipoItem.Compactado, ["tar"] = TipoItem.Compactado, ["gz"] = TipoItem.Compactado,
        ["cs"] = TipoItem.Codigo, ["js"] = TipoItem.Codigo, ["ts"] = TipoItem.Codigo, ["py"] = TipoItem.Codigo, ["php"] = TipoItem.Codigo,
        ["html"] = TipoItem.Codigo, ["css"] = TipoItem.Codigo, ["json"] = TipoItem.Codigo, ["xml"] = TipoItem.Codigo, ["sql"] = TipoItem.Codigo,
        ["exe"] = TipoItem.Executavel, ["msi"] = TipoItem.Executavel, ["bat"] = TipoItem.Executavel, ["cmd"] = TipoItem.Executavel, ["ps1"] = TipoItem.Executavel,
        ["txt"] = TipoItem.Texto, ["md"] = TipoItem.Texto, ["log"] = TipoItem.Texto, ["ini"] = TipoItem.Texto,
    };

    public static TipoItem Classificar(string extensao) =>
        PorExtensao.GetValueOrDefault(extensao.TrimStart('.'), TipoItem.Outro);

    public static string Descrever(TipoItem tipo, string extensao) => tipo switch
    {
        TipoItem.Documento => "Documento",
        TipoItem.Planilha => "Planilha",
        TipoItem.Apresentacao => "Apresentação",
        TipoItem.Pdf => "PDF",
        TipoItem.Imagem => "Imagem",
        TipoItem.Audio => "Áudio",
        TipoItem.Video => "Vídeo",
        TipoItem.Compactado => "Arquivo compactado",
        TipoItem.Codigo => "Código",
        TipoItem.Executavel => "Programa",
        TipoItem.Texto => "Texto",
        _ => extensao.Length > 0 ? "Arquivo " + extensao.ToUpperInvariant() : "Arquivo",
    };
}
