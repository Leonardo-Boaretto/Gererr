using Gaveta.Core;
using Velopack;

namespace Gaveta.App.Servicos;

/// <summary>Procura atualização só quando o usuário pede (o app não se conecta sozinho).</summary>
public static class Atualizador
{
    public static string VersaoAtual =>
        typeof(Atualizador).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    public static async Task<string> ProcurarEInstalarAsync(Func<string, Task<bool>> confirmar)
    {
        try
        {
            var gerenciador = new UpdateManager(Configuracao.UrlAtualizacoes);
            if (!gerenciador.IsInstalled)
                return "Atualizações só funcionam na versão instalada pelo instalador.";

            var novidade = await gerenciador.CheckForUpdatesAsync();
            if (novidade is null)
                return $"Você já está na versão mais recente ({VersaoAtual}).";

            var versao = novidade.TargetFullRelease.Version.ToString();
            if (!await confirmar(versao))
                return "Atualização adiada.";

            await gerenciador.DownloadUpdatesAsync(novidade);
            gerenciador.ApplyUpdatesAndRestart(novidade);
            return "Reiniciando para atualizar...";
        }
        catch (Exception e)
        {
            Diagnostico.Registrar("atualização", e);
            return "Não foi possível procurar atualizações agora. Confira sua internet e tente de novo.";
        }
    }
}
