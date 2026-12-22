using System.Net;
using System.Text;
using Gaveta.Core.Licenciamento;
using NSec.Cryptography;

namespace Gaveta.Core.Tests;

public class LicencaTests
{
    // Gerados pelo código PHP do site (Licenca::assinar) com uma chave de teste fixa.
    // Se este teste quebrar, o app e o site pararam de concordar no formato.
    private const string ChavePublicaTeste = "6kpsY+KcUgq+9VB7Ey7F+ZVHdq6+vnuSQh7qaRRG0iw=";
    private const string LicencaDoPhp =
        "eyJ2IjoxLCJwcm9kdXRvIjoiZ2F2ZXRhIiwibGljZW5jYSI6NDIsImRpc3Bvc2l0aXZvIjoiMTExNGU2NjIzMWRmZjU2NzliY2ZjZTQ5NzBlMDBlNjZkYjY2M2ZlOWZlZjZhYTQ3NDJmZTdkYmQxMGZmNjc0MiIsImF0aXZhZGFfZW0iOiIyMDI2LTEyLTIyVDE1OjMwOjAwWiJ9"
        + ".Pg8xtc_f6pImqN9ojzkgVHlWLIS44sECjnsqKxbTMetCgz1Yf2qqb8dTlNWeCyv3N-fM9Aq10KiImFbFLtlqAQ";
    private const string MachineGuidTeste = "4C4C4544-0042-3510-8051-B4C04F4E3332";

    private static readonly string DispositivoTeste = Dispositivo.CalcularHash(MachineGuidTeste);
    private readonly VerificadorLicenca _verificador = new(ChavePublicaTeste);

    [Fact]
    public void Hash_do_dispositivo_igual_ao_do_php()
    {
        Assert.Equal("1114e66231dff5679bcfce4970e00e66db663fe9fef6aa4742fe7dbd10ff6742", DispositivoTeste);
        Assert.Equal(DispositivoTeste, Dispositivo.CalcularHash("  4c4c4544-0042-3510-8051-b4c04f4e3332 "));
    }

    [Fact]
    public void Aceita_licenca_assinada_pelo_site()
    {
        var r = _verificador.Verificar(LicencaDoPhp, DispositivoTeste);
        Assert.Equal(SituacaoLicenca.Valida, r.Situacao);
        Assert.Equal(42, r.Dados!.Licenca);
        Assert.Equal(new DateTimeOffset(2026, 12, 22, 15, 30, 0, TimeSpan.Zero), r.Dados.AtivadaEm);
    }

    [Fact]
    public void Recusa_licenca_de_outro_computador()
    {
        var r = _verificador.Verificar(LicencaDoPhp, Dispositivo.CalcularHash("outro-guid"));
        Assert.Equal(SituacaoLicenca.OutroDispositivo, r.Situacao);
    }

    [Fact]
    public void Recusa_licenca_com_dados_alterados()
    {
        // Troca o número da licença no JSON e mantém a assinatura antiga.
        var partes = LicencaDoPhp.Split('.');
        var json = Encoding.UTF8.GetString(Base64Url.Decodificar(partes[0])).Replace("42", "43");
        var adulterada = Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_') + "." + partes[1];
        Assert.Equal(SituacaoLicenca.AssinaturaInvalida, _verificador.Verificar(adulterada, DispositivoTeste).Situacao);
    }

    [Fact]
    public void Recusa_licenca_assinada_por_outra_chave()
    {
        using var outra = Key.Create(SignatureAlgorithm.Ed25519, new KeyCreationParameters { ExportPolicy = KeyExportPolicies.AllowPlaintextExport });
        var publica = Convert.ToBase64String(outra.PublicKey.Export(KeyBlobFormat.RawPublicKey));
        Assert.Equal(SituacaoLicenca.AssinaturaInvalida, new VerificadorLicenca(publica).Verificar(LicencaDoPhp, DispositivoTeste).Situacao);
    }

    [Theory]
    [InlineData(null, SituacaoLicenca.Ausente)]
    [InlineData("   ", SituacaoLicenca.Ausente)]
    [InlineData("sem-ponto", SituacaoLicenca.Corrompida)]
    [InlineData("a.b.c", SituacaoLicenca.Corrompida)]
    [InlineData("!!!.???", SituacaoLicenca.Corrompida)]
    public void Recusa_lixo(string? token, SituacaoLicenca esperado)
    {
        Assert.Equal(esperado, _verificador.Verificar(token, DispositivoTeste).Situacao);
    }

