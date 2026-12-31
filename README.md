# ExpenseFlow

An API for submitting expense claims and having managers approve or reject them. Each decision is also
published to an Azure Storage queue.

## Run it locally

You need the .NET 10 SDK, SQL Server (LocalDB is enough), the `dotnet-ef` tool and
[Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) for the queue.

Run these from the repository root. First, create a LocalDB instance:

```powershell
sqllocaldb create ExpenseFlow
```

Set the database connection string:

```powershell
dotnet user-secrets set "ConnectionStrings:ExpenseDb" "Server=(localdb)\ExpenseFlow;Database=ExpenseFlow;Integrated Security=true" --project src/ExpenseFlow.Api
```

Create or update the database:

```powershell
dotnet ef database update --project src/ExpenseFlow.Infrastructure --startup-project src/ExpenseFlow.Api
```

Start Azurite, then the API:

```powershell
dotnet run --project src/ExpenseFlow.Api
```

The app needs two connection strings, `ExpenseDb` and `Storage`, and won't start without them.
`appsettings.Development.json` already points `Storage` at Azurite.

### Test tokens

```powershell
dotnet user-jwts create --project src/ExpenseFlow.Api --name alice --output token
```

```powershell
dotnet user-jwts create --project src/ExpenseFlow.Api --name mona --role Manager --output token
```

To use `src/ExpenseFlow.Api/ExpenseFlow.Api.http`, save them in `src/ExpenseFlow.Api/.env` (ignored by git) as
`EMPLOYEE_TOKEN` and `MANAGER_TOKEN`.

Users are identified by the token's `sub` claim. Tokens without one get a 403.

## Add a migration

```powershell
dotnet ef migrations add <Name> --project src/ExpenseFlow.Infrastructure --startup-project src/ExpenseFlow.Api
```

## Tests

```powershell
dotnet test
```

The integration tests create and drop their own databases on `(localdb)\ExpenseFlow`. To use another server, set
`EXPENSEFLOW_TEST_SQL` to its connection string.

## Decision messages

Decisions go to the `claim-decisions` queue through the `OutboxMessages` table.

- **Duplicates:** a message can arrive more than once, so consumers must ignore a `MessageId` they have already handled.
- **Order:** a message that is being retried can arrive after newer ones.
- **Failures:** a message is retried with growing delays. After 10 attempts, about four hours, it is logged as an error,
  gets a `FailedAt` date and is no longer sent.
- **Cleanup:** sent messages are deleted after 30 days. Failed ones are kept.

To send failed messages again once the cause is fixed:

```sql
UPDATE OutboxMessages SET FailedAt = NULL, Attempts = 0, NextAttemptAt = SYSDATETIMEOFFSET() WHERE FailedAt IS NOT NULL;
```

## Packages

Versions are pinned and `packages.lock.json` files are committed. In CI, use `dotnet restore --locked-mode` so the build
fails if they don't match.
