using FCG.Search.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Nest;
using System.Net.Http.Json;

var builder = WebApplication.CreateBuilder(args);

// ==========================
// ⚙️ Configuração do Elasticsearch
// ==========================

// 🔧 Lê a URL do Elasticsearch a partir de variável de ambiente
var elasticUri = Environment.GetEnvironmentVariable("ELASTIC_URL")
                 ?? "http://localhost:9200"; // fallback apenas para debug local

Console.WriteLine($"🔗 [Elastic] Endpoint configurado: {elasticUri}");

var settings = new ConnectionSettings(new Uri(elasticUri))
    .DefaultIndex("games")
    .PrettyJson()
    .DisableDirectStreaming()
    .DisablePing()
    .ThrowExceptions();

var elasticClient = new ElasticClient(settings);
builder.Services.AddSingleton<IElasticClient>(elasticClient);

// ==========================
// 🌍 Configuração da API
// ==========================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();
app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();

// ==========================
// ✅ Health Check
// ==========================
app.MapGet("/health", () => Results.Ok("✅ FCG Search API OK!"));

// ==========================
// 🔍 Busca Full-Text
// ==========================
app.MapGet("/search", async ([FromQuery] string q, IElasticClient client) =>
{
    if (string.IsNullOrWhiteSpace(q))
        return Results.BadRequest(new { error = "O parâmetro 'q' é obrigatório." });

    q = q.Trim();

    try
    {
        var response = await client.SearchAsync<GameDocument>(s => s
            .Query(qs => qs
                .Bool(b => b
                    .Should(
                        bs => bs.MatchPhrasePrefix(m => m.Field(f => f.Title).Query(q).Boost(5)),
                        bs => bs.MultiMatch(mm => mm
                            .Fields(f => f
                                .Field(p => p.Title, 3.0)
                                .Field(p => p.Description, 1.5)
                                .Field(p => p.Genre, 1.0))
                            .Query(q)
                            .Operator(Operator.And)
                        ),
                        bs => bs.Match(m => m
                            .Field(f => f.Title)
                            .Query(q)
                            .Fuzziness(Fuzziness.EditDistance(1))
                            .Boost(1.5)
                        )
                    )
                    .MinimumShouldMatch(1)
                )
            )
            .Size(20)
        );

        if (!response.IsValid)
        {
            var error = response.OriginalException?.ToString()
                        ?? response.ServerError?.Error?.Reason
                        ?? "Erro desconhecido ao consultar Elasticsearch.";

            Console.WriteLine($"❌ [Elastic] {error}");
            return Results.Problem($"Erro ao consultar Elasticsearch: {error}");
        }

        return Results.Ok(response.Documents);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ [Elastic-EX] {ex.Message}");
        return Results.Problem($"Erro ao consultar Elasticsearch: {ex.Message}");
    }
})
.WithName("SearchGames")
.WithDescription("Busca full-text por título, descrição ou gênero, priorizando exatidão e relevância.")
.Produces<IEnumerable<GameDocument>>(200)
.ProducesProblem(500);

// ==========================
// 📊 Analytics – Gêneros e Média de Preço
// ==========================
app.MapGet("/analytics/top", async (IElasticClient client) =>
{
    var response = await client.SearchAsync<GameDocument>(s => s
        .Size(0)
        .Aggregations(a => a
            .Terms("top_genres", t => t.Field(f => f.Genre.Suffix("keyword")).Size(5))
            .Average("avg_price", a => a.Field(f => f.Price))
        )
    );

    var topGenres = response.Aggregations.Terms("top_genres")?.Buckets
        .Select(b => new { Genre = b.Key, Count = b.DocCount });

    var avgPrice = response.Aggregations.Average("avg_price")?.Value ?? 0;

    return Results.Ok(new { TopGenres = topGenres, AveragePrice = avgPrice });
})
.WithName("TopGamesAnalytics")
.WithDescription("Retorna os gêneros mais populares e o preço médio.")
.Produces(200);

