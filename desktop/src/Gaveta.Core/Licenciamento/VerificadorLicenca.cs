using System.Text;
using System.Text.Json;
using NSec.Cryptography;

namespace Gaveta.Core.Licenciamento;

public enum SituacaoLicenca
{
    Valida,
    Ausente,
    Corrompida,
    AssinaturaInvalida,
    OutroDispositivo,
}

public sealed record DadosLicenca(int Licenca, string Dispositivo, DateTimeOffset AtivadaEm);

public sealed record ResultadoVerificacao(SituacaoLicenca Situacao, DadosLicenca? Dados = null)
{
    public bool Valida => Situacao == SituacaoLicenca.Valida;
}

/// <summary>
/// Confere, sem internet, o arquivo de licença emitido pelo site:
/// base64url(JSON) + "." + base64url(assinatura Ed25519 do primeiro trecho).
/// </summary>
public sealed class VerificadorLicenca
{
    private readonly PublicKey _chave;

    public VerificadorLicenca(string chavePublicaBase64)
    {
        _chave = PublicKey.Import(SignatureAlgorithm.Ed25519, Convert.FromBase64String(chavePublicaBase64), KeyBlobFormat.RawPublicKey);
    }

    public ResultadoVerificacao Verificar(string? token, string dispositivoEsperado)
    {
        if (string.IsNullOrWhiteSpace(token))
            return new(SituacaoLicenca.Ausente);

        var partes = token.Trim().Split('.');
        if (partes.Length != 2)
            return new(SituacaoLicenca.Corrompida);

        byte[] assinatura;
        byte[] json;
        try
        {
            assinatura = Base64Url.Decodificar(partes[1]);
            json = Base64Url.Decodificar(partes[0]);
        }
        catch (FormatException)
        {
            return new(SituacaoLicenca.Corrompida);
        }

        if (!SignatureAlgorithm.Ed25519.Verify(_chave, Encoding.ASCII.GetBytes(partes[0]), assinatura))
            return new(SituacaoLicenca.AssinaturaInvalida);

        DadosLicenca dados;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var raiz = doc.RootElement;
            if (raiz.GetProperty("v").GetInt32() != 1 || raiz.GetProperty("produto").GetString() != "gaveta")
                return new(SituacaoLicenca.Corrompida);
            dados = new DadosLicenca(
                raiz.GetProperty("licenca").GetInt32(),
                raiz.GetProperty("dispositivo").GetString() ?? "",
                DateTimeOffset.Parse(raiz.GetProperty("ativada_em").GetString() ?? "", System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return new(SituacaoLicenca.Corrompida);
        }

        if (!string.Equals(dados.Dispositivo, dispositivoEsperado, StringComparison.Ordinal))
            return new(SituacaoLicenca.OutroDispositivo, dados);

        return new(SituacaoLicenca.Valida, dados);
    }
}

internal static class Base64Url
{
    public static byte[] Decodificar(string texto)
    {
        var s = texto.Replace('-', '+').Replace('_', '/');
        s = s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
        return Convert.FromBase64String(s);
    }
}
