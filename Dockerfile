FROM node:22-alpine AS web-build
ARG APP_VERSION=2.0.10
ARG GIT_COMMIT=local
ENV APP_VERSION=${APP_VERSION}
ENV GIT_COMMIT=${GIT_COMMIT}
WORKDIR /src/web
COPY src/Frpm.Web/package.json src/Frpm.Web/package-lock.json ./
RUN npm ci
COPY src/Frpm.Web ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY NuGet.Config Frpm.slnx Directory.Build.props ./
COPY src ./src
COPY --from=web-build /src/Frpm/wwwroot ./src/Frpm/wwwroot
RUN dotnet restore src/Frpm/Frpm.csproj
RUN dotnet publish src/Frpm/Frpm.csproj -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data \
    && chown -R app:app /data /app
USER app
COPY --from=build --chown=app:app /app/publish .
ENV ASPNETCORE_URLS=http://+:18180 \
    ConnectionStrings__DefaultConnection="Data Source=/data/frpm.db" \
    Frpm__Storage__DataDirectory=/data \
    Frpm__MeFrp__DnsServer=auto
EXPOSE 18180
VOLUME ["/data"]
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 CMD curl --fail http://127.0.0.1:18180/health || exit 1
ENTRYPOINT ["dotnet", "Frpm.dll"]
