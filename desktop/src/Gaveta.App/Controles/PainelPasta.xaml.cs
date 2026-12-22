using System.Collections.ObjectModel;
using Gaveta.App.Modelos;
using Gaveta.App.Servicos;
using Gaveta.Core.Arquivos;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.DragDrop;
using VirtualKey = Windows.System.VirtualKey;
using VirtualKeyModifiers = Windows.System.VirtualKeyModifiers;

namespace Gaveta.App.Controles;

/// <summary>O conteúdo de uma aba: uma pasta aberta, com histórico próprio.</summary>
public sealed partial class PainelPasta : UserControl, IDisposable
{
    /// <summary>Caminho especial da lista de unidades.</summary>
    public const string EsteComputador = "::este-computador";
    private const int LimiteBusca = 2000;

    private readonly JanelaPrincipal _janela;
    private readonly DispatcherQueue _fila;
    private readonly DispatcherQueueTimer _recarga;
    private readonly DispatcherQueueTimer _atrasoBusca;
    private readonly Stack<string> _voltar = new();
    private readonly Stack<string> _avancar = new();
    private readonly Dictionary<string, string> _detalheUnidade = new(StringComparer.OrdinalIgnoreCase);

    private ObservableCollection<LinhaArquivo> _linhas = [];
    private List<ItemArquivo> _todos = [];       // conteúdo da pasta, sem filtro
    private List<ItemArquivo> _exibidos = [];    // o que está na tela (para reordenar)
    private FileSystemWatcher? _vigia;
    private CancellationTokenSource? _busca;
    private bool _modoBusca;                     // mostrando resultado de busca em subpastas
    private bool _ignorarBusca;
    private int _geracao;
    private List<string>? _soltando;             // caminhos sendo arrastados para cá

    public string Caminho { get; private set; } = "";
    public event EventHandler<string>? TituloMudou;
    public event EventHandler<string>? PedirNovaAba;

    private Preferencias Prefs => _janela.Preferencias;
    private bool EmComputador => Caminho == EsteComputador;

    public string Titulo => EmComputador
        ? "Este computador"
        : Path.GetFileName(Path.TrimEndingDirectorySeparator(Caminho)) is { Length: > 0 } nome ? nome : Caminho;

    public PainelPasta(JanelaPrincipal janela, string caminho)
    {
        _janela = janela;
        InitializeComponent();
        _fila = DispatcherQueue;

        _recarga = _fila.CreateTimer();
        _recarga.Interval = TimeSpan.FromMilliseconds(400);
        _recarga.IsRepeating = false;
        _recarga.Tick += (_, _) => _ = CarregarAsync(SelecionadosCaminhos());

        _atrasoBusca = _fila.CreateTimer();
        _atrasoBusca.Interval = TimeSpan.FromMilliseconds(250);
        _atrasoBusca.IsRepeating = false;
        _atrasoBusca.Tick += (_, _) => _ = AplicarBuscaAsync();

        BotaoOcultos.IsChecked = Prefs.Dados.MostrarOcultos;
        Lista.ItemsSource = _linhas;
        AtualizarCabecalho();
        Navegar(caminho);
    }

    // ---------- Navegação ----------

    public void Navegar(string destino, bool registrarHistorico = true, string? selecionar = null)
    {
        if (destino != EsteComputador)
        {
            try
            {
                destino = Path.GetFullPath(Environment.ExpandEnvironmentVariables(destino.Trim().Trim('"')));
            }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
            {
                MostrarErro("Esse caminho não é válido.");
                return;
            }
            if (!Directory.Exists(destino))
            {
                MostrarErro($"A pasta \"{destino}\" não foi encontrada.");
                return;
            }
        }

        if (registrarHistorico && Caminho.Length > 0 && !Igual(Caminho, destino))
        {
            _voltar.Push(Caminho);
            _avancar.Clear();
        }

        Caminho = destino;
        Aviso.IsOpen = false;
        _busca?.Cancel();
        _modoBusca = false;
        _ignorarBusca = true;
        CampoBusca.Text = "";
        _ignorarBusca = false;
        CampoEndereco.Text = EmComputador ? "Este computador" : Caminho;
        AtualizarPlaceholderBusca();
        Vigiar();
        AtualizarBotoes();
        TituloMudou?.Invoke(this, Titulo);
        _ = CarregarAsync(selecionar is null ? null : new[] { selecionar });
    }

    /// <summary>Chamado quando a aba volta a ficar visível.</summary>
    public void AoMostrar()
    {
        if (!_modoBusca)
            _ = CarregarAsync(SelecionadosCaminhos());
    }

