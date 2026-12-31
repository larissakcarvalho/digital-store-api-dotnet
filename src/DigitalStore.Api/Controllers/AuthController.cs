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
    private readonly AppDbContext _db;
    private readonly ServicoDeToken _tokens;

    public AuthController(AppDbContext db, ServicoDeToken tokens)
    {
        _db = db;
        _tokens = tokens;
    }

    // POST /auth/cadastro — cria cliente e já devolve o token.
    [HttpPost("cadastro")]
    public async Task<ActionResult<TokenResposta>> Cadastrar(CadastroRequisicao dados)
    {
        if (await _db.Usuarios.AnyAsync(u => u.Email == dados.Email))
            return StatusCode(409, new ErroResposta(409,
                "Já existe conta com este e-mail", DateTime.Now));

        var usuario = new Usuario
        {
            Nome = dados.Nome,
            Email = dados.Email,
            SenhaHash = BCrypt.Net.BCrypt.HashPassword(dados.Senha),
            Papel = Papel.CLIENTE
        };
        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();
        return new TokenResposta(_tokens.GerarToken(usuario));
    }

    // POST /auth/login — confere o hash BCrypt e devolve o token.
    [HttpPost("login")]
    public async Task<ActionResult<TokenResposta>> Entrar(LoginRequisicao dados)
    {
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == dados.Email);
        if (usuario is null || !BCrypt.Net.BCrypt.Verify(dados.Senha, usuario.SenhaHash))
            return StatusCode(401, new ErroResposta(401,
                "E-mail ou senha inválidos", DateTime.Now));
        return new TokenResposta(_tokens.GerarToken(usuario));
    }
}
