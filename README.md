# Digital Store API — C# / ASP.NET Core

A API da [Digital Store](https://frontend-projeto-scne.vercel.app) reimplementada
em **C# + ASP.NET Core 8**, do zero, como projeto de aprendizado e portfólio.

É a terceira versão do mesmo backend: a loja atual roda em Node/Express
([digital-store-api](https://github.com/larissakcarvalho/digital-store-api)),
a segunda versão é Java/Spring Boot
([digital-store-api-java](https://github.com/larissakcarvalho/digital-store-api-java))
e esta é .NET. **O contrato é o mesmo nas três** — mesmos endpoints, mesmos
campos, mesmos erros, mesmos 8 produtos de exemplo — então o front em Angular
([digital-store-angular](https://github.com/larissakcarvalho/digital-store-angular))
consome qualquer uma trocando só a URL base em `environment.ts`.

## Estado atual

Etapa .NET concluída — API completa no escopo combinado:

- `GET /produtos` — lista o catálogo na ordem de cadastro.
- `GET /produtos/{id}` — detalha um produto; id inexistente devolve 404 em
  formato padronizado (`status`/`mensagem`/`momento`).
- **CRUD de admin**: `POST /produtos` (201 + `Location`), `PUT /produtos/{id}`
  (substituição inteira) e `DELETE /produtos/{id}` (204). Entrada por DTO
  próprio com validação declarativa (DataAnnotations): dado inválido devolve
  400 com o mapa campo → problema; slug repetido devolve 409; desconto maior
  ou igual ao preço devolve 400 pela regra do controller.
- **Login e cadastro com JWT**: `POST /auth/cadastro` e `POST /auth/login`
  devolvem `{ "token": "..." }`; senha guardada com BCrypt; cadastro público
  só cria cliente; o admin inicial nasce de `ADMIN_EMAIL`/`ADMIN_SENHA` na
  primeira subida; escrita no catálogo exige token com papel ADMIN — sem
  token, 401; com token de cliente, 403. O segredo que assina os tokens vem
  de `JWT_SECRET` (32+ caracteres); sem ele, a aplicação não sobe. As claims
  são as mesmas da API Java (`sub` = e-mail, `nome`, `papel`), porque o front
  Angular lê exatamente essas três.
- **Persistência de verdade**: Entity Framework Core com **SQLite** em arquivo
  (roda sem instalar servidor de banco; a string de conexão troca por
  configuração pra outro banco). Slug e e-mail têm índice único.
- Na primeira subida, com a tabela vazia, o catálogo é semeado com os mesmos
  8 produtos de exemplo das outras versões. Banco populado nunca é sobrescrito.
- **CORS por allowlist** (`CORS_ORIGENS`, separadas por vírgula; padrão só o
  front Angular local) pra o front apontar direto pra cá trocando só a URL
  base — nunca para qualquer origem.
- **Endurecimento de autenticação**: limite de tentativas em
  `/auth/cadastro|login` (por IP e, no login, por conta — 429 com
  `Retry-After`), senha de 8 a 72 bytes, e-mail normalizado, login com
  tempo equalizado, papel conferido no banco a cada requisição, JWT com
  emissor/audiência e validade com teto de 7 dias. Cadastro devolve 201,
  igual à API Java.
- **Documentação Swagger/OpenAPI** gerada do código (Swashbuckle): interface
  em `/swagger` (com botão Authorize pro JWT) e contrato em
  `/swagger/v1/swagger.json`. Em produção nasce fechada
  (`SWAGGER_ENABLED=true` reabre); fora de desenvolvimento, HTTPS/HSTS são
  obrigatórios e `AllowedHosts` precisa do domínio real (ver
  `.env.example`).
- Testes de integração com xUnit + `WebApplicationFactory` (a API inteira em
  memória, SQLite temporário): catálogo semeado, 404 padronizado, porta
  fechada pra anônimo (401) e cliente (403), CRUD de admin com validação,
  login genérico, cadastro repetido e as claims do token.

## Como rodar

Pré-requisito: **.NET SDK 10**.

```bash
export JWT_SECRET="um-segredo-com-mais-de-32-caracteres"
export ADMIN_EMAIL="voce@exemplo.com" ADMIN_SENHA="sua-senha-de-admin"
dotnet run --project src/DigitalStore.Api   # sobe em http://localhost:5000
dotnet test                                  # roda a suíte (xUnit)
# documentação interativa: http://localhost:5000/swagger
```

```bash
curl http://localhost:5000/produtos
curl http://localhost:5000/produtos/2
# login do admin devolve o token; escrita no catálogo exige esse token
TOKEN=$(curl -s -X POST http://localhost:5000/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"voce@exemplo.com","senha":"sua-senha-de-admin"}' | cut -d'"' -f4)
curl -X POST http://localhost:5000/produtos \
  -H 'Content-Type: application/json' -H "Authorization: Bearer $TOKEN" -d '{
  "nome": "Boné Trucker", "slug": "bone-trucker", "preco": 79.90,
  "precoComDesconto": 59.90, "estoque": 25, "tamanhos": ["U"] }'
```

Pra o front Angular consumir esta API: em `src/environments/environment.ts`
do repositório do front, trocar `apiBaseUrl: '/api'` por
`apiBaseUrl: 'http://localhost:5000'` — nenhuma tela ou serviço muda.

## Estrutura

```
src/DigitalStore.Api/
├── Program.cs                  # entrada + DI, JWT, CORS, Swagger, erros
├── Controllers/
│   ├── ProdutosController.cs   # rotas do catálogo (leitura pública, escrita admin)
│   └── AuthController.cs       # POST /auth/cadastro e /auth/login
├── Models/
│   ├── Produto.cs / Usuario.cs # entidades + enum Papel (CLIENTE/ADMIN)
│   └── Dtos.cs                 # entrada/saída + envelope de erro
├── Data/
│   ├── AppDbContext.cs         # sessão com o banco (EF Core)
│   └── Semeador.cs             # seed dos 8 produtos + admin inicial
└── Services/
    └── ServicoDeToken.cs       # assina o JWT (HS256)
tests/DigitalStore.Api.Tests/   # xUnit + WebApplicationFactory
```

O código é comentado em pt-BR explicando o porquê de cada peça,
principalmente onde o C# difere do Java e do JavaScript/TypeScript.

## Spring Boot × ASP.NET Core — a mesma API, dois backends

| Na API Java (Spring Boot) | Aqui (ASP.NET Core) | Diferença que pega |
|---|---|---|
| `pom.xml` + Maven | `.csproj` + NuGet | Mesma ideia; o `.csproj` é XML enxuto e o restore é rápido |
| `@RestController` + `@GetMapping` | `[ApiController]` + `[HttpGet]` | Atributo em C# é a anotação do Java, com colchetes |
| `record` de DTO | `record` de DTO | Praticamente idêntico — os dois copiaram a ideia um do outro |
| `@Valid` + Bean Validation | DataAnnotations + `[ApiController]` | Validação automática nos dois; o formato do 400 precisou ser igualado na mão |
| JPA/Hibernate (`@Entity`, `JpaRepository`) | EF Core (`DbContext`, LINQ) | LINQ traduz pra SQL e lê melhor que método derivado; rastreamento de entidade é parecido |
| `ddl-auto=update` | `EnsureCreated()` | Mesmo perigo: em produção quem manda é migration versionada |
| Spring Security central (`SecurityFilterChain`) | `AddAuthentication().AddJwtBearer()` + `[Authorize(Roles=...)]` | Regra da porta declarada na rota aqui; centralizada lá |
| JJWT + BCrypt do Spring | `JwtSecurityTokenHandler` + BCrypt.Net | Mesmo JWT HS256, mesmo hash — token de uma API tem o formato da outra |
| `@RestControllerAdvice` | `InvalidModelStateResponseFactory` + eventos do JwtBearer | Erro padronizado exige mais montagem manual no .NET |
| springdoc (`/swagger-ui.html`) | Swashbuckle (`/swagger`) | Os dois geram do código; rota nova entra sozinha |
| JUnit 5 + MockMvc + H2 | xUnit + `WebApplicationFactory` + SQLite temporário | Mesma ideia: API inteira em memória, banco descartável |
| `Optional<T>`, streams | `T?` (nullable), LINQ, `async/await` | `async/await` de verdade volta a parecer com JS — o Java clássico é síncrono |
| `java -jar` (servidor embutido) | `dotnet run` / executável publicado | Um arquivo pra rodar nos dois |
| MySQL via Docker Compose | SQLite em arquivo | Aqui roda sem servidor de banco; trocar é string de conexão + provider |

O que transfere sem mudar: HTTP/REST, o contrato da API, JWT, BCrypt, testes
de integração e a arquitetura em camadas. O que é novo de verdade no .NET:
LINQ como linguagem de consulta, `async/await` em tudo e a injeção de
dependência nativa sem anotação.

## Fora do escopo

Igual às outras versões: pedidos e pagamentos reais não são declarados na
loja atual e não entram aqui pra inflar a entrega.

## Autora

Larissa Carvalho — desenvolvedora full-stack (React, TypeScript, Next.js,
Node.js) aprendendo Java, Angular e .NET em público, um projeto de cada vez.
[GitHub](https://github.com/larissakcarvalho) ·
[LinkedIn](https://www.linkedin.com/in/larissa-carvalho-b77b4a1a2/)
