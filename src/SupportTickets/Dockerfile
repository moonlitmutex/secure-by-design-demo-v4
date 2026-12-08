FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /src
COPY . .
RUN dotnet publish SupportTickets.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15-noble AS final
WORKDIR /app
COPY --from=build /app/publish .
# The app runs as non-root and may only write to /data (tickets.db); /app stays read-only for it.
RUN mkdir /data && chown app:app /data
WORKDIR /data
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_CONTENTROOT=/app
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "/app/SupportTickets.dll"]
