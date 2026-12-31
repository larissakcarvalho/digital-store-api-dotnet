using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace DigitalStore.Api.Tests;

// Sobe a API inteira em memória com banco SQLite temporário e segredos
// de teste — o equivalente ao MockMvc + H2 da suíte Java.
public class FabricaDeTeste : WebApplicationFactory<Program>
{
    private readonly string _banco = Path.Combine(
        Path.GetTempPath(), $"digitalstore-teste-{Guid.NewGuid():N}.db");

    public FabricaDeTeste()
    {
        // Variáveis de ambiente, porque o Program.cs lê JWT_SECRET e o
        // admin inicial da configuração logo na subida — igual em produção.
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__Default", $"Data Source={_banco}");
        Environment.SetEnvironmentVariable(
            "JWT_SECRET", "segredo-de-teste-com-mais-de-32-caracteres");
        Environment.SetEnvironmentVariable("ADMIN_EMAIL", "admin@exemplo.com");
        Environment.SetEnvironmentVariable("ADMIN_SENHA", "senha-admin-teste");
    }
}

// Testes de contrato: as mesmas garantias da suíte Java, porque o front
// Angular consome as duas APIs sem saber qual está do outro lado.
public class ApiTests : IClassFixture<FabricaDeTeste>
{
    private readonly HttpClient _http;

    public ApiTests(FabricaDeTeste fabrica) => _http = fabrica.CreateClient();

    private async Task<string> TokenAdmin()
    {
        var resposta = await _http.PostAsJsonAsync("/auth/login",
            new { email = "admin@exemplo.com", senha = "senha-admin-teste" });
        resposta.EnsureSuccessStatusCode();
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        return corpo.GetProperty("token").GetString()!;
    }

    private void ComToken(string token) =>
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

    [Fact]
    public async Task ListaOsOitoProdutosSemeados()
    {
        var produtos = await _http.GetFromJsonAsync<JsonElement>("/produtos");
        Assert.Equal(8, produtos.GetArrayLength());
        var primeiro = produtos[0];
        Assert.Equal("Tênis Urban Classic", primeiro.GetProperty("nome").GetString());
        Assert.True(primeiro.GetProperty("emPromocao").GetBoolean());
        Assert.Equal(6, primeiro.GetProperty("tamanhos").GetArrayLength());
    }