// ==========================
// 💰 Analytics – Faixas de Preço
// ==========================
app.MapGet("/analytics/prices", async (IElasticClient client) =>
{
    var response = await client.SearchAsync<GameDocument>(s => s
        .Size(0)
        .Aggregations(a => a
            .Range("price_ranges", r => r
                .Field(f => f.Price)
                .Ranges(
                    r1 => r1.To(100),
                    r2 => r2.From(100).To(200),
                    r3 => r3.From(200).To(300),
                    r4 => r4.From(300)
                )
            )
        )
    );

    var buckets = response.Aggregations.Range("price_ranges")?.Buckets
        .Select(b => new { Faixa = b.Key, Quantidade = b.DocCount });

    return Results.Ok(buckets);
})
.WithName("PriceRangeAnalytics")
.WithDescription("Agrupa jogos por faixa de preço.")
.Produces(200);

// ==========================
// 🎮 Recomendações – Jogos Similares (versão NEST 8.15 FINAL)
// ==========================
app.MapGet("/recommendations/similar/{id}", async (string id, IElasticClient client) =>
{
    if (!Guid.TryParse(id, out Guid gameId))
        return Results.BadRequest(new { error = "Id inválido." });

    var response = await client.SearchAsync<GameDocument>(s => s
        .Query(q => q
            .MoreLikeThis(mlt => mlt
                .Fields(f => f
                    .Field(ff => ff.Title)
                    .Field(ff => ff.Description)
                    .Field(ff => ff.Genre)
                )
                // ✅ versão correta para NEST 8.15 usando LikeDescriptor
                .Like(l => l
                    .Document(d => d.Id(gameId.ToString()).Index("games"))
                )
                .MaxQueryTerms(25)
                .MinimumShouldMatch("30%")
                .BoostTerms(2.0)
            )
        )
        .Size(5)
    );

    if (!response.IsValid)
        return Results.Problem($"Erro ao consultar recomendações: {response.OriginalException?.Message}");

    return Results.Ok(response.Documents);
})
.WithName("SimilarGames")
.WithDescription("Retorna jogos similares com base em título, descrição e gênero.")
.Produces<IEnumerable<GameDocument>>(200);

// ==========================
// 🔄 Reindexação – Atualizar dados do Elasticsearch
// ==========================
app.MapPost("/reindex", async (IElasticClient client) =>
{
    var apiUrl = "https://fcg-apim-fiap-klztt01.azure-api.net";
    var http = new HttpClient { BaseAddress = new Uri(apiUrl) };

    try
    {
        Console.WriteLine("🔐 Autenticando no APIM...");
        var loginPayload = new
        {
            email = "admin1@test.com",
            passwordHash = "P@ssw0rdF510"
        };

        var loginResp = await http.PostAsJsonAsync("/users/login", loginPayload);

        if (!loginResp.IsSuccessStatusCode)
            return Results.Problem($"Falha no login do APIM: {loginResp.StatusCode}");

        var loginJson = await loginResp.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        var token = loginJson?["token"];

        if (string.IsNullOrEmpty(token))
            return Results.Problem("Token JWT não retornado pela API.");

        http.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        Console.WriteLine("✅ Autenticação bem-sucedida.");

        Console.WriteLine("📡 Obtendo jogos do APIM...");
        var response = await http.GetFromJsonAsync<List<GameDocument>>("/games/games");

        if (response == null || response.Count == 0)
            return Results.BadRequest(new { message = "Nenhum jogo encontrado na API." });

        var indexName = "games";

        await client.Indices.DeleteAsync(indexName);
        await client.Indices.CreateAsync(indexName, c => c.Map<GameDocument>(m => m.AutoMap()));

        var bulk = await client.BulkAsync(b => b.Index(indexName).IndexMany(response));

        if (bulk.Errors)
            return Results.Problem("Ocorreram erros durante a reindexação.");

        return Results.Ok(new { message = $"✅ {response.Count} jogos reindexados com sucesso!" });
    }
    catch (Exception ex)
    {
        return Results.Problem($"❌ Erro ao reindexar: {ex.Message}");
    }
})
.WithName("ReindexGames")
.WithDescription("Reindexa todos os jogos no Elasticsearch a partir da API de origem via APIM autenticado.")
.Produces(200)
.ProducesProblem(500);

// ==========================
// 🚀 Inicialização
// ==========================
app.Run();