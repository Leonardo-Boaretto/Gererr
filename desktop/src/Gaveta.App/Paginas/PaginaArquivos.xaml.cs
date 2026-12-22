using System.Collections.ObjectModel;
using Gaveta.App.Controles;
using Gaveta.App.Modelos;
using Gaveta.App.Servicos;
using Gaveta.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Gaveta.App.Paginas;

public sealed partial class PaginaArquivos : UserControl
{
    private readonly JanelaPrincipal _janela;
    private readonly ObservableCollection<EntradaLateral> _favoritos = [];
    private readonly ObservableCollection<EntradaLateral> _unidades = [];

    public PaginaArquivos(JanelaPrincipal janela)
    {
        _janela = janela;
        InitializeComponent();

        ListaFavoritos.ItemsSource = _favoritos;
        ListaUnidades.ItemsSource = _unidades;
        AvisoConfiguracao.IsOpen = janela.Licenca.Estado == EstadoInicial.NaoConfigurado;

        janela.Preferencias.FavoritosMudaram += (_, _) => CarregarFavoritos();
        CarregarFavoritos();
        CarregarUnidades();

        var inicio = janela.Preferencias.Dados.Favoritos.FirstOrDefault()?.Caminho ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        NovaAba(inicio);
    }

    private PainelPasta? PainelAtual => (Abas.SelectedItem as TabViewItem)?.Content as PainelPasta;

    public void NovaAba(string caminho)
    {
        var painel = new PainelPasta(_janela, caminho);
        var aba = new TabViewItem
        {
            Header = painel.Titulo,
            IconSource = new FontIconSource { Glyph = Icones.Pasta },
            Content = painel,
        };
        painel.TituloMudou += (_, titulo) =>
        {
            aba.Header = titulo;
            ToolTipService.SetToolTip(aba, painel.Caminho);
        };
        painel.PedirNovaAba += (_, destino) => NovaAba(destino);
        Abas.TabItems.Add(aba);
        Abas.SelectedItem = aba;
    }

