using System.Text;
using DigitalStore.Api.Data;
using DigitalStore.Api.Models;
using DigitalStore.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalStore.Api.Controllers;

// Cadastro e login — o AuthController da API Java.
// Cadastro público só cria CLIENTE (papel nunca vem do cliente);
// login recusado é 401 genérico, sem revelar se foi e-mail ou senha.
[ApiController]
[Route("auth")]
public class AuthController : ControllerBase
{
    // Hash fictício (formato BCrypt válido) para o login gastar o mesmo
    // tempo quando o e-mail não existe: sem ele, a resposta rápida
    // revelava quais e-mails estão cadastrados, apesar da mensagem única.
    private const string HashFicticio =
        "$2a$11$abcdefghijklmnopqrstuuABCDEFGHIJKLMNOPQRSTUVWXYZ01234";

    private readonly AppDbContext _db;
    private readonly ServicoDeToken _tokens;

    public AuthController(AppDbContext db, ServicoDeToken tokens)
    {
        _db = db;
        _tokens = tokens;
    }

    // E-mail normalizado (trim + minúsculas) igual à API Java:
    // "Ana@x.com" e "ana@x.com" são a mesma conta.
    private static string NormalizarEmail(string email) =>
        email.Trim().ToLowerInvariant();

    // POST /auth/cadastro — cria cliente e já devolve o token (201,
    // igual à API Java: recurso criado).
    [HttpPost("cadastro")]
    public async Task<ActionResult<TokenResposta>> Cadastrar(CadastroRequisicao dados)
    {
        // Teto em BYTES (o DTO limita caracteres): senha com acentos pode
        // passar de 72 bytes com menos de 72 caracteres, e o BCrypt
        // truncaria em silêncio.
        if (Encoding.UTF8.GetByteCount(dados.Senha) > 72)
            return StatusCode(400, new ErroValidacaoResposta(400, "Dados inválidos",
                new Dictionary<string, string>
                {
                    ["senha"] = "senha deve ter no máximo 72 bytes"
                }, DateTime.Now));

        var email = NormalizarEmail(dados.Email);
        if (await _db.Usuarios.AnyAsync(u => u.Email == email))
            return StatusCode(409, new ErroResposta(409,
                "Já existe conta com este e-mail", DateTime.Now));

        var usuario = new Usuario
        {
            Nome = dados.Nome.Trim(),
            Email = email,
            SenhaHash = BCrypt.Net.BCrypt.HashPassword(dados.Senha),
            Papel = Papel.CLIENTE
        };
        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();
        return StatusCode(201, new TokenResposta(_tokens.GerarToken(usuario)));
    }

    // POST /auth/login — confere o hash BCrypt e devolve o token.
    [HttpPost("login")]
    public async Task<ActionResult<TokenResposta>> Entrar(LoginRequisicao dados)
    {
        var email = NormalizarEmail(dados.Email);
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
        // E-mail inexistente também roda o BCrypt (contra o hash
        // fictício) para o tempo de resposta não revelar a conta.
        var senhaConfere = BCrypt.Net.BCrypt.Verify(
            dados.Senha, usuario?.SenhaHash ?? HashFicticio);
        if (usuario is null || !senhaConfere)
            return StatusCode(401, new ErroResposta(401,
                "E-mail ou senha inválidos", DateTime.Now));
        return new TokenResposta(_tokens.GerarToken(usuario));
    }
}
