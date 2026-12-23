# Production API image. Same pinned bases and build as deploy/qa/Dockerfile.application, except:
# - Steam linking stays locked: SteamLinkingQaEligible is QA-only until the owner approves it here.
# - Memory is bounded for a 512 MiB container (spec 039, GL-24).
FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/sdk:10.0-noble@sha256:de4fe90a98845d75910b9769662465c84de1a934665c431279d1382b2bddc02b AS build
WORKDIR /source
COPY src/backend/GameLibrary.Core/ src/backend/GameLibrary.Core/
COPY src/backend/GameLibrary.Api/ src/backend/GameLibrary.Api/
COPY tools/cover-native/ tools/cover-native/
RUN bash tools/cover-native/prepare.sh linux-x64
RUN dotnet restore src/backend/GameLibrary.Api/GameLibrary.Api.csproj --locked-mode
RUN dotnet publish src/backend/GameLibrary.Api/GameLibrary.Api.csproj -c Release -r linux-x64 --self-contained false --no-restore -o /published -p:PublishTrimmed=false -p:PublishSingleFile=false

FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/aspnet:10.0-noble@sha256:de0ee358cdd672f7017a003bed21e9ac9ed48a27c922a59b18175b6e82fa7fee
WORKDIR /app
COPY --from=build /published/ ./
COPY deploy/qa/openssl-tls13.cnf /etc/ssl/openssl.cnf
# GC heap limit is hexadecimal bytes: 0xC800000 = 200 MiB. The rest of the container is
# left to native image decoding. MALLOC_ARENA_MAX bounds glibc's per-thread memory pools.
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=10000 \
    DOTNET_GCHeapHardLimit=0xC800000 \
    MALLOC_ARENA_MAX=2 \
    CoverUploads__Enabled=false \
    CoverUploads__AllowLocalHttp=false \
    E2E__Auth__Enabled=false \
    E2E__CoverUploads__Enabled=false \
    E2E__CoverImageSearch__Enabled=false \
    E2E__SteamIntegration__Enabled=false \
    SteamIntegration__Enabled=false
EXPOSE 10000
USER $APP_UID
# No migration command, credentials, test endpoints or automatic schema initialization.
ENTRYPOINT ["dotnet", "GameLibrary.Api.dll"]
