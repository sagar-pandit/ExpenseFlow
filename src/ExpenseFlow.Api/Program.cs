using ExpenseFlow.Application.Claims;
using ExpenseFlow.Infrastructure;
using ExpenseFlow.Api;
using Microsoft.EntityFrameworkCore;
using Azure.Storage.Queues;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<ExpenseDbContext>(options => 
options.UseSqlServer(builder.Configuration.GetConnectionString("ExpenseDb")));

builder.Services.AddScoped<IClaimRepository, ClaimRepository>();
builder.Services.AddScoped<ClaimService>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

builder.Services.AddAuthentication("Bearer").AddJwtBearer();
builder.Services.AddAuthorization();

builder.Services.AddScoped<IOutbox, EfOutbox>();
builder.Services.AddSingleton(_ => new QueueClient(
    builder.Configuration.GetConnectionString("Storage"),
    "claim-decisions",
    new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
builder.Services.AddSingleton<IMessageSender, StorageQueueSender>();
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
