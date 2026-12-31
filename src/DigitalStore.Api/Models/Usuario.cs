namespace DigitalStore.Api.Models;

// Papéis da loja, os mesmos da API Java (enum Papel): cliente compra,
// admin escreve no catálogo. Guardado como texto no banco pra leitura fácil.
public enum Papel
{
    CLIENTE,
    ADMIN
}

// Pessoa cadastrada. A senha nunca fica em texto puro: só o hash BCrypt,
// igual à API Java — conferir login é comparar hash, não descriptografar.
public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string Email { get; set; } = "";
    public string SenhaHash { get; set; } = "";
    public Papel Papel { get; set; } = Papel.CLIENTE;
}
