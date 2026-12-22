using Gaveta.App.Servicos;
using Microsoft.UI.Xaml;

namespace Gaveta.App;

public partial class App : Application
{
    private JanelaPrincipal? _janela;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => Diagnostico.Registrar("erro não tratado", e.Exception);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _janela = new JanelaPrincipal();
        _janela.Activate();
    }
}
