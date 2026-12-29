FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /app
COPY global.json Directory.Build.props ./
COPY src/ src/
RUN dotnet publish src/Faturamento.Api -c Release -o /publicado

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /publicado .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Faturamento.Api.dll"]
