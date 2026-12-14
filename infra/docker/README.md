# Local Docker stack

Copy `.env.example` to `.env` and replace the placeholder credentials:

```powershell
Copy-Item .env.example .env
```

From this directory, start the services in the background and inspect their
status:

```sh
docker compose up -d
docker compose ps
```

Stop the services while retaining the PostgreSQL data volume:

```sh
docker compose down
```

To also delete the PostgreSQL data volume, run `docker compose down -v`.
