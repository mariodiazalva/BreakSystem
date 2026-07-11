FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY BreakSystem.Web-main/BreakSystem.Web.csproj BreakSystem.Web-main/
RUN dotnet restore BreakSystem.Web-main/BreakSystem.Web.csproj
COPY BreakSystem.Web-main/ BreakSystem.Web-main/
WORKDIR /src/BreakSystem.Web-main
RUN dotnet publish BreakSystem.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "BreakSystem.Web.dll"]
