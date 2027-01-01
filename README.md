# ExpenseFlow

An API for submitting expense claims and having managers approve or reject them. Each decision is also
published to an Azure Storage queue, where an Azure Function picks it up and creates a notification for the employee.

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

### The Function

This needs [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local) v4.
Create its settings file, which git ignores:

```powershell
Copy-Item src/ExpenseFlow.Functions/local.settings.sample.json src/ExpenseFlow.Functions/local.settings.json
```

With Azurite running, start it in a second terminal:

```powershell
cd src/ExpenseFlow.Functions
func start
```

Approve or reject a claim, and a row appears in the `Notifications` table a few seconds later.

### Test tokens

```powershell
dotnet user-jwts create --project src/ExpenseFlow.Api --name alice --output token
```

```powershell
dotnet user-jwts create --project src/ExpenseFlow.Api --name mona --role Manager --output token
```

To use `src/ExpenseFlow.Api/ExpenseFlow.Api.http`, save them in `src/ExpenseFlow.Api/.env` (ignored by git) as
`EMPLOYEE_TOKEN` and `MANAGER_TOKEN`.

Users are identified by the token's `sub` claim. Tokens without one, or with spaces around it, get a 403.

## Add a migration

```powershell
dotnet ef migrations add <Name> --project src/ExpenseFlow.Infrastructure --startup-project src/ExpenseFlow.Api
```

## Tests

```powershell
dotnet test
```

The integration tests create and drop their own databases on `(localdb)\ExpenseFlow`. To use another server, set
`EXPENSEFLOW_TEST_SQL` to its connection string. LocalDB only runs on Windows, so on Linux and macOS you have to set it.
GitHub Actions runs the tests on every pull request, using a SQL Server container.

## Decision messages

Decisions go to the `claim-decisions` queue through the `OutboxMessages` table.

- **Duplicates:** a message can arrive more than once, so consumers must ignore a `MessageId` they have already handled.
  The Function uses it as the primary key of `Notifications`, so each decision creates only one notification.
- **Failed processing:** the Function tries a message 10 times, 5 minutes apart. Then it goes to the
  `claim-decisions-poison` queue, which nothing reads, so check it for messages.
- **Order:** a message that is being retried can arrive after newer ones.
- **Outages:** if the queue can't be reached, messages are retried until it can, with delays growing to one hour. After
  10 attempts, about four hours, each further failure is logged as an error.
- **Refused messages:** if the queue refuses a message itself, for example because it is too large, the message gets a
  `FailedAt` date after 10 refusals and is no longer sent. Failures during an outage don't count.
- **Expiry:** messages stay in the queue until a consumer deletes them.
- **Cleanup:** sent messages are deleted after 30 days. Failed ones are kept.

To send refused messages again once the cause is fixed:

```sql
SET QUOTED_IDENTIFIER ON; -- Off by default in sqlcmd, but needed to update this table.
UPDATE OutboxMessages SET FailedAt = NULL, Attempts = 0, Refusals = 0, NextAttemptAt = SYSDATETIMEOFFSET()
WHERE FailedAt IS NOT NULL;
```

## Upgrading a database that has claims from before `sub` was used

Older claims store the username in `EmployeeId` and `DecidedBy`. If your identity provider's `sub` differs from the
username, convert them before the new version goes live. Otherwise employees can't see their old claims, and managers
could approve their own. Local `dotnet user-jwts` tokens use the same value for both, so local data needs nothing.

Decisions already in the queue keep the old usernames, so they must be handled before the conversion. Stop the old
version, apply the migrations and run the Function until the queue is empty. Then fill the table below from your
identity provider's user list and run this once:

```sql
SET QUOTED_IDENTIFIER ON; -- Off by default in sqlcmd, but needed to update OutboxMessages.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE TABLE #UserIds (Username nvarchar(255) PRIMARY KEY, Sub nvarchar(255) NOT NULL);
INSERT #UserIds VALUES (N'alice', N'<sub of alice>'), (N'mona', N'<sub of mona>');

-- Stops without changing anything if a user is missing from the table.
IF EXISTS (
    SELECT 1 FROM Claims c CROSS APPLY (VALUES (c.EmployeeId), (c.DecidedBy)) used(UserId)
    WHERE used.UserId IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM #UserIds u WHERE u.Username = used.UserId COLLATE DATABASE_DEFAULT))
    THROW 50000, 'Some users in Claims are missing from #UserIds.', 1;

UPDATE c SET EmployeeId = u.Sub FROM Claims c JOIN #UserIds u ON u.Username = c.EmployeeId COLLATE DATABASE_DEFAULT;
UPDATE c SET DecidedBy = u.Sub FROM Claims c JOIN #UserIds u ON u.Username = c.DecidedBy COLLATE DATABASE_DEFAULT;
UPDATE n SET EmployeeId = c.EmployeeId FROM Notifications n JOIN Claims c ON c.Id = n.ClaimId;

-- Decisions that haven't been sent yet contain the user IDs too.
UPDATE m SET Payload = JSON_MODIFY(JSON_MODIFY(m.Payload, '$.EmployeeId', c.EmployeeId), '$.DecidedBy', c.DecidedBy)
FROM OutboxMessages m JOIN Claims c ON c.Id = CAST(JSON_VALUE(m.Payload, '$.ClaimId') AS uniqueidentifier)
WHERE m.SentAt IS NULL;

COMMIT;
```

## Packages

Versions are pinned and `packages.lock.json` files are committed. In CI, use `dotnet restore --locked-mode` so the build
fails if they don't match.
