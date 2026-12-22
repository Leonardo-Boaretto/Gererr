using Gaveta.Core;
using Gaveta.Core.Licenciamento;

namespace Gaveta.App.Servicos;

public enum EstadoInicial
{
    /// <summary>Licença válida para este computador.</summary>
    Ativado,
    /// <summary>Precisa ativar (sem licença, ou licença de outro Windows).</summary>
    PrecisaAtivar,
    /// <summary>A chave pública ainda não foi colada em ChavePublica.cs: só acontece antes de configurar a venda.</summary>
    NaoConfigurado,
}

/// <summary>Monta o ServicoLicenca do Core com os dados deste computador.</summary>
public sealed class Licenciamento
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public ServicoLicenca? Servico { get; }
    public EstadoInicial Estado { get; private set; }
    public DadosLicenca? Dados { get; private set; }
    public string? ErroIdentificacao { get; }

    public Licenciamento()
    {
        if (ChavePublica.Base64.StartsWith("COLE_", StringComparison.Ordinal))
        {
            Estado = EstadoInicial.NaoConfigurado;
            return;
        }

        string dispositivo;
        try
        {
            dispositivo = Dispositivo.HashDesteComputador();
        }
        catch (Exception e)
        {
            Diagnostico.Registrar("identificar computador", e);
            ErroIdentificacao = "Não foi possível identificar este computador. Tente abrir o Gaveta de novo; se continuar, fale com o suporte.";
            Estado = EstadoInicial.PrecisaAtivar;
            return;
        }

        Servico = new ServicoLicenca(
            new VerificadorLicenca(ChavePublica.Base64),
            new ClienteAtivacao(Http, Configuracao.UrlAtivacao),
            Path.Combine(Configuracao.PastaDados, "licenca.lic"),
            dispositivo);

        var r = Servico.VerificarSalva();
        Estado = r.Valida ? EstadoInicial.Ativado : EstadoInicial.PrecisaAtivar;
        Dados = r.Dados;
    }

    public async Task<ResultadoAtivacao> AtivarAsync(string chave)
    {
        if (Servico is null)
            return ResultadoAtivacao.Falha(ErroIdentificacao ?? "Ativação indisponível.");
        var r = await Servico.AtivarAsync(chave);
        if (r.Sucesso)
        {
            Estado = EstadoInicial.Ativado;
            Dados = Servico.VerificarSalva().Dados;
        }
        return r;
    }
}
