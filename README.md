# 🕵️‍♂️ FCG.Search.Api  
**Módulo de Busca e Recomendações da FIAP Cloud Games (Fase 3)**  

API responsável por indexar, consultar e recomendar jogos usando **Elasticsearch**.  
Desenvolvido em **.NET 8** com **Minimal API** e **NEST 8.15**, totalmente integrado ao ecossistema FCG.

---

## 🧱 Estrutura do Projeto

| Projeto | Descrição |
|----------|------------|
| `FCG.Search.Api` | API de busca e analytics integrada ao Elasticsearch |
| `FCG.Search.Indexer` | Indexador que popula o índice `games` com dados do APIM |
| `FCG.Search.Api.Models` | Modelos de domínio compartilhados (`GameDocument`) |

---

## ⚙️ Requisitos

| Componente | Versão recomendada |
|-------------|--------------------|
| .NET SDK | 8.0+ |
| Docker | 24+ |
| Elasticsearch | 8.15.0 |
| NEST | 8.15.0 |
| Windows ou WSL2 com suporte a containers | ✅ |

---

## 🚀 Execução local

### 1️⃣ Subir o Elasticsearch via Docker
```bash
docker rm -f elasticsearch
docker run -d --name elasticsearch `
  -p 9200:9200 `
  -e "discovery.type=single-node" `
  -e "xpack.security.enabled=false" `
  docker.elastic.co/elasticsearch/elasticsearch:8.15.0
```

### 2️⃣ Executar o Indexador
```bash
dotnet run --project .\src\FCG.Search.Indexer\
```

👉 Isso carrega os jogos via APIM (`/games/games`) e popula o índice `games`.

### 3️⃣ Subir a Search API
```bash
dotnet run --project .\src\FCG.Search.Api\
```

A API ficará disponível em:
👉 **http://localhost:5212/swagger**

---

## 🔍 Endpoints Principais

### ✅ Health Check
`GET /health`
> Verifica se a API está operacional.  
**Resposta:**
```json
"✅ FCG Search API OK!"
```

---

### 🔎 Busca Full-Text
`GET /search?q=Fifa`
> Busca jogos por título, descrição ou gênero.  
**Retorno:**
```json
[
  {
    "id": "a4c7cea8-6a40-4589-af94-01520401168e",
    "title": "Fifa24",
    "genre": "Sports",
    "price": 159.99
  },
  {
    "id": "73531a33-4f8a-4e57-b27f-ed487e28aff6",
    "title": "Fifa25",
    "genre": "Sports",
    "price": 299.99
  }
]
```

---

### 🎮 Recomendações (More Like This)
`GET /recommendations/similar/{id}`
> Retorna jogos semelhantes com base em título, descrição e gênero.  
**Exemplo:**
```bash
GET /recommendations/similar/a4c7cea8-6a40-4589-af94-01520401168e
```

**Retorno:**
```json
[
  {
    "title": "Fifa25",
    "genre": "Sports"
  },
  {
    "title": "F1® 24",
    "genre": "Racing"
  }
]
```

---

### 📊 Analytics – Gêneros e Média de Preço
`GET /analytics/top`
> Retorna gêneros mais populares e média de preço dos jogos.

**Retorno:**
```json
{
  "topGenres": [
    { "genre": "Sports", "count": 2 },
    { "genre": "Action-Adventure", "count": 3 }
  ],
  "averagePrice": 189.99
}
```

---

### 💰 Analytics – Faixas de Preço
`GET /analytics/prices`
> Agrupa os jogos por faixa de preço (0–100, 100–200, etc.)

**Retorno:**
```json
[
  { "faixa": "*-100.0", "quantidade": 0 },
  { "faixa": "100.0-200.0", "quantidade": 4 },
  { "faixa": "200.0-300.0", "quantidade": 2 },
  { "faixa": "300.0-*", "quantidade": 1 }
]
```

---

### 🔄 Reindexação
`POST /reindex`
> Recria o índice `games` e repovoa os dados a partir da API Gateway.

**Retorno:**
```json
{ "message": "✅ 10 jogos reindexados com sucesso!" }
```

---

## 🧠 Arquitetura

```
┌───────────────────────────┐
│  FCG.Games.Api            │  →  Dados dos jogos
└──────────────┬────────────┘
               │
               ▼
┌───────────────────────────┐
│  FCG.Search.Indexer       │  →  Popula índice "games"
└──────────────┬────────────┘
               │
               ▼
┌───────────────────────────┐
│  Elasticsearch 8.15.0     │
└──────────────┬────────────┘
               │
               ▼
┌───────────────────────────┐
│  FCG.Search.Api           │  →  /search, /analytics, /recommendations
└───────────────────────────┘
```

---

## 🐳 Docker (build local)
```bash
docker build -t fcg-search-api:latest -f .\src\FCG.Search.Api\Dockerfile .
docker run -d -p 5212:80 --name fcg-search fcg-search-api:latest
```

---

## ☁️ Publicação (Azure Web App)

> O CI/CD será configurado com Azure DevOps usando **YAML pipeline**  
> para build, push e deploy da imagem Docker no Azure Container Registry e Web App.

---

## 🧾 Licença
MIT License © 2025 — Desenvolvido por **Kevin Luvizotto** para o **FIAP Tech Challenge - Pós Software Architecture (.NET)**  
