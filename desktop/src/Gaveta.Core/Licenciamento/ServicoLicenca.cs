namespace Gaveta.Core.Licenciamento;

/// <summary>Junta tudo: lê a licença salva, confere, e ativa uma chave nova quando precisa.</summary>
public sealed class ServicoLicenca(VerificadorLicenca verificador, ClienteAtivacao cliente, string arquivoLicenca, string dispositivo)
{
    public ResultadoVerificacao VerificarSalva()
    {
        string? token = File.Exists(arquivoLicenca) ? File.ReadAllText(arquivoLicenca) : null;
        return verificador.Verificar(token, dispositivo);
    }

    public async Task<ResultadoAtivacao> AtivarAsync(string chaveDigitada, CancellationToken cancelar = default)
    {
        var chave = FormatoChave.Normalizar(chaveDigitada);
        if (chave is null)
            return ResultadoAtivacao.Falha("A chave tem 20 caracteres, no formato XXXXX-XXXXX-XXXXX-XXXXX.");

        var resultado = await cliente.AtivarAsync(chave, dispositivo, cancelar);
        if (!resultado.Sucesso)
            return resultado;

        // Nunca grava algo que o próprio app não aceitaria na próxima abertura.
        var conferida = verificador.Verificar(resultado.Licenca, dispositivo);
        if (!conferida.Valida)
            return ResultadoAtivacao.Falha("A licença recebida não confere com este computador. Fale com o suporte.");

        Directory.CreateDirectory(Path.GetDirectoryName(arquivoLicenca)!);
        File.WriteAllText(arquivoLicenca, resultado.Licenca);
        return resultado;
    }
}

/// <summary>Mesmas regras do Chave::normalizar do site (base32 de Crockford, 20 caracteres).</summary>
public static class FormatoChave
{
    private const string Alfabeto = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static string? Normalizar(string? entrada)
    {
        if (entrada is null)
            return null;
        var limpa = new string(entrada.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray())
            .Replace('O', '0').Replace('I', '1').Replace('L', '1');
        if (limpa.Length != 20 || limpa.Any(c => !Alfabeto.Contains(c)))
            return null;
        return string.Join('-', Enumerable.Range(0, 4).Select(i => limpa.Substring(i * 5, 5)));
    }
}
