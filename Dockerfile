# ==============================================================================
# Etapa 1: Build y Publish (SDK .NET 10.0)
# ==============================================================================
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copiar primero únicamente los 5 archivos .csproj para maximizar la caché de capas
COPY ["SisPH.Entidades/SisPH.Entidades.csproj", "SisPH.Entidades/"]
COPY ["SisPH.Seguridad/SisPH.Seguridad.csproj", "SisPH.Seguridad/"]
COPY ["SisPH.Datos/SisPH.Datos.csproj", "SisPH.Datos/"]
COPY ["SisPH.Negocio/SisPH.Negocio.csproj", "SisPH.Negocio/"]
COPY ["SisPH.Web/SisPH.Web.csproj", "SisPH.Web/"]

RUN dotnet restore "SisPH.Web/SisPH.Web.csproj"

# Copiar el código fuente completo y publicar en modo Release
COPY . .
RUN dotnet publish "SisPH.Web/SisPH.Web.csproj" \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

# ==============================================================================
# Etapa 2: Runtime ASP.NET Core 10.0 (usuario no-root 'app')
# ==============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Copiar artefactos publicados (incluye wwwroot/uploads inicial si existe)
COPY --from=build /app/publish .

# Crear directorios persistentes, enlazar /logs -> /app/logs (Program.cs usa ../logs)
# y otorgar permisos al usuario no-root 'app' antes de cambiar de usuario
RUN mkdir -p /app/wwwroot/uploads /app/logs \
    && ln -s /app/logs /logs \
    && chown -R app:app /app/wwwroot/uploads /app/logs

USER app

EXPOSE 8080
EXPOSE 8443

ENTRYPOINT ["dotnet", "SisPH.Web.dll"]
