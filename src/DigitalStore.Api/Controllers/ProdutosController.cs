using DigitalStore.Api.Data;
using DigitalStore.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalStore.Api.Controllers;

// Rotas do catálogo — o ProdutoController da API Java.
// Leitura é pública (vitrine); escrita exige token com papel ADMIN,
// conferido pelo [Authorize] antes do método rodar (o Spring Security
// central de lá, aqui declarado por atributo na rota).
[ApiController]
[Route("produtos")]
public class ProdutosController : ControllerBase
{
    private readonly AppDbContext _db;

    // Injeção de dependência pelo construtor, nativa no ASP.NET Core —
    // o Spring fazia o mesmo, só que com anotação.
    public ProdutosController(AppDbContext db) => _db = db;

    // GET /produtos — catálogo na ordem de cadastro.
    [HttpGet]
    public async Task<List<ProdutoResposta>> Listar() =>
        await _db.Produtos.OrderBy(p => p.Id)
            .Select(p => ProdutoResposta.De(p)).ToListAsync();

    // GET /produtos/{id} — detalhe; id inexistente devolve 404 padronizado.
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProdutoResposta>> Detalhar(int id)
    {
        var produto = await _db.Produtos.FindAsync(id);
        if (produto is null) return Erro(404, $"Produto {id} não encontrado");
        return ProdutoResposta.De(produto);
    }

    // POST /produtos — cria (201 + Location), só admin.
    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ProdutoResposta>> Criar(ProdutoRequisicao dados)
    {
        if (await _db.Produtos.AnyAsync(p => p.Slug == dados.Slug))
            return Erro(409, $"Já existe produto com o slug '{dados.Slug}'");
        if (DescontoInvalido(dados)) return ErroDesconto();
        if (TamanhoInvalido(dados)) return ErroTamanhos();

        var produto = new Produto();
        Aplicar(dados, produto);
        _db.Produtos.Add(produto);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Detalhar), new { id = produto.Id },
            ProdutoResposta.De(produto));
    }

    // PUT /produtos/{id} — substituição inteira, só admin.
    // Manter o próprio slug é permitido; tomar o de outro é 409.
    [HttpPut("{id:int}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ProdutoResposta>> Editar(int id, ProdutoRequisicao dados)
    {
        var produto = await _db.Produtos.FindAsync(id);
        if (produto is null) return Erro(404, $"Produto {id} não encontrado");
        if (await _db.Produtos.AnyAsync(p => p.Slug == dados.Slug && p.Id != id))
            return Erro(409, $"Já existe produto com o slug '{dados.Slug}'");
        if (DescontoInvalido(dados)) return ErroDesconto();
        if (TamanhoInvalido(dados)) return ErroTamanhos();

        // Entidade rastreada pelo EF: mudar as propriedades e salvar grava
        // no SaveChanges — o dirty checking do Hibernate, com outro nome.
        Aplicar(dados, produto);
        await _db.SaveChangesAsync();
        return ProdutoResposta.De(produto);
    }

    // DELETE /produtos/{id} — 204 sem corpo, só admin.
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Excluir(int id)
    {
        var produto = await _db.Produtos.FindAsync(id);
        if (produto is null) return Erro(404, $"Produto {id} não encontrado");
        _db.Produtos.Remove(produto);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // Regra cruzada que anotação de campo não pega: desconto positivo
    // precisa ser menor que o preço — mesma regra do serviço Java.
    private static bool DescontoInvalido(ProdutoRequisicao d) =>
        d.PrecoComDesconto > 0 && d.PrecoComDesconto >= d.Preco;

    // Cada tamanho da grade é curto (ex.: "GG", "42"): item gigante ou
    // vazio é dado inválido, igual ao teto da API Java.
    private static bool TamanhoInvalido(ProdutoRequisicao d) =>
        (d.Tamanhos ?? new List<string>())
            .Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 10);

    private ActionResult ErroTamanhos() =>
        Erro(400, "tamanhos deve ter itens de no máximo 10 caracteres");

    private ActionResult ErroDesconto() =>
        Erro(400, "precoComDesconto deve ser menor que o preco");

    // Envelope de erro único, idêntico ao da API Java.
    private ActionResult Erro(int status, string mensagem) =>
        StatusCode(status, new ErroResposta(status, mensagem, DateTime.Now));

    private static void Aplicar(ProdutoRequisicao d, Produto p)
    {
        p.Nome = d.Nome;
        p.Slug = d.Slug;
        p.Descricao = d.Descricao;
        p.Preco = d.Preco;
        p.PrecoComDesconto = d.PrecoComDesconto;
        p.Estoque = d.Estoque;
        p.Imagem = d.Imagem;
        p.Tamanhos = d.Tamanhos ?? new List<string>();
    }
}
