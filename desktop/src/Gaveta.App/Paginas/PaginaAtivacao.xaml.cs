using Gaveta.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Gaveta.App.Paginas;

public sealed partial class PaginaAtivacao : UserControl
{
    private readonly JanelaPrincipal _janela;

    public PaginaAtivacao(JanelaPrincipal janela)
    {
        _janela = janela;
        InitializeComponent();
        LinkLoja.NavigateUri = new Uri(Configuracao.UrlLoja);

        if (janela.Licenca.ErroIdentificacao is { } erro)
            MostrarErro(erro);
        else if (janela.Licenca.Dados is not null)
            // Havia uma licença, mas de outro Windows (o computador foi formatado ou o arquivo foi copiado).
            MostrarErro("A licença salva é de outra instalação do Windows. Pela regra da licença, ela não vale neste computador.");

        Loaded += (_, _) => CampoChave.Focus(FocusState.Programmatic);
    }

    private void CampoChave_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            Ativar_Click(sender, e);
        }
    }

    private async void Ativar_Click(object sender, RoutedEventArgs e)
    {
        if (!BotaoAtivar.IsEnabled)
            return;
        Aviso.IsOpen = false;
        Ocupado(true);
        try
        {
            var resultado = await _janela.Licenca.AtivarAsync(CampoChave.Text);
            if (resultado.Sucesso)
            {
                _janela.MostrarArquivos();
                return;
            }
            MostrarErro(resultado.Erro ?? "Não foi possível ativar.");
        }
        catch (Exception erro)
        {
            Servicos.Diagnostico.Registrar("ativação", erro);
            MostrarErro("Algo deu errado na ativação. Tente de novo.");
        }
        finally
        {
            Ocupado(false);
        }
    }

    private void Ocupado(bool sim)
    {
        BotaoAtivar.IsEnabled = !sim;
        CampoChave.IsEnabled = !sim;
        Carregando.IsActive = sim;
        Carregando.Visibility = sim ? Visibility.Visible : Visibility.Collapsed;
        TextoBotao.Text = sim ? "Ativando..." : "Ativar";
    }

    private void MostrarErro(string mensagem)
    {
        Aviso.Message = mensagem;
        Aviso.IsOpen = true;
    }
}
