FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/ITManagement.API/ITManagement.API.csproj", "src/ITManagement.API/"]
COPY ["src/ITManagement.Application/ITManagement.Application.csproj", "src/ITManagement.Application/"]
COPY ["src/ITManagement.Domain/ITManagement.Domain.csproj", "src/ITManagement.Domain/"]
COPY ["src/ITManagement.Infrastructure/ITManagement.Infrastructure.csproj", "src/ITManagement.Infrastructure/"]
RUN dotnet restore "src/ITManagement.API/ITManagement.API.csproj"

COPY . .
WORKDIR "/src/src/ITManagement.API"
RUN dotnet build -c Release -o /app/build

FROM build AS publish
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
RUN mkdir -p /app/storage/simulation
# Volume cho file storage - khong duoc expose ra public
VOLUME ["/app/storage"]
COPY --from=publish /app/publish .
# Ho tro PORT dong cua Render va cong mac dinh 8080 cua Docker Compose
ENTRYPOINT ["sh", "-c", "export ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} && exec dotnet ITManagement.API.dll"]
