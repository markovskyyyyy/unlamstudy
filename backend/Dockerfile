# Imágenes fijadas a un tag de parche y su digest de manifiesto para que el build
# sea reproducible y no herede una actualización flotante no revisada.
# Al actualizar .NET, cambiar el tag y el digest juntos (MCR > tag > digest).
FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build
WORKDIR /src

COPY UnlamStudy.sln ./
COPY UnlamStudy.Domain/UnlamStudy.Domain.csproj UnlamStudy.Domain/
COPY UnlamStudy.Application/UnlamStudy.Application.csproj UnlamStudy.Application/
COPY UnlamStudy.Infrastructure/UnlamStudy.Infrastructure.csproj UnlamStudy.Infrastructure/
COPY UnlamStudy.Api/UnlamStudy.Api.csproj UnlamStudy.Api/

RUN dotnet restore UnlamStudy.Api/UnlamStudy.Api.csproj

COPY . .
RUN dotnet publish UnlamStudy.Api/UnlamStudy.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0.9-noble@sha256:7644f992230d35cf230017189d4038c0ae0f7388b13f4f7ae1900a155bafb597 AS final
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "UnlamStudy.Api.dll"]
