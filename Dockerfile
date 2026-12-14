FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Stitch.csproj ./
RUN dotnet restore Stitch.csproj
COPY . .
RUN dotnet publish Stitch.csproj -c Release --no-restore -o /publish -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build --chown=$APP_UID:$APP_UID /publish/ ./
ENV ASPNETCORE_ENVIRONMENT=Production PORT=10000
EXPOSE 10000
USER $APP_UID
ENTRYPOINT ["dotnet", "Stitch.dll"]
