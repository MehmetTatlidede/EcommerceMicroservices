FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["StockService/StockService.csproj", "StockService/"]
COPY ["Shared/", "Shared/"]
RUN dotnet restore "StockService/StockService.csproj"
COPY . .
RUN dotnet publish "StockService/StockService.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
RUN mkdir -p logs
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "StockService.dll"]
