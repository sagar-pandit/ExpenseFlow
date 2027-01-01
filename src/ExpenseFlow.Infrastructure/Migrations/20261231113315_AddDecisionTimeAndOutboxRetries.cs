using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDecisionTimeAndOutboxRetries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Attempts",
                table: "OutboxMessages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FailedAt",
                table: "OutboxMessages",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextAttemptAt",
                table: "OutboxMessages",
                type: "datetimeoffset",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DecidedAt",
                table: "Claims",
                type: "datetimeoffset",
                nullable: true);

            // EXEC here and below lets a plain "migrations script" run: it puts these statements in the same batch
            // as the AddColumns, and SQL Server would reject the new column names before the batch starts.
            // A filtered index needs QUOTED_IDENTIFIER, which sqlcmd turns off by default.
            migrationBuilder.Sql("""
                EXEC(N'SET QUOTED_IDENTIFIER ON;
                CREATE INDEX [IX_OutboxMessages_NextAttemptAt] ON [OutboxMessages] ([NextAttemptAt])
                WHERE [SentAt] IS NULL AND [FailedAt] IS NULL');
                """);

            // The outbox message was created at the moment of the decision. Claims decided before the outbox
            // existed keep a null DecidedAt.
            migrationBuilder.Sql("""
                EXEC(N'UPDATE c SET DecidedAt = m.CreatedAt
                FROM Claims c
                JOIN OutboxMessages m ON TRY_CAST(JSON_VALUE(m.Payload, ''$.ClaimId'') AS uniqueidentifier) = c.Id
                WHERE c.Status <> ''Submitted''');
                """);

            // AddSubmittedAt gave existing claims the date 0001-01-01. Their real dates are unknown, so use the
            // day the Claims table was introduced, which is the earliest they can have been submitted.
            migrationBuilder.Sql("""
                UPDATE Claims SET SubmittedAt = '2026-12-29T00:00:00+00:00'
                WHERE SubmittedAt = '0001-01-01T00:00:00+00:00';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_NextAttemptAt",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "Attempts",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "FailedAt",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "NextAttemptAt",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "DecidedAt",
                table: "Claims");
        }
    }
}
