using System.Net.Http.Json;
using FCG.Search.Indexer.Models;
using Nest;

// ======================================================
// 🔍 FCG.Search.Indexer - Elasticsearch Local Bootstrap
// ======================================================

Console.WriteLine("🚀 Iniciando indexação dos jogos no Elasticsearch...");

var elasticUri = new Uri("http://localhost:9200");

// ⚙️ Configuração do cliente Elasticsearch
var settings = new ConnectionSettings(elasticUri)
    .DefaultIndex("games")
    .DisableDirectStreaming()
    .PrettyJson();

var client = new ElasticClient(settings);

// 🔎 Testa a conexão
try
{
    var ping = await client.PingAsync();
    if (!ping.IsValid)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("❌ Falha ao conectar ao Elasticsearch!");
        Console.WriteLine($"   ➜ Erro: {ping.OriginalException?.Message}");
        Console.ResetColor();
        return;
    }

    Console.ForegroundColor = ConsoleColor.Green;
    Console.WriteLine("✅ Conectado ao Elasticsearch com sucesso.");
    Console.ResetColor();
}
catch (Exception ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine("❌ Erro ao tentar conectar ao Elasticsearch:");
    Console.WriteLine($"   ➜ {ex.Message}");
    Console.ResetColor();
    return;
}

// ======================================================
// 🌐 API - Autenticação e obtenção dos jogos via APIM
// ======================================================

var apiUrl = "https://fcg-apim-fiap-klztt.azure-api.net";
var loginData = new
{
    email = "admin1@test.com",          
    passwordHash = "P@ssw0rdF510"       
};

var http = new HttpClient { BaseAddress = new Uri(apiUrl) };

Console.WriteLine($"🔐 Autenticando usuário no APIM ({apiUrl}/users/login)...");
string? token = null;

try
{
    var loginResponse = await http.PostAsJsonAsync("/users/login", loginData);
    if (!loginResponse.IsSuccessStatusCode)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"❌ Falha no login: {loginResponse.StatusCode}");
        Console.ResetColor();
        var errorBody = await loginResponse.Content.ReadAsStringAsync();
        Console.WriteLine($"📄 Resposta: {errorBody}");
        return;
    }

    var loginJson = await loginResponse.Content.ReadFromJsonAsync<Dictionary<string, object>>();
    token = loginJson?["token"]?.ToString();

    if (string.IsNullOrEmpty(token))
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("❌ Token JWT não retornado pela API!");
        Console.ResetColor();
        return;
    }

    Console.ForegroundColor = ConsoleColor.Green;
    Console.WriteLine("✅ Login bem-sucedido, token JWT obtido.");
    Console.ResetColor();
}
catch (Exception ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"❌ Erro ao autenticar: {ex.Message}");
    Console.ResetColor();
    return;
}

// Adiciona o token nas requisições seguintes
http.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

Console.WriteLine($"🌍 Obtendo jogos via APIM: {apiUrl}/games ...");
List<GameDocument>? games = null;

try
{
    games = await http.GetFromJsonAsync<List<GameDocument>>("/games/games");
}
catch (Exception ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"❌ Erro ao buscar jogos da API: {ex.Message}");
    Console.ResetColor();
    return;
}

if (games == null || games.Count == 0)
{
    Console.WriteLine("⚠️ Nenhum jogo encontrado na API.");
    return;
}

Console.WriteLine($"📦 {games.Count} jogos obtidos. Iniciando indexação...");

// ======================================================
// 🧱 Criação do índice e indexação em massa
// ======================================================

var indexName = "games";
var indexExists = await client.Indices.ExistsAsync(indexName);

if (!indexExists.Exists)
{
    var createIndexResponse = await client.Indices.CreateAsync(indexName, c => c
        .Map<GameDocument>(m => m.AutoMap())
    );

    if (createIndexResponse.IsValid)
        Console.WriteLine($"🆕 Índice '{indexName}' criado com sucesso.");
    else
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"❌ Erro ao criar índice '{indexName}': {createIndexResponse.OriginalException?.Message}");
        Console.ResetColor();
        return;
    }
}
else
{
    Console.WriteLine($"ℹ️ Índice '{indexName}' já existe.");
}

var bulkResponse = await client.BulkAsync(b => b
    .Index(indexName)
    .IndexMany(games)
);

if (bulkResponse.Errors)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine("❌ Ocorreram erros durante a indexação:");
    foreach (var item in bulkResponse.ItemsWithErrors)
        Console.WriteLine($"   - {item.Error.Reason}");
    Console.ResetColor();
}
else
{
    Console.ForegroundColor = ConsoleColor.Green;
    Console.WriteLine($"✅ Indexação concluída com sucesso! {games.Count} documentos inseridos.");
    Console.ResetColor();
}

Console.WriteLine();
Console.WriteLine("🧠 Pronto! Agora você pode testar o endpoint `/search` na FCG.Search.Api.");
Console.WriteLine("📡 Elasticsearch ativo em: http://localhost:9200");
