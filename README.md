# SmartQueue API

SmartQueue is a REST API for a shared service center queue. Customers enter as `Waiting`. Calling the next customer moves them to `Serving`; serving customers can be completed, and waiting customers can be cancelled.

## Run with Docker Compose

Install Docker with the Compose plugin in Linux container mode. Copy `.env.example` to `.env` if it does not already exist, then replace the example password with a generated URL-safe value.

```sh
docker compose -f compose.full.yml up --build --wait
curl http://127.0.0.1:8080/health/ready
curl http://127.0.0.1:8080/api/queue
```

Compose runs the EF Core migrations before the API starts. PostgreSQL is available to the Compose services, and the API is bound to host loopback. Stop the stack with `docker compose -f compose.full.yml down` to preserve its data. See the [Docker run guide](docs/DOCKER.md) for the migration command and port configuration.

## Run the API locally

Install the .NET 10 SDK and Docker with the Compose plugin in Linux container mode. From the repository root, copy `.env.example` to `.env` if `.env` does not already exist. For a new database, replace the example `POSTGRES_PASSWORD` with a generated URL-safe password. If you already have a local database, keep its existing credentials.

Start PostgreSQL and check that it accepts TCP connections. The probe runs inside the container, where PostgreSQL listens on port `5432`. If it does not report `accepting connections` yet, repeat the probe before running the migration.

```sh
docker compose up --wait postgres
docker compose exec -T postgres pg_isready -h 127.0.0.1 -U smartqueue_user -d smartqueue
```

The next commands use the sample database name and user. If you changed `POSTGRES_DB` or `POSTGRES_USER` in `.env`, update both the probe and the connection string to match. Replace `REPLACE_ME` with the value of `POSTGRES_PASSWORD`. The local API connects through host port `5433`.

```sh
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' 'Host=127.0.0.1;Port=5433;Database=smartqueue;Username=smartqueue_user;Password=REPLACE_ME' --project src/SmartQueue.Api
dotnet run --project src/SmartQueue.Api --launch-profile https -- --migrate
dotnet run --project src/SmartQueue.Api --launch-profile https
```

Swagger UI is available at `https://localhost:7036/swagger` in Development. Use `dotnet dev-certs https --trust` if the local development certificate still needs to be trusted.

## Queue endpoints

| Method and path | Result |
| --- | --- |
| `POST /api/queue` | `201` and a `Location` header. Send `{ "name": "Ali" }`. Invalid input returns `400`. |
| `GET /api/queue` | `200` with waiting entries ordered by ID. |
| `GET /api/queue/{id}` | `200` with an entry of any status, or `404`. |
| `POST /api/queue/next` | `200` with the claimed entry, or `204` when no unlocked waiting entry is available. |
| `DELETE /api/queue/{id}` | `204` after logical cancellation or if already cancelled, `404` if missing, `409` for an invalid transition. |
| `POST /api/queue/{id}/complete` | `200` with the completed entry, including repeated completion, `404` if missing, `409` for an invalid transition. |

Entry responses contain `id`, `name`, `createdAt` (UTC), `status`, and `position`. Position starts at 1 for waiting entries and is `null` for other statuses. Errors use Problem Details.

## Persistence and concurrent requests

The API uses ASP.NET Core controllers, an Application service, and an Infrastructure repository backed by EF Core, Npgsql, and PostgreSQL 17. The `queue_entries` table stores a generated `bigint` ID, name, creation timestamp, and status. A `(status, id)` index supports finding waiting entries in ID order.

`call-next` selects the oldest unlocked `Waiting` row with `FOR UPDATE SKIP LOCKED` and updates it to `Serving` in the same SQL statement. The row lock prevents concurrent callers from both claiming that row. Under contention an older locked row can be skipped and `204` can be temporary. Cancel and complete use conditional updates that require the expected starting status.

## Run the tests

```sh
dotnet test SmartQueue.slnx
```

The xUnit unit tests run without Docker. The integration suite starts its own PostgreSQL 17 container through Testcontainers and applies repository migrations to isolated databases. It covers the HTTP contract and concurrency scenarios including a transaction that holds a row lock while the API calls `call-next`.
