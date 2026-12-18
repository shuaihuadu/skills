FROM mcr.microsoft.com/dotnet/sdk:11.0 AS publish
WORKDIR /src
COPY . .
RUN dotnet publish src/providers/persistence/{{FullName}}.Migrator/{{FullName}}.Migrator.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/runtime:11.0
WORKDIR /app
COPY --from=publish /out .
USER $APP_UID
ENTRYPOINT ["dotnet", "{{FullName}}.Migrator.dll"]
