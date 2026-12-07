# Imagem da API para o Render. O site (Blazor) não entra aqui: ele vai para o GitHub Pages.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Faturas.Shared/Faturas.Shared.csproj src/Faturas.Shared/
COPY src/Faturas.Api/Faturas.Api.csproj src/Faturas.Api/
RUN dotnet restore src/Faturas.Api/Faturas.Api.csproj
COPY src/Faturas.Shared/ src/Faturas.Shared/
COPY src/Faturas.Api/ src/Faturas.Api/
RUN dotnet publish src/Faturas.Api/Faturas.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Faturas.Api.dll"]
