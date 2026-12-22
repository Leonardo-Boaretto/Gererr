using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gaveta.Core.Licenciamento;

public sealed record ResultadoAtivacao(bool Sucesso, string? Licenca, string? Erro)
{
    public static ResultadoAtivacao Ok(string licenca) => new(true, licenca, null);
    public static ResultadoAtivacao Falha(string erro) => new(false, null, erro);
}

/// <summary>Fala com o site uma única vez: manda a chave e o hash do dispositivo, recebe a licença assinada.</summary>
public sealed class ClienteAtivacao(HttpClient http, string urlAtivacao)
{
    public async Task<ResultadoAtivacao> AtivarAsync(string chave, string dispositivo, CancellationToken cancelar = default)
    {
        HttpResponseMessage resposta;
        try
        {
            resposta = await http.PostAsJsonAsync(urlAtivacao, new PedidoAtivacao(chave, dispositivo), cancelar);
        }
        catch (HttpRequestException)
        {
            return ResultadoAtivacao.Falha("Sem conexão com o servidor. Confira sua internet e tente de novo.");
        }
        catch (TaskCanceledException) when (!cancelar.IsCancellationRequested)
        {
            return ResultadoAtivacao.Falha("O servidor demorou para responder. Tente de novo em instantes.");
        }

        using (resposta)
        {
            RespostaAtivacao? corpo = null;
            try
            {
                corpo = await resposta.Content.ReadFromJsonAsync<RespostaAtivacao>(cancelar);
            }
            catch (JsonException)
            {
            }

            if (resposta.IsSuccessStatusCode && !string.IsNullOrEmpty(corpo?.Licenca))
                return ResultadoAtivacao.Ok(corpo.Licenca);

            return ResultadoAtivacao.Falha(corpo?.Erro ?? $"O servidor recusou a ativação (erro {(int)resposta.StatusCode}). Tente de novo mais tarde.");
        }
    }

    private sealed record PedidoAtivacao(
        [property: JsonPropertyName("chave")] string Chave,
        [property: JsonPropertyName("dispositivo")] string Dispositivo);

    private sealed record RespostaAtivacao(
        [property: JsonPropertyName("licenca")] string? Licenca,
        [property: JsonPropertyName("erro")] string? Erro);
}
