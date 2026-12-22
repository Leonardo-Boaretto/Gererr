using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace Gaveta.App;

public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Precisa ser a primeira coisa: o instalador/atualizador chama o app com argumentos próprios.
        VelopackApp.Build().Run();

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(parametros =>
        {
            var contexto = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(contexto);
            _ = new App();
        });
    }
}
