using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using DigitalStore.Api.Models;

namespace DigitalStore.Api.Services;

// Limite de tentativas em cadastro e login (POST /auth/*) — o mesmo
// desenho da API Java e da API em Node: login 20/15min por IP e 10/15min
// por conta (e-mail do corpo), cadastro 10/h por IP. Sem limite, força
// bruta e credential stuffing só esbarravam no custo do BCrypt, que vira
// custo de CPU do servidor. Passou do teto: 429 com Retry-After, no
// envelope de erro da API.
//
// A contagem fica na memória do processo: com várias instâncias, cada
// uma conta separado (melhor esforço). Loja de verdade usaria contador
// compartilhado (Redis); aqui fecha o buraco sem serviço novo.
public class LimiteDeAutenticacao
{
    private readonly RequestDelegate _proximo;
    private readonly ConcurrentDictionary<string, (int Tentativas, DateTimeOffset VenceEm)>
        _janelas = new();

    public LimiteDeAutenticacao(RequestDelegate proximo) => _proximo = proximo;

    public async Task InvokeAsync(HttpContext contexto)
    {
        var caminho = contexto.Request.Path.Value ?? "";
        if (contexto.Request.Method != "POST"
            || !caminho.StartsWith("/auth/", StringComparison.Ordinal))
        {
            await _proximo(contexto);
            return;
        }

        // Corpo guardado em memória (JSON pequeno) para achar o e-mail da
        // chave por conta sem consumir o que o controller vai ler.
        contexto.Request.EnableBuffering();
        string corpo;
        using (var leitor = new StreamReader(
                   contexto.Request.Body, Encoding.UTF8, leaveOpen: true))
        {
            corpo = await leitor.ReadToEndAsync();
        }
        contexto.Request.Body.Position = 0;

        var login = caminho.EndsWith("/login", StringComparison.Ordinal);
        var ip = contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
        var espera = Registrar($"ip:{caminho}:{ip}",
            login ? 20 : 10, login ? TimeSpan.FromMinutes(15) : TimeSpan.FromHours(1));
        if (login)
        {
            var email = EmailDoCorpo(corpo);
            if (email.Length > 0)
                espera = Math.Max(espera,
                    Registrar($"conta:{email}", 10, TimeSpan.FromMinutes(15)));
        }

        if (espera > 0)
        {
            contexto.Response.StatusCode = 429;
            contexto.Response.Headers.RetryAfter = espera.ToString();
            contexto.Response.ContentType = "application/json";
            await contexto.Response.WriteAsJsonAsync(new ErroResposta(
                429, "Muitas tentativas. Tente novamente mais tarde.", DateTime.Now),
                new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });
            return;
        }
        await _proximo(contexto);
    }

    // Conta uma tentativa na janela da chave. Devolve 0 se pode seguir ou
    // os segundos até a janela vencer, se estourou o teto.
    private int Registrar(string chave, int maximo, TimeSpan janela)
    {
        var agora = DateTimeOffset.UtcNow;
        // Faxina oportunista: sem ela, chaves vencidas acumulariam para
        // sempre num processo longevo (um IP/e-mail por entrada).
        if (_janelas.Count > 10_000)
        {
            foreach (var entrada in _janelas.Where(e => e.Value.VenceEm < agora))
                _janelas.TryRemove(entrada.Key, out _);
        }
        var atual = _janelas.AddOrUpdate(chave,
            _ => (1, agora + janela),
            (_, existente) => existente.VenceEm < agora
                ? (1, agora + janela)
                : (existente.Tentativas + 1, existente.VenceEm));
        return atual.Tentativas > maximo
            ? Math.Max(1, (int)(atual.VenceEm - agora).TotalSeconds)
            : 0;
    }

    // E-mail normalizado do JSON, só para a chave do teto por conta.
    private static string EmailDoCorpo(string corpo)
    {
        try
        {
            using var documento = JsonDocument.Parse(corpo);
            return documento.RootElement.TryGetProperty("email", out var email)
                ? (email.GetString() ?? "").Trim().ToLowerInvariant()
                : "";
        }
        catch (JsonException)
        {
            return "";
        }
    }
}
