using DigitalStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DigitalStore.Api.Data;

// O DbContext é a sessão com o banco do EF Core — o EntityManager do JPA.
// Cada DbSet vira uma tabela; consultas são LINQ (o Streams do Java,
// só que traduzido pra SQL pelo EF).
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> opcoes) : base(opcoes) { }

    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Slug e e-mail únicos: a constraint do banco é a última defesa,
        // igual na API Java — o serviço confere antes pra devolver 409 claro.
        modelBuilder.Entity<Produto>().HasIndex(p => p.Slug).IsUnique();
        modelBuilder.Entity<Usuario>().HasIndex(u => u.Email).IsUnique();
        // Papel gravado como texto (CLIENTE/ADMIN), não como número.
        modelBuilder.Entity<Usuario>()
            .Property(u => u.Papel).HasConversion<string>();
        modelBuilder.Entity<Produto>()
            .Property(p => p.Preco).HasColumnType("DECIMAL(10,2)");
        modelBuilder.Entity<Produto>()
            .Property(p => p.PrecoComDesconto).HasColumnType("DECIMAL(10,2)");
    }
}
