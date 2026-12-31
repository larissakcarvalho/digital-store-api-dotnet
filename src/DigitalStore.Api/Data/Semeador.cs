using DigitalStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DigitalStore.Api.Data;

// Semeia catálogo e admin na primeira subida — os CommandLineRunner da
// API Java. Só grava com a tabela vazia: banco populado (inclusive com
// produtos editados pelo admin) nunca é sobrescrito.
public static class Semeador
{
    public static async Task SemearAsync(IServiceProvider servicos, IConfiguration config)
    {
        using var escopo = servicos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        // EnsureCreated cria as tabelas se não existirem (o ddl-auto=update
        // do Spring). Em produção quem manda é migration versionada.
        await db.Database.EnsureCreatedAsync();

        if (!await db.Produtos.AnyAsync())
        {
            db.Produtos.AddRange(CatalogoDeExemplo());
            await db.SaveChangesAsync();
        }

        // Admin inicial nasce de variável de ambiente, nunca de senha
        // padrão em repo público — igual à API Java.
        var adminEmail = config["ADMIN_EMAIL"]?.Trim().ToLowerInvariant();
        var adminSenha = config["ADMIN_SENHA"];
        if (!string.IsNullOrWhiteSpace(adminEmail)
            && !string.IsNullOrWhiteSpace(adminSenha))
        {
            // Senha do admin segue a política do cadastro (8 a 72 bytes):
            // variável fraca não vira admin com senha fraca.
            if (adminSenha.Length < 8
                || System.Text.Encoding.UTF8.GetByteCount(adminSenha) > 72)
                throw new InvalidOperationException(
                    "ADMIN_SENHA precisa ter de 8 a 72 bytes");
            // Se a conta já existe (cadastro público antes da primeira
            // subida com as variáveis), promove a ADMIN em vez de pular e
            // ninguém virar admin. A senha gravada não é trocada aqui.
            var existente = await db.Usuarios
                .FirstOrDefaultAsync(u => u.Email == adminEmail);
            if (existente is null)
            {
                db.Usuarios.Add(new Usuario
                {
                    Nome = "Admin",
                    Email = adminEmail,
                    SenhaHash = BCrypt.Net.BCrypt.HashPassword(adminSenha),
                    Papel = Papel.ADMIN
                });
            }
            else if (existente.Papel != Papel.ADMIN)
            {
                existente.Papel = Papel.ADMIN;
            }
            await db.SaveChangesAsync();
        }
    }

    // Os mesmos 8 produtos de exemplo das APIs em Node e Java:
    // mesmos nomes, preços, estoque, imagens e grades.
    private static List<Produto> CatalogoDeExemplo() => new()
    {
        new() { Nome = "Tênis Urban Classic", Slug = "tenis-urban-classic",
            Descricao = "O clássico que acompanha qualquer caminho.",
            Preco = 399.90m, PrecoComDesconto = 299.90m, Estoque = 20,
            Imagem = "https://frontend-projeto-scne.vercel.app/produc-image-4.jpeg",
            Tamanhos = new() { "38", "39", "40", "41", "42", "43" } },
        new() { Nome = "Tênis Runner Pro", Slug = "tenis-runner-pro",
            Descricao = "Leveza e resposta a cada passo.",
            Preco = 529.90m, PrecoComDesconto = 449.90m, Estoque = 18,
            Imagem = "https://frontend-projeto-scne.vercel.app/home-slide-8.jpeg",
            Tamanhos = new() { "37", "38", "39", "40", "41", "42" } },
        new() { Nome = "Tênis Street Low", Slug = "tenis-street-low",
            Descricao = "Design urbano para qualquer ocasião.",
            Preco = 329.90m, PrecoComDesconto = 0m, Estoque = 12,
            Imagem = "https://frontend-projeto-scne.vercel.app/produc-image-2.jpeg",
            Tamanhos = new() { "38", "39", "40", "41", "42", "43" } },
        new() { Nome = "Tênis Air Motion", Slug = "tenis-air-motion",
            Descricao = "Amortecimento macio para ir mais longe.",
            Preco = 449.90m, PrecoComDesconto = 379.90m, Estoque = 15,
            Imagem = "https://frontend-projeto-scne.vercel.app/produc-image-5.jpeg",
            Tamanhos = new() { "37", "38", "39", "40", "41", "42" } },
        new() { Nome = "Camiseta Essential", Slug = "camiseta-essential",
            Descricao = "Toque macio e caimento confortável.",
            Preco = 119.90m, PrecoComDesconto = 89.90m, Estoque = 30,
            Imagem = "https://images.unsplash.com/photo-1521572163474-6864f9cf17ab?auto=format&fit=crop&w=900&q=85",
            Tamanhos = new() { "P", "M", "G", "GG" } },
        new() { Nome = "Moletom Comfort", Slug = "moletom-comfort",
            Descricao = "Aconchegante por dentro e cheio de estilo.",
            Preco = 219.90m, PrecoComDesconto = 0m, Estoque = 16,
            Imagem = "https://images.unsplash.com/photo-1556821840-3a63f95609a7?auto=format&fit=crop&w=900&q=85",
            Tamanhos = new() { "P", "M", "G", "GG" } },
        new() { Nome = "Mochila Everyday", Slug = "mochila-everyday",
            Descricao = "Espaço para a sua rotina com visual minimalista.",
            Preco = 239.90m, PrecoComDesconto = 189.90m, Estoque = 10,
            Imagem = "https://images.unsplash.com/photo-1553062407-98eeb64c6a62?auto=format&fit=crop&w=900&q=85",
            Tamanhos = new() },
        new() { Nome = "Tênis Court Retro", Slug = "tenis-court-retro",
            Descricao = "Silhueta retrô com conforto de hoje.",
            Preco = 349.90m, PrecoComDesconto = 0m, Estoque = 14,
            Imagem = "https://frontend-projeto-scne.vercel.app/produc-image-1.jpeg",
            Tamanhos = new() { "38", "39", "40", "41", "42", "43" } },
    };
}
