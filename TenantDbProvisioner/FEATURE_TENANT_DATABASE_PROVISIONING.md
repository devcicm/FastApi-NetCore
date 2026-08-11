# Feature: Tenant Database Provisioning

## Purpose

`TenantDbProvisioner` is an ASP.NET Core 8 internal component that creates and
tracks isolated SQL Server resources. Its stable resource identity is the pair
`(tenantId, resourceKey)`. This supports one-to-many allocation without mixing
credentials or data between tenants.

The component is intentionally a technical capability. It has no UI,
billing, lifecycle, or product policy logic. A caller is responsible for its
own authorization, durable command handling, retries, and secret storage.

## Runtime architecture

```mermaid
flowchart LR
    Caller[Authorized control plane] -->|HTTP + X-Provisioner-Key| Middleware
    Middleware -->|allowlist + fixed window limit| Endpoints
    Endpoints --> Provisioner[TenantDatabaseProvisioner]
    Provisioner --> Metadata[Metadata catalog]
    Provisioner --> Master[SQL Server master]
    Master --> Resource[Dedicated database + login + user]
    Provisioner --> Response[One-time secret response]
```

`Program.cs` registers a singleton `TenantDatabaseProvisioner`, a fixed-window
rate-limiter, and an access middleware before mapping endpoints. The
provisioner uses `Microsoft.Data.SqlClient` and reads its sensitive runtime
configuration from environment variables.

## HTTP contract

Every route passes through the same access middleware and requires
`X-Provisioner-Key`.

| Method | Route | Semantics |
| --- | --- | --- |
| `GET` | `/v1/databases/health` | Authenticated process and SQL reachability check. Returns `200` or `503`. |
| `POST` | `/v1/databases` | Creates one resource. Returns `201` and a one-time credential response. |
| `POST` | `/v1/databases/tenants` | Compatibility alias of the create route. |
| `GET` | `/v1/databases/tenants/{tenantId}` | Lists tenant resource metadata without password or connection string. |

The create body is:

```json
{
  "tenantId": "example-tenant",
  "resourceKey": "primary",
  "databaseRole": "application"
}
```

`tenantId` is normalized to lowercase and accepts 3-48 letters, numbers and
hyphens. `resourceKey` and `databaseRole` accept the same character family and
use `primary` and `application` as defaults.

## Allocation algorithm and consistency

1. Validate and normalize the request fields.
2. Compute deterministic database, login and file names from
   `tenantId:resourceKey`.
3. Check the metadata catalog for the same identity.
4. Create the contained database, SQL login and mapped database user.
5. Add the user to `db_owner` only inside its dedicated database.
6. Persist a `ready` metadata row with the compound uniqueness guarantee.
7. Return the generated password once in the `201` response.

A duplicate `(tenantId, resourceKey)` returns `409 Conflict`. Callers must
interpret this as an idempotency signal, query the inventory, and never create
a second resource under a changed key to bypass it.

When a SQL exception occurs after creating a partial resource, the provisioner
attempts compensation by dropping the database and login. A failed compensation
is logged as critical and needs operator review; the service does not hide it as
success.

## Security controls

- Feature toggle: `TenantDatabaseProvisioning:Enabled` must be true.
- Shared API key: read only from `VCLOUD_DB_PROVISIONER_API_KEY`; comparison is
  constant-time.
- Caller allowlist: `TenantDatabaseProvisioning:AllowedCallerIps` matches the
  actual remote IP seen by ASP.NET Core.
- Rate limit: create routes use policy `provision`, currently 10 requests per
  minute with no queue.
- SQL control-plane connection: read only from
  `VCLOUD_DB_PROVISIONER_CONNECTION_STRING`.
- Credentials are returned on create only. The list endpoint deliberately
  exposes no password or connection string.

The caller must store a successful response in a secret manager or protected
volume. Do not place it in logs, event payloads, workflow tables, source code,
or issue trackers.

## Configuration

Non-secret defaults are in `appsettings.json` under
`TenantDatabaseProvisioning`:

- metadata database and generated database prefix;
- initial data/log size, growth size and maximum sizes;
- permitted caller IPs;
- feature enablement.

Secrets must be injected at runtime. `appsettings.Production.json` is not a
secret store.

### Portability limitation

`TenantDatabaseProvisioner.BuildResponse` currently returns a deployment host
and port from code. Before deploying the component to a different SQL endpoint
or network, replace that value with an explicit configuration option and cover
it with tests. Do not assume an allocation response is portable across
environments until this is changed.

## Caller integration pattern

A control plane should not call the create endpoint inline inside a user
transaction. Recommended sequence:

1. Commit the business command and an outbox event locally.
2. Dispatch to a durable, idempotent worker.
3. Call this service with the original tenant/resource identity and correlation
   id held by the caller.
4. Persist only a secret reference and non-sensitive allocation metadata.
5. Retry transient failures with backoff using the same identity.
6. Treat `409` as an existing allocation, not a successful new secret issue.

This is an at-least-once integration. It avoids distributed transactions while
keeping duplicate resource creation bounded by the metadata uniqueness
constraint.

## Verification

Before a release:

```powershell
dotnet build TenantDbProvisioner\TenantDbProvisioner.csproj --no-restore
```

After a release, use a non-production tenant identity to verify:

1. authenticated health returns `200`;
2. create primary and a second resource key;
3. each returned credential opens only its own database;
4. list returns two resources with no password;
5. repeating the same resource key returns `409`;
6. test metadata, login and databases are removed by an approved cleanup path.

Use [DEPLOYMENT.md](DEPLOYMENT.md) for publication, rollback, and operational
recovery details.
