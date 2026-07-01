FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY SleepOps.csproj ./
RUN dotnet restore SleepOps.csproj

COPY . ./
RUN dotnet publish SleepOps.csproj \
    --configuration Release \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN mkdir -p /data
COPY --from=build /app/publish ./

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD dotnet SleepOps.dll --healthcheck http://127.0.0.1:8080/health || exit 1

ENTRYPOINT ["dotnet", "SleepOps.dll"]
