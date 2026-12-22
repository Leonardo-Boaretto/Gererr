using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Gaveta.App.Servicos;

/// <summary>
/// Copiar/recortar/colar pela área de transferência do Windows, no mesmo formato do Explorador:
/// dá pra copiar no Gaveta e colar no Explorador, e vice-versa.
/// </summary>
public static class AreaTransferencia
{
    public sealed record Conteudo(IReadOnlyList<string> Caminhos, bool Recortar);

    public static async Task<string?> ColocarAsync(IReadOnlyList<string> caminhos, bool recortar)
    {
        try
        {
            var pacote = new DataPackage { RequestedOperation = recortar ? DataPackageOperation.Move : DataPackageOperation.Copy };
            pacote.SetStorageItems(await ParaItensAsync(caminhos));
            pacote.SetText(string.Join(Environment.NewLine, caminhos));
            Clipboard.SetContent(pacote);
            return null;
        }
        catch (Exception e)
        {
            Diagnostico.Registrar("área de transferência", e);
            return "Não foi possível usar a área de transferência: " + e.Message;
        }
    }

    public static async Task<Conteudo?> LerAsync()
    {
        try
        {
            var visao = Clipboard.GetContent();
            if (!visao.Contains(StandardDataFormats.StorageItems))
                return null;
            var itens = await visao.GetStorageItemsAsync();
            var caminhos = itens.Select(i => i.Path).Where(p => !string.IsNullOrEmpty(p)).ToList();
            return caminhos.Count == 0 ? null : new Conteudo(caminhos, visao.RequestedOperation.HasFlag(DataPackageOperation.Move));
        }
        catch (Exception e)
        {
            Diagnostico.Registrar("ler área de transferência", e);
            return null;
        }
    }

    public static bool TemArquivos()
    {
        try
        {
            return Clipboard.GetContent().Contains(StandardDataFormats.StorageItems);
        }
        catch
        {
            return false;
        }
    }

    public static void Limpar()
    {
        try { Clipboard.Clear(); } catch { }
    }

    public static async Task<List<IStorageItem>> ParaItensAsync(IEnumerable<string> caminhos)
    {
        var itens = new List<IStorageItem>();
        foreach (var caminho in caminhos)
        {
            if (Directory.Exists(caminho))
                itens.Add(await StorageFolder.GetFolderFromPathAsync(caminho));
            else if (File.Exists(caminho))
                itens.Add(await StorageFile.GetFileFromPathAsync(caminho));
        }
        return itens;
    }
}
