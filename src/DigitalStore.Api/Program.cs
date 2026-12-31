using System.Text.Json;
using DigitalStore.Api.Data;
using DigitalStore.Api.Models;
using DigitalStore.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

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
            ValidateIssuer = false,
            ValidateAudience = false,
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

// CORS liberado pro front Angular consumir trocando só a URL base —
// a API Java não liberava e precisava de proxy; aqui a troca é direta.
builder.Services.AddCors(opcoes => opcoes.AddDefaultPolicy(politica =>
    politica.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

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
    opcoes.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference
            {
                Type = ReferenceType.SecurityScheme, Id = "Bearer"
            }
        }] = Array.Empty<string>()
    });
});

var app = builder.Build();

// Seed dos 8 produtos + admin inicial, só com as tabelas vazias.
await Semeador.SemearAsync(app.Services, app.Configuration);

app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();
app.UseAuthentication();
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
