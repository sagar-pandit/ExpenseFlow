using ExpenseFlow.Application.Claims;
using ExpenseFlow.Infrastructure;
using ExpenseFlow.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Azure.Storage.Queues;

var builder = WebApplication.CreateBuilder(args);

// Read up front so that a missing connection string stops the app at startup.
var expenseDb = RequiredConnectionString("ExpenseDb");
var storage = RequiredConnectionString("Storage");

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<ExpenseDbContext>(options => 
options.UseSqlServer(expenseDb));

builder.Services.AddScoped<IClaimRepository, ClaimRepository>();
builder.Services.AddScoped<ClaimService>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

builder.Services.AddAuthentication("Bearer").AddJwtBearer(UserId.KeepSubjectClaim);

// Claims are owned by the token's "sub", so every user must have a usable one.
builder.Services.AddAuthorizationBuilder()
    .SetDefaultPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireAssertion(context => UserId.Find(context.User) is not null)
        .Build());

builder.Services.AddScoped<IOutbox, EfOutbox>();
builder.Services.AddSingleton(_ => new QueueClient(
    storage,
    "claim-decisions",
    new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
builder.Services.AddSingleton<IMessageSender, StorageQueueSender>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<OutboxProcessor>();
builder.Services.AddHostedService<OutboxPublisher>();

var app = builder.Build();

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();

string RequiredConnectionString(string name) =>
    builder.Configuration.GetConnectionString(name) is { } value && !string.IsNullOrWhiteSpace(value)
        ? value
        : throw new InvalidOperationException($"Connection string '{name}' is not configured.");