    private void Voltar()
    {
        if (_voltar.TryPop(out var anterior))
        {
            _avancar.Push(Caminho);
            Navegar(anterior, registrarHistorico: false);
        }
    }

    private void Avancar()
    {
        if (_avancar.TryPop(out var proximo))
        {
            _voltar.Push(Caminho);
            Navegar(proximo, registrarHistorico: false);
        }
    }

    private void Subir()
    {
        if (EmComputador)
            return;
        var pai = Directory.GetParent(Path.TrimEndingDirectorySeparator(Caminho));
        Navegar(pai?.FullName ?? EsteComputador, selecionar: Caminho);
    }

    private void Voltar_Click(object sender, RoutedEventArgs e) => Voltar();
    private void Avancar_Click(object sender, RoutedEventArgs e) => Avancar();
    private void Subir_Click(object sender, RoutedEventArgs e) => Subir();
    private void Atualizar_Click(object sender, RoutedEventArgs e) => _ = CarregarAsync(SelecionadosCaminhos());

    // ---------- Carregar e exibir ----------

    private async Task CarregarAsync(IEnumerable<string>? selecionar = null)
    {
        var geracao = ++_geracao;
        var pasta = Caminho;
        var ocultos = Prefs.Dados.MostrarOcultos;
        ResultadoListagem resultado;
        try
        {
            resultado = pasta == EsteComputador
                ? new ResultadoListagem(ListarUnidades(), null)
                : await Task.Run(() => Listador.Listar(pasta, ocultos));
        }
        catch (Exception e)
        {
            Diagnostico.Registrar("listar " + pasta, e);
            resultado = new ResultadoListagem([], "Não foi possível ler essa pasta.");
        }
        if (geracao != _geracao)
            return; // o usuário já foi para outra pasta

        _todos = resultado.Itens.ToList();
        if (resultado.Erro is not null)
            MostrarErro(resultado.Erro);
        if (!_modoBusca)
            Exibir(Filtrar(_todos), selecionar);
    }

    private List<ItemArquivo> ListarUnidades()
    {
        _detalheUnidade.Clear();
        var itens = new List<ItemArquivo>();
        foreach (var unidade in DriveInfo.GetDrives())
        {
            try
            {
                if (!unidade.IsReady)
                    continue;
                var raiz = unidade.RootDirectory.FullName;
                itens.Add(new ItemArquivo(NomeUnidade(unidade), raiz, true, 0, default, false, TipoItem.Pasta));
                _detalheUnidade[raiz] = $"{Formatos.Tamanho(unidade.AvailableFreeSpace)} livres de {Formatos.Tamanho(unidade.TotalSize)}";
            }
            catch (IOException)
            {
                // unidade desconectada no meio do caminho
            }
        }
        return itens;
    }

    public static string NomeUnidade(DriveInfo unidade)
    {
        var letra = unidade.Name.TrimEnd('\\');
        string rotulo;
        try
        {
            rotulo = unidade.VolumeLabel;
        }
        catch (IOException)
        {
            rotulo = "";
        }
        if (string.IsNullOrWhiteSpace(rotulo))
            rotulo = unidade.DriveType switch
            {
                DriveType.Removable => "Unidade removível",
                DriveType.Network => "Unidade de rede",
                DriveType.CDRom => "Unidade de CD/DVD",
                _ => "Disco local",
            };
        return $"{rotulo} ({letra})";
    }

    private IEnumerable<ItemArquivo> Filtrar(IEnumerable<ItemArquivo> itens)
    {
        var termo = CampoBusca.Text.Trim();
        return termo.Length == 0 ? itens : itens.Where(i => Listador.Combina(i.Nome, termo));
    }

    private void Exibir(IEnumerable<ItemArquivo> itens, IEnumerable<string>? selecionar = null)
    {
        _exibidos = EmComputador && !_modoBusca
            ? itens.ToList()
            : Listador.Ordenar(itens, Prefs.Dados.OrdenarPor, Prefs.Dados.OrdemCrescente);

        _linhas = new ObservableCollection<LinhaArquivo>(_exibidos.Select(CriarLinha));
        Lista.ItemsSource = _linhas;

        if (selecionar is not null)
        {
            var alvo = new HashSet<string>(selecionar, StringComparer.OrdinalIgnoreCase);
            LinhaArquivo? primeira = null;
            foreach (var linha in _linhas.Where(l => alvo.Contains(l.Caminho)))
            {
                Lista.SelectedItems.Add(linha);
                primeira ??= linha;
            }
            if (primeira is not null)
                Lista.ScrollIntoView(primeira);
        }

        var termo = CampoBusca.Text.Trim();
        Vazio.Text = _linhas.Count > 0 ? ""
            : termo.Length > 0 ? $"Nada encontrado para \"{termo}\"."
            : EmComputador ? "Nenhuma unidade encontrada."
            : "Esta pasta está vazia.";
        Vazio.Visibility = _linhas.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CabTipo.Content = _modoBusca ? "Pasta" : "Tipo";
        AtualizarCabecalho();
        AtualizarStatus();
        AtualizarBotoes();
    }