    [Theory]
    [InlineData("7k2qx-m9wbd-4htne-r8pzc", "7K2QX-M9WBD-4HTNE-R8PZC")]
    [InlineData("7K2QXM9WBD4HTNER8PZC", "7K2QX-M9WBD-4HTNE-R8PZC")]
    [InlineData(" 7K2QX M9WBD 4HTNE R8PZC ", "7K2QX-M9WBD-4HTNE-R8PZC")]
    [InlineData("OOOOO-IIIII-LLLLL-00000", "00000-11111-11111-00000")]
    [InlineData("7K2QX-M9WBD-4HTNE", null)]
    [InlineData("UUUUU-UUUUU-UUUUU-UUUUU", null)]
    [InlineData("", null)]
    public void Normaliza_chave_como_o_site(string entrada, string? esperado)
    {
        Assert.Equal(esperado, FormatoChave.Normalizar(entrada));
    }

    [Fact]
    public async Task Ativacao_grava_licenca_valida()
    {
        var arquivo = Path.Combine(Path.GetTempPath(), "gaveta-teste-" + Guid.NewGuid(), "licenca.lic");
        var servico = Servico(arquivo, HttpStatusCode.OK, $"{{\"licenca\":\"{LicencaDoPhp}\"}}");

        Assert.Equal(SituacaoLicenca.Ausente, servico.VerificarSalva().Situacao);
        var r = await servico.AtivarAsync("7k2qx m9wbd 4htne r8pzc", TestContext.Current.CancellationToken);

        Assert.True(r.Sucesso, r.Erro);
        Assert.True(servico.VerificarSalva().Valida);
    }

    [Fact]
    public async Task Ativacao_mostra_erro_do_servidor_e_nao_grava_nada()
    {
        var arquivo = Path.Combine(Path.GetTempPath(), "gaveta-teste-" + Guid.NewGuid(), "licenca.lic");
        var servico = Servico(arquivo, HttpStatusCode.Conflict, "{\"erro\":\"Esta chave já foi ativada em outro computador.\"}");

        var r = await servico.AtivarAsync("7K2QX-M9WBD-4HTNE-R8PZC", TestContext.Current.CancellationToken);

        Assert.False(r.Sucesso);
        Assert.Equal("Esta chave já foi ativada em outro computador.", r.Erro);
        Assert.False(File.Exists(arquivo));
    }

    [Fact]
    public async Task Ativacao_recusa_licenca_de_outro_dispositivo_vinda_do_servidor()
    {
        var arquivo = Path.Combine(Path.GetTempPath(), "gaveta-teste-" + Guid.NewGuid(), "licenca.lic");
        var servico = Servico(arquivo, HttpStatusCode.OK, $"{{\"licenca\":\"{LicencaDoPhp}\"}}", Dispositivo.CalcularHash("outro"));

        var r = await servico.AtivarAsync("7K2QX-M9WBD-4HTNE-R8PZC", TestContext.Current.CancellationToken);

        Assert.False(r.Sucesso);
        Assert.False(File.Exists(arquivo));
    }

    [Fact]
    public async Task Ativacao_sem_internet_explica_o_problema()
    {
        var http = new HttpClient(new HandlerFalso(_ => throw new HttpRequestException("sem rede")));
        var cliente = new ClienteAtivacao(http, "https://exemplo/api/ativar.php");
        var r = await cliente.AtivarAsync("7K2QX-M9WBD-4HTNE-R8PZC", DispositivoTeste, TestContext.Current.CancellationToken);
        Assert.Contains("Sem conexão", r.Erro);
    }

    [Fact]
    public async Task Ativacao_com_resposta_estranha_nao_quebra()
    {
        var http = new HttpClient(new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>erro</html>") }));
        var cliente = new ClienteAtivacao(http, "https://exemplo/api/ativar.php");
        var r = await cliente.AtivarAsync("7K2QX-M9WBD-4HTNE-R8PZC", DispositivoTeste, TestContext.Current.CancellationToken);
        Assert.False(r.Sucesso);
        Assert.Contains("502", r.Erro);
    }

    private ServicoLicenca Servico(string arquivo, HttpStatusCode status, string corpo, string? dispositivo = null)
    {
        var http = new HttpClient(new HandlerFalso(_ => new HttpResponseMessage(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") }));
        return new ServicoLicenca(_verificador, new ClienteAtivacao(http, "https://exemplo/api/ativar.php"), arquivo, dispositivo ?? DispositivoTeste);
    }

    private sealed class HandlerFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