    private void CarregarFavoritos()
    {
        _favoritos.Clear();
        foreach (var f in _janela.Preferencias.Dados.Favoritos)
            _favoritos.Add(new EntradaLateral(f.Nome, f.Caminho, GlifoFavorito(f.Caminho), favorito: true));
        SemFavoritos.Visibility = _favoritos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CarregarUnidades()
    {
        _unidades.Clear();
        _unidades.Add(new EntradaLateral("Este computador", PainelPasta.EsteComputador, Icones.Computador, favorito: false));
        foreach (var unidade in DriveInfo.GetDrives())
        {
            if (!unidade.IsReady)
                continue;
            _unidades.Add(new EntradaLateral(PainelPasta.NomeUnidade(unidade), unidade.RootDirectory.FullName, Icones.Unidade, favorito: false));
        }
    }

    private static string GlifoFavorito(string caminho)
    {
        string Pasta(Environment.SpecialFolder p) => Environment.GetFolderPath(p);
        bool Igual(string a) => string.Equals(a, caminho, StringComparison.OrdinalIgnoreCase);
        if (Igual(Pasta(Environment.SpecialFolder.DesktopDirectory))) return Icones.Computador;
        if (Igual(Pasta(Environment.SpecialFolder.MyDocuments))) return Icones.Documento;
        if (Igual(Pasta(Environment.SpecialFolder.MyPictures))) return Icones.Imagens;
        if (Igual(Pasta(Environment.SpecialFolder.MyMusic))) return Icones.Musica;
        if (Igual(Pasta(Environment.SpecialFolder.MyVideos))) return Icones.Videos;
        if (Igual(Path.Combine(Pasta(Environment.SpecialFolder.UserProfile), "Downloads"))) return Icones.Download;
        return Icones.Pasta;
    }

    private void Lateral_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is EntradaLateral entrada)
        {
            if (PainelAtual is { } painel)
                painel.Navegar(entrada.Caminho);
            else
                NovaAba(entrada.Caminho);
        }
        if (ReferenceEquals(sender, ListaUnidades))
            CarregarUnidades(); // pen drive novo aparece ao clicar
    }

    private void Favorito_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is not EntradaLateral entrada)
            return;
        var menu = new MenuFlyout();
        var abrir = new MenuFlyoutItem { Text = "Abrir em nova aba", Icon = new FontIcon { Glyph = "\uE8A7" } };
        abrir.Click += (_, _) => NovaAba(entrada.Caminho);
        var remover = new MenuFlyoutItem { Text = "Remover dos favoritos", Icon = new FontIcon { Glyph = "\uE738" } };
        remover.Click += (_, _) => _janela.Preferencias.RemoverFavorito(entrada.Caminho);
        menu.Items.Add(abrir);
        menu.Items.Add(remover);
        menu.ShowAt((FrameworkElement)e.OriginalSource);
        e.Handled = true;
    }

    private void Abas_AddTabButtonClick(TabView sender, object args) =>
        NovaAba(PainelAtual?.Caminho ?? PainelPasta.EsteComputador);

    private void Abas_TabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args) => FecharAba(args.Tab);

    private void Abas_SelectionChanged(object sender, SelectionChangedEventArgs e) => PainelAtual?.AoMostrar();

    private void FecharAba(TabViewItem aba)
    {
        (aba.Content as PainelPasta)?.Dispose();
        Abas.TabItems.Remove(aba);
        if (Abas.TabItems.Count == 0)
            NovaAba(PainelPasta.EsteComputador);
    }

    private void NovaAba_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        Abas_AddTabButtonClick(Abas, EventArgs.Empty);
    }

    private void FecharAba_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (Abas.SelectedItem is TabViewItem aba)
            FecharAba(aba);
    }

    private void ProximaAba_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (Abas.TabItems.Count > 1)
            Abas.SelectedIndex = (Abas.SelectedIndex + 1) % Abas.TabItems.Count;
    }

    private async void Sobre_Click(object sender, RoutedEventArgs e)
    {
        var licenca = _janela.Licenca;
        var situacao = licenca.Estado switch
        {
            EstadoInicial.Ativado when licenca.Dados is { } d => $"Ativado neste computador em {d.AtivadaEm.ToLocalTime():dd/MM/yyyy}.",
            EstadoInicial.Ativado => "Ativado neste computador.",
            EstadoInicial.NaoConfigurado => "Licenciamento não configurado (modo de desenvolvimento).",
            _ => "Não ativado.",
        };
        var texto = new TextBlock
        {
            Text = $"Versão {Atualizador.VersaoAtual}\n{situacao}\n\nO {Configuracao.NomeProduto} não envia nada sobre seus arquivos. Ele só se conecta à internet para ativar a chave e quando você pede para procurar atualizações.",
            TextWrapping = TextWrapping.Wrap,
        };
        var dialogo = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Configuracao.NomeProduto,
            Content = texto,
            PrimaryButtonText = "Procurar atualizações",
            CloseButtonText = "Fechar",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialogo.ShowAsync() != ContentDialogResult.Primary)
            return;

        var mensagem = await Atualizador.ProcurarEInstalarAsync(async versao =>
        {
            var confirmar = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Atualização disponível",
                Content = $"A versão {versao} está disponível. Baixar e reiniciar o {Configuracao.NomeProduto} agora?",
                PrimaryButtonText = "Atualizar",
                CloseButtonText = "Depois",
                DefaultButton = ContentDialogButton.Primary,
            };
            return await confirmar.ShowAsync() == ContentDialogResult.Primary;
        });
        await new ContentDialog { XamlRoot = XamlRoot, Title = "Atualizações", Content = mensagem, CloseButtonText = "OK" }.ShowAsync();
    }
}
