using System.Globalization;

namespace Gaveta.Core.Arquivos;

public static class Formatos
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly string[] Unidades = ["bytes", "KB", "MB", "GB", "TB"];

    /// <summary>1536 -> "1,5 KB"; usa base 1024, como o Explorador do Windows.</summary>
    public static string Tamanho(long bytes)
    {
        if (bytes < 1024)
            return bytes == 1 ? "1 byte" : $"{bytes} bytes";
        double valor = bytes;
        var unidade = 0;
        while (valor >= 1024 && unidade < Unidades.Length - 1)
        {
            valor /= 1024;
            unidade++;
        }
        var formato = valor >= 100 ? "0" : valor >= 10 ? "0.#" : "0.##";
        return valor.ToString(formato, PtBr) + " " + Unidades[unidade];
    }

    public static string Data(DateTime data) => data.ToString("dd/MM/yyyy HH:mm", PtBr);

    public static string ContagemItens(int total, int selecionados, long tamanhoSelecionado)
    {
        var texto = total == 1 ? "1 item" : $"{total.ToString("N0", PtBr)} itens";
        if (selecionados == 0)
            return texto;
        texto += selecionados == 1 ? " · 1 selecionado" : $" · {selecionados.ToString("N0", PtBr)} selecionados";
        return tamanhoSelecionado > 0 ? texto + $" ({Tamanho(tamanhoSelecionado)})" : texto;
    }
}
