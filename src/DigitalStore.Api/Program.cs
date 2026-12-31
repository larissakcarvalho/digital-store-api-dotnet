using System.Text.Json;
using DigitalStore.Api.Data;
using DigitalStore.Api.Models;
using DigitalStore.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

// Program.cs é o ponto de entrada — o DigitalStoreApplication + as
// configurações do Spring, num arquivo só. O ASP.NET Core monta tudo
// por injeção de dependência registrada aqui.

var builder = WebApplication.CreateBuilder(args);

// Banco: SQLite em arquivo por padrão (roda sem instalar servidor);
// a string de conexão troca por variável de ambiente/configuração.
var conexao = builder.Configuration.GetConnectionString("Default")
    ?? "Data Source=digitalstore.db";
builder.Services.AddDbContext<AppDbContext>(opcoes => opcoes.UseSqlite(conexao));

// Serviço de token registrado antes da autenticação, porque a validação
// do JWT usa a mesma chave que assina (JWT_SECRET, 32+ caracteres).
var servicoDeToken = new ServicoDeToken(builder.Configuration);
builder.Services.AddSingleton(servicoDeToken);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opcoes =>
    {
        // Não renomear as claims: sub/nome/papel ficam como a API Java
        // emite e o front Angular lê. O papel é a claim "papel".
        opcoes.MapInboundClaims = false;
        opcoes.TokenValidationParameters = new TokenValidationParameters
        {
            // Emissor e audiência conferidos (o token é emitido com os
            // mesmos valores no ServicoDeToken) e relógio com folga curta:
            // token de outro serviço com a mesma chave não entra aqui.
            ValidateIssuer = true,
            ValidIssuer = ServicoDeToken.Emissor,
            ValidateAudience = true,
            ValidAudience = ServicoDeToken.Audiencia,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = servicoDeToken.Chave,
            NameClaimType = "sub",
            RoleClaimType = "papel"
        };
        // Porta fechada também responde no envelope de erro da API,
        // não no corpo vazio padrão: 401 sem token, 403 sem papel.
        opcoes.Events = new JwtBearerEvents
        {
            OnChallenge = async contexto =>
            {
                contexto.HandleResponse();
                await EscreverErro(contexto.Response, 401,
                    "É preciso entrar pra fazer isso");
            },
            OnForbidden = async contexto =>
                await EscreverErro(contexto.Response, 403,
                    "Seu papel não permite esta ação")
        };
    });
builder.Services.AddAuthorization();

// CORS por allowlist (CORS_ORIGENS, separadas por vírgula): só as
// origens listadas leem as respostas no navegador. Sem a variável, só o
// front Angular local. Nunca AllowAnyOrigin: qualquer site chamaria a
// API do navegador da visitante e leria as respostas.
var origensPermitidas = (builder.Configuration["CORS_ORIGENS"]
        ?? "http://localhost:4200")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(opcoes => opcoes.AddDefaultPolicy(politica =>
    politica.WithOrigins(origensPermitidas)
        .WithHeaders("Authorization", "Content-Type")
        .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")));

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(opcoes =>
    {
        // Validação falhou: 400 no envelope da API (status/mensagem/
        // campos/momento), igual ao tratador de erros da API Java,
        // em vez do formato padrão do ASP.NET.
        opcoes.InvalidModelStateResponseFactory = contexto =>
        {
            var campos = contexto.ModelState
                .Where(e => e.Value!.Errors.Count > 0)
                .ToDictionary(
                    e => JsonNamingPolicy.CamelCase.ConvertName(e.Key),
                    e => e.Value!.Errors[0].ErrorMessage);
            return new BadRequestObjectResult(new ErroValidacaoResposta(
                400, "Dados inválidos", campos, DateTime.Now));
        };
    });

// Swagger/OpenAPI gerado do código, com botão Authorize pro JWT —
// o springdoc da API Java. Interface em /swagger, contrato em
// /swagger/v1/swagger.json.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opcoes =>
{
    opcoes.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Digital Store API (.NET)",
        Version = "v1",
        Description = "A API da Digital Store reimplementada em ASP.NET Core, " +
                      "mesmo contrato da API Java."
    });
    opcoes.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Cole o token devolvido por POST /auth/login"
    });
    // No Swashbuckle novo a referência ao esquema é por nome + documento.
    opcoes.AddSecurityRequirement(documento => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", documento)] = []
    });
});

var app = builder.Build();

// Seed dos 8 produtos + admin inicial, só com as tabelas vazias.
await Semeador.SemearAsync(app.Services, app.Configuration);

// Swagger é vitrine de portfólio, mas tem chave de desligamento:
// SWAGGER_ENABLED=false fecha; em produção o padrão já é fechado e só
// abre se a variável disser true explicitamente.
var swaggerHabilitado = builder.Configuration["SWAGGER_ENABLED"] is { } valor
    ? bool.TryParse(valor, out var ligado) && ligado
    : app.Environment.IsDevelopment();
if (swaggerHabilitado)
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Fora de desenvolvimento, HTTPS é obrigatório e o HSTS ensina o
// navegador a nem tentar HTTP de novo (atrás de proxy, o terminação TLS
// precisa mandar X-Forwarded-Proto; sem isso, configure no provedor).
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseCors();
// Limite de tentativas antes da autenticação: cadastro/login são
// públicos, então é ele quem segura a força bruta.
app.UseMiddleware<LimiteDeAutenticacao>();
app.UseAuthentication();
// Papel conferido no banco (não só na claim do token).
app.UseMiddleware<ConferirPapelNoBanco>();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Escreve o envelope de erro único da API numa resposta crua.
static async Task EscreverErro(HttpResponse resposta, int status, string mensagem)
{
    resposta.StatusCode = status;
    resposta.ContentType = "application/json";
    var corpo = JsonSerializer.Serialize(
        new ErroResposta(status, mensagem, DateTime.Now),
        new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    await resposta.WriteAsync(corpo);
}

// Torna o Program visível pros testes de integração (WebApplicationFactory).
public partial class Program { }
