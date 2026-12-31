using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DigitalStore.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace DigitalStore.Api.Services;

// Emite o JWT — o mesmo papel do ServicoDeToken (JJWT) na API Java:
// token HS256 assinado com segredo de variável de ambiente, carregando
// quem é a pessoa (sub = e-mail), nome e papel, com validade de 24h.
// As claims têm os mesmos nomes da API Java (sub/nome/papel) porque o
// front Angular lê exatamente essas três pra montar a sessão.
public class ServicoDeToken
{
    private readonly SymmetricSecurityKey _chave;

    public ServicoDeToken(IConfiguration config)
    {
        var segredo = config["JWT_SECRET"];
        // Sem segredo a aplicação nem sobe — falhar alto na subida é
        // melhor que assinar token com segredo conhecido. HS256 exige
        // pelo menos 32 caracteres (256 bits).
        if (string.IsNullOrWhiteSpace(segredo) || segredo.Length < 32)
            throw new InvalidOperationException(
                "JWT_SECRET precisa ter pelo menos 32 caracteres (defina a variável de ambiente)");
        _chave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(segredo));
    }

    // Chave exposta pra configuração de validação no Program.cs.
    public SymmetricSecurityKey Chave => _chave;

    // Assina um token novo pra pessoa que acabou de entrar.
    public string GerarToken(Usuario usuario)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, usuario.Email),
            new Claim("nome", usuario.Nome),
            new Claim("papel", usuario.Papel.ToString()),
        };
        var token = new JwtSecurityToken(
            claims: claims,
            expires: DateTime.UtcNow.AddHours(24),
            signingCredentials: new SigningCredentials(_chave, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
