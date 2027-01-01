using ExpenseFlow.Infrastructure;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

// Read up front so that a missing connection string stops the app at startup.
var expenseDb = builder.Configuration.GetConnectionString("ExpenseDb");
if (string.IsNullOrWhiteSpace(expenseDb))
    throw new InvalidOperationException("Connection string 'ExpenseDb' is not configured.");

builder.Services.AddDbContext<ExpenseDbContext>(options => options.UseSqlServer(expenseDb));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<DecisionNotifier>();

builder.Build().Run();