    private LinhaArquivo CriarLinha(ItemArquivo item) =>
        EmComputador && !_modoBusca
            ? new LinhaArquivo(item, glifo: Icones.Unidade, detalhe: _detalheUnidade.GetValueOrDefault(item.Caminho, ""))
            : new LinhaArquivo(item, mostrarPasta: _modoBusca);

    private void AtualizarStatus()
    {
        var selecao = Selecionados();
        var bytes = selecao.Where(l => !l.Item.EhPasta).Sum(l => l.Item.Tamanho);
        var texto = Formatos.ContagemItens(_linhas.Count, selecao.Count, bytes);
        if (_modoBusca && _linhas.Count >= LimiteBusca)
            texto += $" · mostrando os primeiros {LimiteBusca:N0}";
        Status.Text = texto;
    }

    private void AtualizarBotoes()
    {
        var selecao = Selecionados();
        var pastaReal = !EmComputador;
        BotaoVoltar.IsEnabled = _voltar.Count > 0;
        BotaoAvancar.IsEnabled = _avancar.Count > 0;
        BotaoSubir.IsEnabled = pastaReal;
        BotaoNovaPasta.IsEnabled = pastaReal && !_modoBusca;
        BotaoColar.IsEnabled = pastaReal && !_modoBusca;
        BotaoRecortar.IsEnabled = BotaoCopiar.IsEnabled = BotaoExcluir.IsEnabled = pastaReal && selecao.Count > 0;
        BotaoRenomear.IsEnabled = pastaReal && selecao.Count == 1;
        BotaoSubpastas.IsEnabled = pastaReal;
        BotaoFavorito.IsEnabled = pastaReal;
        BotaoFavorito.Label = Prefs.EhFavorito(Caminho) ? "Remover dos favoritos" : "Adicionar aos favoritos";
    }

    private void AtualizarCabecalho()
    {
        var seta = Prefs.Dados.OrdemCrescente ? " ↑" : " ↓";
        CabNome.Content = "Nome" + (Prefs.Dados.OrdenarPor == Coluna.Nome ? seta : "");
        CabModificado.Content = "Modificado" + (Prefs.Dados.OrdenarPor == Coluna.Modificado ? seta : "");
        CabTipo.Content = (_modoBusca ? "Pasta" : "Tipo") + (Prefs.Dados.OrdenarPor == Coluna.Tipo ? seta : "");
        CabTamanho.Content = "Tamanho" + (Prefs.Dados.OrdenarPor == Coluna.Tamanho ? seta : "");
    }

