FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copia apenas os projetos existentes
COPY src/FCG.Search.Api/FCG.Search.Api.csproj ./src/FCG.Search.Api/
COPY src/FCG.Search.Indexer/FCG.Search.Indexer.csproj ./src/FCG.Search.Indexer/

RUN dotnet restore ./src/FCG.Search.Api/FCG.Search.Api.csproj

# Copia tudo e publica
COPY . .
RUN dotnet publish src/FCG.Search.Api/FCG.Search.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

EXPOSE 80
ENTRYPOINT ["dotnet", "FCG.Search.Api.dll"]
