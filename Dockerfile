# Libreglot.Api. Build from the repository root: docker build -t libreglot-api .
# Settings come from environment variables: ConnectionStrings__Libreglot, Clients__Origins__0, Authentication__Google__ClientId…
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Libreglot.Api -c Release -o /app -p:SkipTailwind=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Libreglot.Api.dll"]
