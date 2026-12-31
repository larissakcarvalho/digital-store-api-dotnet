using System.Security.Claims;
using System.Text.Json;
using DigitalStore.Api.Data;
using DigitalStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DigitalStore.Api.Services;

// Confere a conta no banco a cada requisição autenticada — igual ao
// FiltroDeAutenticacao da API Java. Sem isso, a autorização confiava só
// na claim "papel" do token: admin rebaixado ou excluído continuava
// escrevendo até o token expirar (24h). Aqui vale o estado atual do
// banco: conta que não existe mais é 401 e o papel é o do banco, não o
// que o token carregava quando foi emitido.
public class ConferirPapelNoBanco
{
    private readonly RequestDelegate _proximo;

    public ConferirPapelNoBanco(RequestDelegate proximo) => _proximo = proximo;

    public async Task InvokeAsync(HttpContext contexto, AppDbContext db)
    {
        if (contexto.User.Identity?.IsAuthenticated == true)
        {
            var email = contexto.User.FindFirstValue("sub");
            var usuario = email is null
                ? null
                : await db.Usuarios.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Email == email);
            if (usuario is null)
            {
                contexto.Response.StatusCode = 401;
                contexto.Response.ContentType = "application/json";
                await contexto.Response.WriteAsJsonAsync(new ErroResposta(
                    401, "É preciso entrar pra fazer isso", DateTime.Now),
                    new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                    });
                return;
            }
            // Troca as claims pela verdade do banco (nome e papel atuais).
            var identidade = new ClaimsIdentity(
                new[]
                {
                    new Claim("sub", usuario.Email),
                    new Claim("nome", usuario.Nome),
                    new Claim("papel", usuario.Papel.ToString()),
                },
                contexto.User.Identity.AuthenticationType,
                "sub", "papel");
            contexto.User = new ClaimsPrincipal(identidade);
        }
        await _proximo(contexto);
    }
}
