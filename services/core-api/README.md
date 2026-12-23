# Core API

The menu read cache uses Redis configuration keys `Redis:Host`, `Redis:Port`, and
`Redis:Password`. In development, set these with user-secrets from the repository
root; use the same password configured for the Redis service in
`infra/docker/.env`.

```powershell
dotnet user-secrets set "Redis:Host" "localhost" --project services\core-api\src\ServeSphere.Api\ServeSphere.Api.csproj
dotnet user-secrets set "Redis:Port" "6379" --project services\core-api\src\ServeSphere.Api\ServeSphere.Api.csproj
dotnet user-secrets set "Redis:Password" "<REDIS_PASSWORD>" --project services\core-api\src\ServeSphere.Api\ServeSphere.Api.csproj
```

In deployed environments, provide the same settings through the configuration
provider or environment variables `Redis__Host`, `Redis__Port`, and
`Redis__Password`. Redis failures fall back to the database; menu cache entries
expire after 30 seconds.
