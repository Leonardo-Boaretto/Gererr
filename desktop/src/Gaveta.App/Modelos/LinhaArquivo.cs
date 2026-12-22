using Gaveta.Core.Arquivos;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Gaveta.App.Modelos;

/// <summary>Uma linha da lista, pronta para a tela.</summary>
public sealed class LinhaArquivo(ItemArquivo item, bool mostrarPasta = false, string? glifo = null, string? detalhe = null)
{
    public ItemArquivo Item { get; } = item;
    public string Nome => Item.Nome;
    public string Caminho => Item.Caminho;
    public string Modificado => Item.Modificado == default ? "" : Item.ModificadoFormatado;
    public string Tipo => detalhe ?? (mostrarPasta ? Item.PastaPai : Item.DescricaoTipo);
    public string Tamanho => Item.TamanhoFormatado;
    public string Glifo => glifo ?? Icones.Glifo(Item.Tipo);
    public SolidColorBrush Cor => Icones.Cor(Item.Tipo);
    public double Opacidade => Item.Oculto ? 0.55 : 1.0;
}

/// <summary>Uma entrada da barra lateral (favorito ou unidade).</summary>
public sealed class EntradaLateral(string nome, string caminho, string glifo, bool favorito)
{
    public string Nome { get; } = nome;
    public string Caminho { get; } = caminho;
    public string Glifo { get; } = glifo;
    public bool Favorito { get; } = favorito;
}

public static class Icones
{
    // Glifos da fonte de ícones do sistema (Segoe Fluent Icons / Segoe MDL2 Assets).
    public const string Pasta = "\uE8B7";
    public const string Unidade = "\uEDA2";
    public const string Computador = "\uE7F4";
    public const string Estrela = "\uE734";
    public const string Download = "\uE896";
    public const string Imagens = "\uE8B9";
    public const string Musica = "\uE8D6";
    public const string Videos = "\uE714";
    public const string Documento = "\uE8A5";
    public const string Inicio = "\uE80F";

    private static readonly Dictionary<TipoItem, SolidColorBrush> Cores = [];

    public static string Glifo(TipoItem tipo) => tipo switch
    {
        TipoItem.Pasta => Pasta,
        TipoItem.Imagem => Imagens,
        TipoItem.Audio => Musica,
        TipoItem.Video => Videos,
        TipoItem.Compactado => "\uE7B8",
        TipoItem.Codigo => "\uE943",
        TipoItem.Executavel => "\uE756",
        _ => Documento,
    };

    public static SolidColorBrush Cor(TipoItem tipo)
    {
        if (!Cores.TryGetValue(tipo, out var pincel))
        {
            pincel = new SolidColorBrush(tipo switch
            {
                TipoItem.Pasta => Rgb(0xE8, 0xB4, 0x43),
                TipoItem.Documento => Rgb(0x4C, 0x8E, 0xE8),
                TipoItem.Planilha => Rgb(0x2E, 0x9E, 0x5B),
                TipoItem.Apresentacao => Rgb(0xD9, 0x62, 0x2B),
                TipoItem.Pdf => Rgb(0xD1, 0x34, 0x38),
                TipoItem.Imagem => Rgb(0x3F, 0xB6, 0x7E),
                TipoItem.Audio => Rgb(0x9C, 0x6A, 0xDE),
                TipoItem.Video => Rgb(0xC2, 0x39, 0x9E),
                TipoItem.Compactado => Rgb(0x9C, 0x6A, 0xDE),
                TipoItem.Codigo => Rgb(0x5C, 0x7C, 0xFA),
                _ => Rgb(0x8A, 0x94, 0x9E),
            });
            Cores[tipo] = pincel;
        }
        return pincel;
    }

    private static Color Rgb(byte r, byte g, byte b) => ColorHelper.FromArgb(255, r, g, b);
}
