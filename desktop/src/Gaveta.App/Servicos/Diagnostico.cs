using Gaveta.Core;

namespace Gaveta.App.Servicos;

/// <summary>Grava erros inesperados num log local (%LOCALAPPDATA%\Gaveta\erros.log). Nada é enviado.</summary>
public static class Diagnostico
{
    public static void Registrar(string contexto, Exception? erro)
    {
        try
        {
            Directory.CreateDirectory(Configuracao.PastaDados);
            var arquivo = Path.Combine(Configuracao.PastaDados, "erros.log");
            if (File.Exists(arquivo) && new FileInfo(arquivo).Length > 1_000_000)
                File.Delete(arquivo);
            File.AppendAllText(arquivo, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {contexto}: {erro}\n");
        }
        catch
        {
            // o log nunca pode derrubar o app
        }
    }
}
