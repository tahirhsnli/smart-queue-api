# Run SmartQueue with Docker Compose

Use Docker with the Compose plugin in Linux container mode. Copy `.env.example` to `.env` if it does not already exist, then set the PostgreSQL credentials. Use simple database and user names (letters, digits, and underscores) and a generated URL-safe password. The sample values are placeholders.

```sh
docker compose -f compose.full.yml up --build --wait
```

The API is available at `http://127.0.0.1:8080` by default. `GET /health/ready` checks the PostgreSQL connection. Change `SMARTQUEUE_API_PORT` in `.env` if the host port is in use. This setup uses local HTTP and keeps the PostgreSQL port inside the Compose network.

Compose waits for PostgreSQL to be healthy, runs `dotnet SmartQueue.Api.dll --migrate` in a one-shot service, and starts the API after migration exits successfully. The migration service applies pending EF Core migrations using the same image as the API. Regular API startup does not run migrations. For an explicit migration without starting the API, run `docker compose -f compose.full.yml build api` and then `docker compose -f compose.full.yml run --rm migrate`.

`docker compose -f compose.full.yml down` stops the system and retains its data. The existing `docker-compose.yml` still runs just PostgreSQL for the local API workflow. The full setup uses its own Compose project (`smartqueue-full` by default) and named volume. Use `-p <project>` with an explicit env file for an isolated deployment check.
