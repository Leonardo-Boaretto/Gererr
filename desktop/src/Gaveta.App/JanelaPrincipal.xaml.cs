using Gaveta.App.Paginas;
using Gaveta.App.Servicos;
using Gaveta.Core;
using Gaveta.Core.Arquivos;
using Microsoft.UI.Xaml;

namespace Gaveta.App;

public sealed partial class JanelaPrincipal : Window
{
    public Licenciamento Licenca { get; } = new();
    public Preferencias Preferencias { get; }

    /// <summary>Handle Win32 da janela, para as caixas de diálogo do Windows ficarem por cima dela.</summary>
    public nint Handle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    public JanelaPrincipal()
    {
        InitializeComponent();
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1240, 780));
        var icone = Path.Combine(AppContext.BaseDirectory, "Assets", "Gaveta.ico");
        if (File.Exists(icone))
            AppWindow.SetIcon(icone);

        Preferencias = Preferencias.Carregar(Path.Combine(Configuracao.PastaDados, "preferencias.json"), FavoritosIniciais);

        if (Licenca.Estado == EstadoInicial.PrecisaAtivar)
            MostrarAtivacao();
        else
            MostrarArquivos();
    }

    public void MostrarAtivacao()
    {
        Raiz.Children.Clear();
        Raiz.Children.Add(new PaginaAtivacao(this));
    }

    public void MostrarArquivos()
    {
        Raiz.Children.Clear();
        Raiz.Children.Add(new PaginaArquivos(this));
    }

    private static IEnumerable<Favorito> FavoritosIniciais()
    {
        (string Nome, Environment.SpecialFolder Pasta)[] pastas =
        [
            ("Área de trabalho", Environment.SpecialFolder.DesktopDirectory),
            ("Documentos", Environment.SpecialFolder.MyDocuments),
            ("Imagens", Environment.SpecialFolder.MyPictures),
            ("Músicas", Environment.SpecialFolder.MyMusic),
            ("Vídeos", Environment.SpecialFolder.MyVideos),
        ];
        var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var lista = new List<Favorito>();
        foreach (var (nome, pasta) in pastas)
        {
            var caminho = Environment.GetFolderPath(pasta);
            if (Directory.Exists(caminho))
                lista.Add(new Favorito(nome, caminho));
        }
        var downloads = Path.Combine(perfil, "Downloads");
        if (Directory.Exists(downloads))
            lista.Insert(Math.Min(2, lista.Count), new Favorito("Downloads", downloads));
        return lista;
    }
}
