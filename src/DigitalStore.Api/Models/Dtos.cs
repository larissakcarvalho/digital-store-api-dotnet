using System.ComponentModel.DataAnnotations;

namespace DigitalStore.Api.Models;

// DTOs de entrada e saída — o mesmo contrato da API Java, campo a campo,
// pra o front Angular consumir as duas APIs trocando só a URL base.
// Record em C# é o primo do record em Java: tipo imutável de dados.
// As anotações de validação são o @Valid do Spring: declaradas no campo,
// conferidas pelo framework antes do controller rodar.

/// <summary>Produto como a API devolve (GET /produtos e GET /produtos/{id}).</summary>
public record ProdutoResposta(
    int Id,
    string Nome,
    string Slug,
    string? Descricao,
    decimal Preco,
    decimal PrecoComDesconto,
    bool EmPromocao,
    int Estoque,
    string? Imagem,
    List<string> Tamanhos)
{
    // Converte a entidade pro formato público da API.
    public static ProdutoResposta De(Produto p) => new(
        p.Id, p.Nome, p.Slug, p.Descricao, p.Preco, p.PrecoComDesconto,
        p.EmPromocao, p.Estoque, p.Imagem, p.Tamanhos);
}

/// <summary>
/// Produto como o admin envia (POST/PUT /produtos).
/// Sem id nem emPromocao: id quem gera é o banco e promoção é derivada.
/// </summary>
public class ProdutoRequisicao
{
    [Required(ErrorMessage = "nome é obrigatório")]
    [StringLength(120, ErrorMessage = "nome deve ter no máximo 120 caracteres")]
    public string Nome { get; set; } = "";

    // Slug é identificador de URL: minúsculas, números e hífen,
    // sem começar/terminar com hífen — mesma regra da API Java.
    [Required(ErrorMessage = "slug é obrigatório")]
    [StringLength(120, ErrorMessage = "slug deve ter no máximo 120 caracteres")]
    [RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$",
        ErrorMessage = "slug deve ter só letras minúsculas, números e hífens")]
    public string Slug { get; set; } = "";

    [StringLength(500, ErrorMessage = "descricao deve ter no máximo 500 caracteres")]
    public string? Descricao { get; set; }

    [Range(typeof(decimal), "0.01", "99999999.99",
        ErrorMessage = "preco deve ser maior que zero")]
    public decimal Preco { get; set; }

    // Zero ou ausente = sem promoção, igual à API em Node.
    [Range(typeof(decimal), "0", "99999999.99",
        ErrorMessage = "precoComDesconto não pode ser negativo")]
    public decimal PrecoComDesconto { get; set; }

    [Range(0, 1_000_000, ErrorMessage = "estoque deve ficar entre 0 e 1000000")]
    public int Estoque { get; set; }

    // Imagem é URL https ou caminho local de imagem — nada de http,
    // esquema estranho (javascript:, data:) ou credencial embutida.
    [StringLength(500, ErrorMessage = "imagem deve ter no máximo 500 caracteres")]
    [RegularExpression(@"^(https://[^\s@]+|/[A-Za-z0-9._/-]+\.(jpeg|jpg|png|webp|svg))$",
        ErrorMessage = "imagem deve ser URL https ou caminho local de imagem")]
    public string? Imagem { get; set; }

    // Grade com teto de itens; o teto por item é conferido no controller
    // (anotação de coleção não alcança cada elemento).
    [MaxLength(20, ErrorMessage = "tamanhos deve ter no máximo 20 itens")]
    public List<string> Tamanhos { get; set; } = new();
}

/// <summary>
/// Dados do cadastro. Senha de 8 a 72 caracteres: o BCrypt ignora o que
/// passa de 72 bytes (o teto em bytes é conferido no controller, porque
/// acento ocupa 2 bytes). Nome/e-mail com teto para estouro virar 400.
/// </summary>
public class CadastroRequisicao
{
    [Required(ErrorMessage = "nome é obrigatório")]
    [StringLength(120, ErrorMessage = "nome deve ter no máximo 120 caracteres")]
    public string Nome { get; set; } = "";

    [Required(ErrorMessage = "e-mail é obrigatório")]
    [EmailAddress(ErrorMessage = "e-mail inválido")]
    [StringLength(255, ErrorMessage = "e-mail deve ter no máximo 255 caracteres")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "senha é obrigatória")]
    [StringLength(72, MinimumLength = 8,
        ErrorMessage = "senha precisa ter de 8 a 72 caracteres")]
    public string Senha { get; set; } = "";
}

/// <summary>Dados do login.</summary>
public class LoginRequisicao
{
    [Required(ErrorMessage = "e-mail é obrigatório")]
    [EmailAddress(ErrorMessage = "e-mail inválido")]
    [StringLength(255, ErrorMessage = "e-mail deve ter no máximo 255 caracteres")]
    public string Email { get; set; } = "";

    // Sem mínimo no login (senha antiga curta ainda entra), mas com o
    // mesmo teto de 72: acima disso nunca é a senha cadastrada.
    [Required(ErrorMessage = "senha é obrigatória")]
    [StringLength(72, ErrorMessage = "senha deve ter no máximo 72 caracteres")]
    public string Senha { get; set; } = "";
}

/// <summary>Resposta única de cadastro e login: o JWT da sessão.</summary>
public record TokenResposta(string Token);

/// <summary>Formato único de erro da API, igual ao da API Java.</summary>
public record ErroResposta(int Status, string Mensagem, DateTime Momento);

/// <summary>Erro de validação: o mesmo envelope, mais o mapa campo → problema.</summary>
public record ErroValidacaoResposta(
    int Status, string Mensagem, Dictionary<string, string> Campos, DateTime Momento);
