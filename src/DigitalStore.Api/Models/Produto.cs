namespace DigitalStore.Api.Models;

// Entidade do catálogo — espelha a entidade Produto da API Java.
// No EF Core a classe vira tabela por convenção: propriedades públicas
// viram colunas, Id vira chave primária gerada pelo banco.
// Dinheiro é decimal (o BigDecimal do Java), nunca double.
public class Produto
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    // Slug é identificador de URL e único no catálogo (índice único no DbContext).
    public string Slug { get; set; } = "";
    public string? Descricao { get; set; }
    public decimal Preco { get; set; }
    // Zero = sem promoção, igual às APIs em Node e Java.
    public decimal PrecoComDesconto { get; set; }
    public int Estoque { get; set; }
    public string? Imagem { get; set; }
    // Grade de tamanhos: coleção primitiva do EF Core 8, guardada como JSON.
    public List<string> Tamanhos { get; set; } = new();

    // Promoção é derivada, nunca gravada: desconto positivo menor que o preço.
    public bool EmPromocao => PrecoComDesconto > 0 && PrecoComDesconto < Preco;
}