    private void Ordenar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !Enum.TryParse<Coluna>(tag, out var coluna))
            return;
        if (Prefs.Dados.OrdenarPor == coluna)
            Prefs.Dados.OrdemCrescente = !Prefs.Dados.OrdemCrescente;
        else
        {
            Prefs.Dados.OrdenarPor = coluna;
            Prefs.Dados.OrdemCrescente = coluna is Coluna.Nome or Coluna.Tipo;
        }
        SalvarPreferencias();
        Exibir(_exibidos, SelecionadosCaminhos());
    }

    private List<LinhaArquivo> Selecionados() => Lista.SelectedItems.OfType<LinhaArquivo>().ToList();

    private List<string> SelecionadosCaminhos() => Selecionados().Select(l => l.Caminho).ToList();

    private void Lista_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        AtualizarStatus();
        AtualizarBotoes();
    }

    // ---------- Vigiar mudanças na pasta ----------

    private void Vigiar()
    {
        _vigia?.Dispose();
        _vigia = null;
        if (EmComputador)
            return;
        try
        {
            var vigia = new FileSystemWatcher(Caminho)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size
                    | NotifyFilters.LastWrite | NotifyFilters.Attributes,
                InternalBufferSize = 64 * 1024,
            };
            vigia.Created += (_, _) => AgendarRecarga();
            vigia.Deleted += (_, _) => AgendarRecarga();
            vigia.Changed += (_, _) => AgendarRecarga();
            vigia.Renamed += (_, _) => AgendarRecarga();
            vigia.Error += (_, _) => AgendarRecarga();
            vigia.EnableRaisingEvents = true;
            _vigia = vigia;
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            // pasta de rede ou sem permissão: segue sem atualização automática (F5 continua funcionando)
        }
    }

    private void AgendarRecarga() => _fila.TryEnqueue(() =>
    {
        _recarga.Stop();
        _recarga.Start();
    });

    // ---------- Endereço e busca ----------

    private void Endereco_GotFocus(object sender, RoutedEventArgs e) => CampoEndereco.SelectAll();

    private void Endereco_LostFocus(object sender, RoutedEventArgs e) =>
        CampoEndereco.Text = EmComputador ? "Este computador" : Caminho;

    private void Endereco_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Lista.Focus(FocusState.Keyboard);
            return;
        }
        if (e.Key != VirtualKey.Enter)
            return;
        e.Handled = true;
        var texto = CampoEndereco.Text.Trim().Trim('"');
        if (texto.Length == 0)
            return;
        if (string.Equals(texto, "Este computador", StringComparison.OrdinalIgnoreCase))
        {
            Navegar(EsteComputador);
            Lista.Focus(FocusState.Keyboard);
            return;
        }
        var expandido = Environment.ExpandEnvironmentVariables(texto);
        if (File.Exists(expandido))
        {
            MostrarErroSe(Shell.Abrir(expandido));
            return;
        }
        Navegar(expandido);
        Lista.Focus(FocusState.Keyboard);
    }

    private void AtualizarPlaceholderBusca() =>
        CampoBusca.PlaceholderText = EmComputador ? "Buscar"
            : BotaoSubpastas.IsChecked == true ? $"Buscar em {Titulo} e subpastas" : $"Buscar em {Titulo}";

    private void Busca_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_ignorarBusca)
            return;
        _atrasoBusca.Stop();
        _atrasoBusca.Start();
    }

    private void Busca_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                CampoBusca.Text = "";
                Lista.Focus(FocusState.Keyboard);
                break;
            case VirtualKey.Enter:
                e.Handled = true;
                _atrasoBusca.Stop();
                _ = AplicarBuscaAsync();
                break;
            case VirtualKey.Down:
                e.Handled = true;
                Lista.Focus(FocusState.Keyboard);
                break;
        }
    }

    private void Subpastas_Click(object sender, RoutedEventArgs e)
    {
        AtualizarPlaceholderBusca();
        _ = AplicarBuscaAsync();
    }

    private async Task AplicarBuscaAsync()
    {
        _busca?.Cancel();
        var termo = CampoBusca.Text.Trim();
        var recursiva = BotaoSubpastas.IsChecked == true && termo.Length > 0 && !EmComputador;
        if (!recursiva)
        {
            _modoBusca = false;
            Exibir(Filtrar(_todos));
            return;
        }

        _modoBusca = true;
        var cancelar = new CancellationTokenSource();
        _busca = cancelar;
        var pasta = Caminho;
        var ocultos = Prefs.Dados.MostrarOcultos;
        Vazio.Text = "Buscando...";
        Vazio.Visibility = Visibility.Visible;
        _linhas = [];
        Lista.ItemsSource = _linhas;
        Status.Text = "Buscando...";

        List<ItemArquivo> achados;
        try
        {
            achados = await Task.Run(() => Listador.Buscar(pasta, termo, ocultos, LimiteBusca, cancelar.Token).ToList(), cancelar.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        if (cancelar.IsCancellationRequested)
            return;
        Exibir(achados);
    }

    // ---------- Abrir ----------

    private void Abrir(LinhaArquivo linha)
    {
        if (linha.Item.EhPasta)
            Navegar(linha.Caminho);
        else
            MostrarErroSe(Shell.Abrir(linha.Caminho));
    }

    private void AbrirSelecionados()
    {
        var selecao = Selecionados();
        var pasta = selecao.FirstOrDefault(l => l.Item.EhPasta);
        if (pasta is not null && selecao.Count == 1)
        {
            Navegar(pasta.Caminho);
            return;
        }
        foreach (var arquivo in selecao.Where(l => !l.Item.EhPasta).Take(15))
            MostrarErroSe(Shell.Abrir(arquivo.Caminho));
    }

    private void Lista_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is LinhaArquivo linha)
        {
            e.Handled = true;
            Abrir(linha);
        }
    }

    private void Lista_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            AbrirSelecionados();
        }
    }

    // ---------- Atalhos ----------

    private void Atalho_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        var tecla = sender.Key;
        var alt = sender.Modifiers.HasFlag(VirtualKeyModifiers.Menu);
        var digitando = FocusManager.GetFocusedElement(XamlRoot) is TextBox;

        // Enquanto digita no endereço ou na busca, Ctrl+C, Delete etc. são do campo de texto.
        if (digitando && !alt && tecla is not (VirtualKey.F5 or VirtualKey.L or VirtualKey.F))
            return;

        args.Handled = true;
        switch (tecla)
        {
            case VirtualKey.C: _ = ParaAreaAsync(recortar: false); break;
            case VirtualKey.X: _ = ParaAreaAsync(recortar: true); break;
            case VirtualKey.V: _ = ColarAsync(); break;
            case VirtualKey.N: _ = NovaPastaAsync(); break;
            case VirtualKey.Delete: _ = ExcluirAsync(); break;
            case VirtualKey.F2: _ = RenomearAsync(); break;
            case VirtualKey.F5: _ = CarregarAsync(SelecionadosCaminhos()); break;
            case VirtualKey.Back: Subir(); break;
            case VirtualKey.Left: Voltar(); break;
            case VirtualKey.Right: Avancar(); break;
            case VirtualKey.Up: Subir(); break;
            case VirtualKey.Enter: Propriedades(); break;
            case VirtualKey.L:
                CampoEndereco.Focus(FocusState.Keyboard);
                CampoEndereco.SelectAll();
                break;
            case VirtualKey.F:
                CampoBusca.Focus(FocusState.Keyboard);
                CampoBusca.SelectAll();
                break;
            default:
                args.Handled = false;
                break;
        }
    }

    // ---------- Comandos ----------

    private void NovaPasta_Click(object sender, RoutedEventArgs e) => _ = NovaPastaAsync();
    private void Recortar_Click(object sender, RoutedEventArgs e) => _ = ParaAreaAsync(recortar: true);
    private void Copiar_Click(object sender, RoutedEventArgs e) => _ = ParaAreaAsync(recortar: false);
    private void Colar_Click(object sender, RoutedEventArgs e) => _ = ColarAsync();
    private void Renomear_Click(object sender, RoutedEventArgs e) => _ = RenomearAsync();
    private void Excluir_Click(object sender, RoutedEventArgs e) => _ = ExcluirAsync();
    private void Propriedades_Click(object sender, RoutedEventArgs e) => Propriedades();
    private void CopiarCaminho_Click(object sender, RoutedEventArgs e) => CopiarCaminho();
    private void AbrirExplorador_Click(object sender, RoutedEventArgs e) =>
        MostrarErroSe(Shell.MostrarNoExplorador(Selecionados() is [var unico] ? unico.Caminho : Caminho));

    private void Favorito_Click(object sender, RoutedEventArgs e) => AlternarFavorito(Caminho);

    private void Ocultos_Click(object sender, RoutedEventArgs e)
    {
        Prefs.Dados.MostrarOcultos = BotaoOcultos.IsChecked == true;
        SalvarPreferencias();
        if (_modoBusca)
            _ = AplicarBuscaAsync();
        else
            _ = CarregarAsync(SelecionadosCaminhos());
    }

    private void AlternarFavorito(string pasta)
    {
        try
        {
            if (Prefs.EhFavorito(pasta))
                Prefs.RemoverFavorito(pasta);
            else
                Prefs.AdicionarFavorito(pasta);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MostrarErro("Não foi possível salvar os favoritos: " + e.Message);
        }
        AtualizarBotoes();
    }

    private async Task ParaAreaAsync(bool recortar)
    {
        if (EmComputador)
            return;
        var caminhos = SelecionadosCaminhos();
        if (caminhos.Count == 0)
            return;
        var erro = await AreaTransferencia.ColocarAsync(caminhos, recortar);
        if (erro is not null)
        {
            MostrarErro(erro);
            return;
        }
        var quantos = caminhos.Count == 1 ? "1 item" : $"{caminhos.Count} itens";
        Status.Text = recortar ? $"{quantos} recortado(s). Vá até outra pasta e cole com Ctrl+V." : $"{quantos} copiado(s).";
    }

    private async Task ColarAsync()
    {
        if (EmComputador || _modoBusca)
            return;
        var conteudo = await AreaTransferencia.LerAsync();
        if (conteudo is null)
        {
            Status.Text = "Não há arquivos copiados para colar.";
            return;
        }
        if (await TransferirAsync(conteudo.Caminhos, Caminho, conteudo.Recortar) && conteudo.Recortar)
            AreaTransferencia.Limpar();
    }

    /// <summary>Copia ou move para "destino". Devolve true se deu certo.</summary>
    private async Task<bool> TransferirAsync(IReadOnlyList<string> origem, string destino, bool mover)
    {
        var problema = origem.FirstOrDefault(o => Directory.Exists(o) && Nomes.EstaDentroDe(destino, o));
        if (problema is not null)
        {
            MostrarErro($"Não dá pra {(mover ? "mover" : "copiar")} \"{Path.GetFileName(problema)}\" para dentro dela mesma.");
            return false;
        }
        var resultado = mover
            ? await Shell.MoverAsync(_janela.Handle, origem, destino)
            : await Shell.CopiarAsync(_janela.Handle, origem, destino);
        if (resultado.Erro is not null)
            MostrarErro(resultado.Erro);
        AgendarRecarga();
        return resultado.Ok;
    }

    private async Task ExcluirAsync()
    {
        if (EmComputador)
            return;
        var selecao = Selecionados();
        if (selecao.Count == 0)
            return;

        var oQue = selecao.Count == 1 ? $"\"{selecao[0].Nome}\" vai para a Lixeira." : $"{selecao.Count} itens vão para a Lixeira.";
        var dialogo = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = selecao.Count == 1 ? "Mover para a Lixeira?" : $"Mover {selecao.Count} itens para a Lixeira?",
            Content = oQue + " Dá pra recuperar pela Lixeira do Windows.",
            PrimaryButtonText = "Mover para a Lixeira",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Close,
            PrimaryButtonStyle = Application.Current.Resources.TryGetValue("BotaoPerigo", out var estilo) ? estilo as Style : null,
        };
        if (await dialogo.ShowAsync() != ContentDialogResult.Primary)
            return;

        var resultado = await Shell.ParaLixeiraAsync(_janela.Handle, selecao.Select(l => l.Caminho).ToList());
        if (resultado.Erro is not null)
            MostrarErro(resultado.Erro);
        AgendarRecarga();
    }

    private async Task NovaPastaAsync()
    {
        if (EmComputador || _modoBusca)
            return;
        string caminho;
        try
        {
            caminho = Path.Combine(Caminho, Nomes.ProximoLivre(Caminho, "Nova pasta"));
            Directory.CreateDirectory(caminho);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MostrarErro("Não foi possível criar a pasta: " + e.Message);
            return;
        }
        await CarregarAsync([caminho]);
        if (_linhas.FirstOrDefault(l => Igual(l.Caminho, caminho)) is { } linha)
            await RenomearAsync(linha);
    }

    private Task RenomearAsync() =>
        Selecionados() is [var unica] && !EmComputador ? RenomearAsync(unica) : Task.CompletedTask;

    private async Task RenomearAsync(LinhaArquivo linha)
    {
        var campo = new TextBox { Text = linha.Nome, IsSpellCheckEnabled = false };
        var erro = new TextBlock
        {
            Foreground = Application.Current.Resources.TryGetValue("SystemFillColorCriticalBrush", out var vermelho) && vermelho is Microsoft.UI.Xaml.Media.Brush pincel
                ? pincel
                : new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(255, 0xC4, 0x2B, 0x1C)),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };
        campo.Loaded += (_, _) =>
        {
            // Seleciona só o nome, sem a extensão, como o Explorador.
            var semExtensao = linha.Item.EhPasta ? linha.Nome.Length : Path.GetFileNameWithoutExtension(linha.Nome).Length;
            campo.Focus(FocusState.Programmatic);
            campo.Select(0, semExtensao);
        };
        var painel = new StackPanel { Spacing = 8 };
        painel.Children.Add(campo);
        painel.Children.Add(erro);

        var dialogo = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = linha.Item.EhPasta ? "Renomear pasta" : "Renomear arquivo",
            Content = painel,
            PrimaryButtonText = "Renomear",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
        };
        var pasta = Path.GetDirectoryName(linha.Caminho)!;
        dialogo.PrimaryButtonClick += (_, args) =>
        {
            var novo = campo.Text.Trim();
            var problema = Nomes.Validar(novo);
            if (problema is null && !string.Equals(novo, linha.Nome, StringComparison.OrdinalIgnoreCase)
                && (File.Exists(Path.Combine(pasta, novo)) || Directory.Exists(Path.Combine(pasta, novo))))
                problema = "Já existe um item com esse nome aqui.";
            if (problema is not null)
            {
                erro.Text = problema;
                erro.Visibility = Visibility.Visible;
                args.Cancel = true;
            }
        };

        if (await dialogo.ShowAsync() != ContentDialogResult.Primary)
            return;
        var nome = campo.Text.Trim();
        if (string.Equals(nome, linha.Nome, StringComparison.Ordinal))
            return;

        var resultado = await Shell.RenomearAsync(_janela.Handle, linha.Caminho, nome);
        if (resultado.Erro is not null)
            MostrarErro(resultado.Erro);
        await CarregarAsync([Path.Combine(pasta, nome)]);
    }

    private void Propriedades()
    {
        var alvo = Selecionados() is [var unico] ? unico.Caminho : EmComputador ? null : Caminho;
        if (alvo is not null)
            MostrarErroSe(Shell.Propriedades(_janela.Handle, alvo));
    }

    private void CopiarCaminho()
    {
        var caminhos = Selecionados().Select(l => l.Caminho).ToList();
        if (caminhos.Count == 0 && !EmComputador)
            caminhos.Add(Caminho);
        if (caminhos.Count == 0)
            return;
        var pacote = new DataPackage();
        pacote.SetText(string.Join(Environment.NewLine, caminhos));
        Clipboard.SetContent(pacote);
        Status.Text = caminhos.Count == 1 ? "Caminho copiado." : "Caminhos copiados.";
    }

    // ---------- Menu do botão direito ----------

    private void Lista_ContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        var alvo = (e.OriginalSource as FrameworkElement)?.DataContext as LinhaArquivo;
        if (alvo is null)
            Lista.SelectedItems.Clear();
        else if (!Lista.SelectedItems.Contains(alvo))
        {
            Lista.SelectedItems.Clear();
            Lista.SelectedItems.Add(alvo);
        }

        var menu = MontarMenu();
        if (e.TryGetPosition(Lista, out var ponto))
            menu.ShowAt(Lista, new FlyoutShowOptions { Position = ponto });
        else
            menu.ShowAt(Lista);
        e.Handled = true;
    }

    private MenuFlyout MontarMenu()
    {
        var menu = new MenuFlyout();
        var selecao = Selecionados();

        void Item(string texto, string glifo, Action acao, string? atalho = null, bool habilitado = true)
        {
            var item = new MenuFlyoutItem { Text = texto, Icon = new FontIcon { Glyph = glifo }, IsEnabled = habilitado };
            if (atalho is not null)
                item.KeyboardAcceleratorTextOverride = atalho;
            item.Click += (_, _) => acao();
            menu.Items.Add(item);
        }
        void Separador() => menu.Items.Add(new MenuFlyoutSeparator());

        if (selecao.Count > 0)
        {
            var unico = selecao.Count == 1 ? selecao[0] : null;
            Item("Abrir", "\uE8E5", AbrirSelecionados, "Enter");
            if (unico is { Item.EhPasta: true })
                Item("Abrir em nova aba", "\uE8A7", () => PedirNovaAba?.Invoke(this, unico.Caminho));
            if (unico is { Item.EhPasta: false })
                Item("Abrir com...", "\uE7AC", () => MostrarErroSe(Shell.AbrirCom(_janela.Handle, unico.Caminho)));
            if (_modoBusca && unico is not null)
                Item("Abrir local", "\uE838", () => Navegar(unico.Item.PastaPai, selecionar: unico.Caminho));

            if (!EmComputador)
            {
                Separador();
                Item("Recortar", "\uE8C6", () => _ = ParaAreaAsync(recortar: true), "Ctrl+X");
                Item("Copiar", "\uE8C8", () => _ = ParaAreaAsync(recortar: false), "Ctrl+C");
                Item("Renomear", "\uE8AC", () => _ = RenomearAsync(), "F2", unico is not null);
                Item("Excluir", "\uE74D", () => _ = ExcluirAsync(), "Del");
            }

            Separador();
            Item("Copiar caminho", "\uE8C8", CopiarCaminho);
            if (unico is { Item.EhPasta: true })
                Item(Prefs.EhFavorito(unico.Caminho) ? "Remover dos favoritos" : "Adicionar aos favoritos", "\uE734", () => AlternarFavorito(unico.Caminho));
            Item("Propriedades", "\uE946", Propriedades, "Alt+Enter", unico is not null);
        }
        else if (!EmComputador)
        {
            Item("Nova pasta", "\uE8F4", () => _ = NovaPastaAsync(), "Ctrl+Shift+N", !_modoBusca);
            Item("Colar", "\uE77F", () => _ = ColarAsync(), "Ctrl+V", !_modoBusca && AreaTransferencia.TemArquivos());
            Separador();
            Item("Atualizar", "\uE72C", () => _ = CarregarAsync(), "F5");
            Item("Abrir no Explorador", "\uE838", () => MostrarErroSe(Shell.MostrarNoExplorador(Caminho)));
            Item(Prefs.EhFavorito(Caminho) ? "Remover dos favoritos" : "Adicionar aos favoritos", "\uE734", () => AlternarFavorito(Caminho));
            Item("Propriedades", "\uE946", Propriedades, "Alt+Enter");
        }
        else
        {
            Item("Atualizar", "\uE72C", () => _ = CarregarAsync(), "F5");
        }
        return menu;
    }

    // ---------- Arrastar e soltar (funciona com o Explorador nos dois sentidos) ----------

    private void Lista_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
    {
        if (EmComputador)
        {
            e.Cancel = true;
            return;
        }
        var caminhos = e.Items.OfType<LinhaArquivo>().Select(l => l.Caminho).ToList();
        try
        {
            // Roda fora da thread da interface para não travar esperando o Windows.
            var itens = Task.Run(() => AreaTransferencia.ParaItensAsync(caminhos)).GetAwaiter().GetResult();
            e.Data.SetStorageItems(itens);
            e.Data.RequestedOperation = DataPackageOperation.Copy | DataPackageOperation.Move;
        }
        catch (Exception erro)
        {
            Diagnostico.Registrar("arrastar", erro);
            e.Cancel = true;
        }
    }

    private async void Lista_DragEnter(object sender, DragEventArgs e)
    {
        _soltando = null;
        if (EmComputador || _modoBusca || !e.DataView.Contains(StandardDataFormats.StorageItems))
            return;
        var adiar = e.GetDeferral();
        try
        {
            var itens = await e.DataView.GetStorageItemsAsync();
            _soltando = itens.Select(i => i.Path).Where(p => !string.IsNullOrEmpty(p)).ToList();
        }
        catch (Exception erro)
        {
            Diagnostico.Registrar("soltar (ler itens)", erro);
        }
        finally
        {
            adiar.Complete();
        }
    }

    private void Lista_DragLeave(object sender, DragEventArgs e)
    {
        // _soltando continua até o Drop; é refeito no próximo DragEnter.
    }

    private string DestinoDoSoltar(DragEventArgs e) =>
        (e.OriginalSource as FrameworkElement)?.DataContext is LinhaArquivo { Item.EhPasta: true } pasta
        && _soltando is not null && !_soltando.Contains(pasta.Caminho, StringComparer.OrdinalIgnoreCase)
            ? pasta.Caminho
            : Caminho;

    private void Lista_DragOver(object sender, DragEventArgs e)
    {
        if (_soltando is not { Count: > 0 } origem)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }
        var destino = DestinoDoSoltar(e);
        if (origem.All(o => Igual(Path.GetDirectoryName(o), destino)))
        {
            e.AcceptedOperation = DataPackageOperation.None; // já está aqui
            return;
        }
        var mover = e.Modifiers.HasFlag(DragDropModifiers.Shift)
            || (!e.Modifiers.HasFlag(DragDropModifiers.Control) && Shell.MesmaUnidade(origem[0], destino));
        e.AcceptedOperation = mover ? DataPackageOperation.Move : DataPackageOperation.Copy;
        var nomeDestino = Path.GetFileName(Path.TrimEndingDirectorySeparator(destino)) is { Length: > 0 } n ? n : destino;
        e.DragUIOverride.Caption = (mover ? "Mover para " : "Copiar para ") + nomeDestino;
    }

    private async void Lista_Drop(object sender, DragEventArgs e)
    {
        var origem = _soltando;
        _soltando = null;
        if (origem is not { Count: > 0 } || e.AcceptedOperation == DataPackageOperation.None)
            return;
        var destino = DestinoDoSoltar(e);
        await TransferirAsync(origem, destino, e.AcceptedOperation.HasFlag(DataPackageOperation.Move));
    }

    // ---------- Mensagens ----------

    private void MostrarErro(string mensagem)
    {
        Aviso.Severity = InfoBarSeverity.Error;
        Aviso.Title = "";
        Aviso.Message = mensagem;
        Aviso.IsOpen = true;
    }

    private void MostrarErroSe(string? mensagem)
    {
        if (mensagem is not null)
            MostrarErro(mensagem);
    }

    private void SalvarPreferencias()
    {
        try
        {
            Prefs.Salvar();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Diagnostico.Registrar("salvar preferências", e);
        }
    }

    private static bool Igual(string? a, string? b) =>
        a is not null && b is not null
        && string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        _vigia?.Dispose();
        _vigia = null;
        _busca?.Cancel();
        _recarga.Stop();
        _atrasoBusca.Stop();
    }
}
