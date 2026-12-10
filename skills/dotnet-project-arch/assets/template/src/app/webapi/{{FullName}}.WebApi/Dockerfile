FROM mcr.microsoft.com/dotnet/sdk:11.0 AS publish
WORKDIR /src
COPY . .
RUN dotnet publish src/app/webapi/{{FullName}}.WebApi/{{FullName}}.WebApi.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=publish /out .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "{{FullName}}.WebApi.dll"]