    [Fact]
    public async Task DetalhaEDevolve404Padronizado()
    {
        var ok = await _http.GetAsync("/produtos/1");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var naoAchou = await _http.GetAsync("/produtos/9999");
        Assert.Equal(HttpStatusCode.NotFound, naoAchou.StatusCode);
        var erro = await naoAchou.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(404, erro.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task EscritaSemTokenEh401EComClienteEh403()
    {
        var anonimo = await _http.PostAsJsonAsync("/produtos",
            new { nome = "X", slug = "x-teste", preco = 10m, estoque = 1 });
        Assert.Equal(HttpStatusCode.Unauthorized, anonimo.StatusCode);

        var cadastro = await _http.PostAsJsonAsync("/auth/cadastro",
            new { nome = "Cliente", email = "cliente@exemplo.com", senha = "12345678" });
        cadastro.EnsureSuccessStatusCode();
        var token = (await cadastro.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("token").GetString()!;
        ComToken(token);
        var cliente = await _http.PostAsJsonAsync("/produtos",
            new { nome = "X", slug = "x-teste", preco = 10m, estoque = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, cliente.StatusCode);
        _http.DefaultRequestHeaders.Authorization = null;
    }

    [Fact]
    public async Task AdminCriaEditaEExcluiComValidacao()
    {
        ComToken(await TokenAdmin());

        var criado = await _http.PostAsJsonAsync("/produtos", new
        {
            nome = "Boné Trucker", slug = "bone-trucker", descricao = "Aba curva.",
            preco = 79.90m, precoComDesconto = 59.90m, estoque = 25,
            imagem = (string?)null, tamanhos = new[] { "U" }
        });
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        Assert.NotNull(criado.Headers.Location);
        var id = (await criado.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id").GetInt32();

        // Slug repetido é 409, desconto >= preço é 400, inválido lista campos.
        var repetido = await _http.PostAsJsonAsync("/produtos",
            new { nome = "Outro", slug = "bone-trucker", preco = 10m, estoque = 1 });
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);

        var descontoRuim = await _http.PostAsJsonAsync("/produtos", new
        {
            nome = "Y", slug = "y-teste", preco = 50m, precoComDesconto = 50m, estoque = 1
        });
        Assert.Equal(HttpStatusCode.BadRequest, descontoRuim.StatusCode);

        var invalido = await _http.PostAsJsonAsync("/produtos",
            new { nome = "", slug = "Slug Inválido!", preco = -1m, estoque = -2 });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        var campos = (await invalido.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("campos");
        Assert.True(campos.TryGetProperty("slug", out _));

        // Editar mantendo o próprio slug funciona; excluir some do catálogo.
        var editado = await _http.PutAsJsonAsync($"/produtos/{id}", new
        {
            nome = "Boné Trucker Premium", slug = "bone-trucker",
            preco = 89.90m, precoComDesconto = 0m, estoque = 20, tamanhos = new[] { "U" }
        });
        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);

        var excluido = await _http.DeleteAsync($"/produtos/{id}");
        Assert.Equal(HttpStatusCode.NoContent, excluido.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _http.GetAsync($"/produtos/{id}")).StatusCode);
        _http.DefaultRequestHeaders.Authorization = null;
    }

    [Fact]
    public async Task LoginErradoEh401GenericoECadastroRepetidoEh409()
    {
        var errado = await _http.PostAsJsonAsync("/auth/login",
            new { email = "admin@exemplo.com", senha = "errada" });
        Assert.Equal(HttpStatusCode.Unauthorized, errado.StatusCode);

        await _http.PostAsJsonAsync("/auth/cadastro",
            new { nome = "Ana", email = "ana@exemplo.com", senha = "12345678" });
        var repetido = await _http.PostAsJsonAsync("/auth/cadastro",
            new { nome = "Ana", email = "ana@exemplo.com", senha = "12345678" });
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
    }

    [Fact]
    public async Task TokenCarregaAsClaimsQueOAngularLe()
    {
        var token = await TokenAdmin();
        var payload = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        var claims = JsonDocument.Parse(
            Convert.FromBase64String(payload)).RootElement;
        Assert.Equal("admin@exemplo.com", claims.GetProperty("sub").GetString());
        Assert.Equal("ADMIN", claims.GetProperty("papel").GetString());
        Assert.True(claims.TryGetProperty("nome", out _));
    }
    [Fact]
    public async Task CadastroDevolve201EEmailEhNormalizado()
    {
        var cadastro = await _http.PostAsJsonAsync("/auth/cadastro",
            new { nome = "Bia", email = "Bia@Exemplo.com", senha = "12345678" });
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);

        // Mesma conta com outra caixa: conflito, não conta nova.
        var repetido = await _http.PostAsJsonAsync("/auth/cadastro",
            new { nome = "Bia", email = "bia@exemplo.com", senha = "12345678" });
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);

        // E o login funciona com qualquer caixa.
        var login = await _http.PostAsJsonAsync("/auth/login",
            new { email = "BIA@exemplo.com", senha = "12345678" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task CadastroComSenhaCurtaEh400()
    {
        var cadastro = await _http.PostAsJsonAsync("/auth/cadastro",
            new { nome = "Caio", email = "caio@exemplo.com", senha = "1234567" });
        Assert.Equal(HttpStatusCode.BadRequest, cadastro.StatusCode);
    }

    [Fact]
    public async Task CorsSoLiberaOrigemDaAllowlist()
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Options, "/produtos");
        pedido.Headers.Add("Origin", "http://localhost:4200");
        pedido.Headers.Add("Access-Control-Request-Method", "GET");
        var liberado = await _http.SendAsync(pedido);
        Assert.True(liberado.Headers.Contains("Access-Control-Allow-Origin"));

        using var pedidoEstranho = new HttpRequestMessage(HttpMethod.Options, "/produtos");
        pedidoEstranho.Headers.Add("Origin", "https://site-qualquer.example");
        pedidoEstranho.Headers.Add("Access-Control-Request-Method", "GET");
        var barrado = await _http.SendAsync(pedidoEstranho);
        Assert.False(barrado.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
