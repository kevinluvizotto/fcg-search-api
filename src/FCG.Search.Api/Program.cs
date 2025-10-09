using FCG.Search.Api.Models;
using Nest; // Biblioteca do Elasticsearch
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// ==========================
// 🔍 Configuração do Elasticsearch
// ==========================
var settings = new ConnectionSettings(new Uri("http://localhost:9200"))
    .DefaultIndex("games") // nome do índice padrão
    .PrettyJson();

var elasticClient = new ElasticClient(settings);
builder.Services.AddSingleton<IElasticClient>(elasticClient);

// ==========================
// 🌍 Configuração básica da API
// ==========================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

// ==========================
// ✅ Endpoint de Health Check
// ==========================
app.MapGet("/health", () => Results.Ok("FCG Search API OK"));

// ==========================
// 🔍 Endpoint: Buscar jogos
// ==========================
app.MapGet("/search", async ([FromQuery] string q, IElasticClient client) =>
{
    if (string.IsNullOrWhiteSpace(q))
        return Results.BadRequest(new { error = "O parâmetro 'q' é obrigatório." });

    var response = await client.SearchAsync<GameDocument>(s => s
        .Query(qs => qs
            .MultiMatch(m => m
                .Fields(f => f
                    .Field(ff => ff.Title)
                    .Field(ff => ff.Description)
                    .Field(ff => ff.Genre))
                .Query(q)))
        .Size(20)
    );

    return Results.Ok(response.Documents);
})
.WithName("SearchGames")
.WithDescription("Busca full-text por título, descrição ou gênero de jogos.")
.Produces<IEnumerable<GameDocument>>(200);

// ==========================
// 📊 Endpoint: Top Jogos / Métricas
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

    var topGenres = response.Aggregations.Terms("top_genres")
        ?.Buckets.Select(b => new { Genre = b.Key, Count = b.DocCount }) ?? [];

    var avgPrice = response.Aggregations.Average("avg_price")?.Value ?? 0;

    return Results.Ok(new
    {
        TopGenres = topGenres,
        AveragePrice = avgPrice
    });
})
.WithName("TopGamesAnalytics")
.WithDescription("Retorna gêneros mais populares e média de preços.")
.Produces(200);

// ==========================
// 🚀 Inicialização
// ==========================
app.Run();
