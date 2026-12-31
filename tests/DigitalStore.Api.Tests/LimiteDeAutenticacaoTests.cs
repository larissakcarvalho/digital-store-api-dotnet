using System.Text;
using DigitalStore.Api.Services;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace DigitalStore.Api.Tests;

// Prova o teto de tentativas sem passar pela API inteira: a 11ª
// tentativa de login na mesma conta (janela de 15min, teto 10) é 429
// com Retry-After, e as 10 primeiras seguem para o próximo middleware.
public class LimiteDeAutenticacaoTests
{
    [Fact]
    public async Task DecimaPrimeiraTentativaNaMesmaContaEh429()
    {
        var seguiram = 0;
        var limite = new LimiteDeAutenticacao(_ =>
        {
            seguiram++;
            return Task.CompletedTask;
        });

        HttpContext ultimo = null!;
        for (var tentativa = 1; tentativa <= 11; tentativa++)
        {
            var contexto = new DefaultHttpContext();
            contexto.Request.Method = "POST";
            contexto.Request.Path = "/auth/login";
            contexto.Connection.RemoteIpAddress =
                System.Net.IPAddress.Parse("203.0.113.10");
            var corpo = Encoding.UTF8.GetBytes(
                "{\"email\":\"alvo@exemplo.com\",\"senha\":\"errada123\"}");
            contexto.Request.Body = new MemoryStream(corpo);
            contexto.Response.Body = new MemoryStream();
            await limite.InvokeAsync(contexto);
            ultimo = contexto;
        }

        Assert.Equal(10, seguiram);
        Assert.Equal(429, ultimo.Response.StatusCode);
        Assert.True(ultimo.Response.Headers.ContainsKey("Retry-After"));
    }
}
