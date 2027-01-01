using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using ExpenseFlow.Application.Claims;
using ExpenseFlow.Domain;
using ExpenseFlow.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ExpenseFlow.IntegrationTests;

public class ClaimsApiTests : TestDatabase
{
    private static readonly SymmetricSecurityKey SigningKey = new(RandomNumberGenerator.GetBytes(32));

    private WebApplicationFactory<Program> _factory = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _factory = CreateFactory(ConnectionString);
    }

    public override async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await base.DisposeAsync();
    }

    [Fact]
    public async Task NoToken_Returns401()
    {
        var response = await Client().GetAsync("/api/claims");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TokenWithoutSubject_Returns403()
    {
        var client = Client(("unique_name", "alice"));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/claims")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SubmitAsync(client, 10m)).StatusCode);
    }

    [Fact]
    public async Task TokenWithNameIdButNoSubject_Returns403()
    {
        var response = await Client(("nameid", "1042")).GetAsync("/api/claims");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TokenWithNameIdAndSubject_UsesSubject()
    {
        var response = await SubmitAsync(Client(("nameid", "1042"), ("sub", "emp-1")), 10m);

        Assert.Equal("emp-1", (await response.Content.ReadFromJsonAsync<ClaimDto>())!.EmployeeId);
    }

    [Theory]
    [InlineData("alice ")]
    [InlineData(" alice")]
    public async Task SubjectWithSpacesAroundIt_Returns403(string subject)
    {
        await SubmittedClaimAsync("alice");

        var response = await Employee(subject).GetAsync("/api/claims");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("role")]
    [InlineData("roles")]
    public async Task ManagerRole_IsReadFromEitherClaimName(string claimType)
    {
        var id = await SubmittedClaimAsync("emp-1");

        var response = await Client(("sub", "mgr-1"), (claimType, "Manager")).PostAsync($"/api/claims/{id}/approve", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task List_EmployeeSeesOwnClaims_ManagerSeesAll()
    {
        await SubmittedClaimAsync("emp-1");
        await SubmittedClaimAsync("emp-2");

        var own = await Employee("emp-1").GetFromJsonAsync<List<ClaimDto>>("/api/claims");
        var all = await Manager("mgr-1").GetFromJsonAsync<List<ClaimDto>>("/api/claims");

        Assert.Equal("emp-1", Assert.Single(own!).EmployeeId);
        Assert.Equal(2, all!.Count);
    }

    [Fact]
    public async Task List_UserIdsDifferingOnlyInCase_AreDifferentUsers()
    {
        await SubmittedClaimAsync("userA");

        var claims = await Employee("USERa").GetFromJsonAsync<List<ClaimDto>>("/api/claims");

        Assert.Empty(claims!);
    }

    [Fact]
    public async Task LongestAllowedUserIds_CanSubmitAndDecide()
    {
        var id = await SubmittedClaimAsync(new string('e', 255)); // OpenID Connect limits sub to 255 characters.

        var response = await Manager(new string('m', 255)).PostAsync($"/api/claims/{id}/approve", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Get_AnotherEmployeesOrUnknownClaim_Returns404()
    {
        var id = await SubmittedClaimAsync("emp-1");

        Assert.Equal(HttpStatusCode.NotFound, (await Employee("emp-2").GetAsync($"/api/claims/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Manager("mgr-1").GetAsync($"/api/claims/{Guid.NewGuid()}")).StatusCode);
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task Decide_AsEmployee_Returns403(string decision)
    {
        var id = await SubmittedClaimAsync("emp-1");

        var response = await Employee("emp-2")
            .PostAsJsonAsync($"/api/claims/{id}/{decision}", new { reason = "Receipt missing" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Approve_StoresDecisionTimeAndOutboxMessage_ThenReturns409()
    {
        var id = await SubmittedClaimAsync("emp-1");
        var manager = Manager("mgr-1");

        var first = await manager.PostAsync($"/api/claims/{id}/approve", null);
        var second = await manager.PostAsync($"/api/claims/{id}/approve", null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        await using var db = NewContext();
        var claim = await db.Claims.SingleAsync();
        var message = await db.OutboxMessages.SingleAsync();
        Assert.NotNull(claim.DecidedAt);
        Assert.Equal(claim.DecidedAt, message.CreatedAt);
    }

    [Fact]
    public async Task Approve_OwnClaim_Returns409()
    {
        var id = await SubmittedClaimAsync("mgr-1");

        var response = await Manager("mgr-1").PostAsync($"/api/claims/{id}/approve", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("text/html")]
    [InlineData("application/xml")]
    public async Task RuleViolation_WhenClientDoesNotAcceptJson_StillReturns409(string accept)
    {
        var id = await SubmittedClaimAsync("mgr-1");
        var manager = Manager("mgr-1");
        manager.DefaultRequestHeaders.Accept.ParseAdd(accept);

        var response = await manager.PostAsync($"/api/claims/{id}/approve", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ConflictingDecisions_OnlyFirstIsSaved()
    {
        var id = await SubmittedClaimAsync("emp-1");
        await using var db1 = NewContext();
        await using var db2 = NewContext();
        var repository1 = new ClaimRepository(db1);
        var repository2 = new ClaimRepository(db2);
        var service1 = new ClaimService(repository1, new EfOutbox(db1));
        var service2 = new ClaimService(repository2, new EfOutbox(db2));

        // Both managers have the claim loaded before either decides; EF keeps using the loaded copy.
        await repository1.GetAsync(id, default);
        await repository2.GetAsync(id, default);
        await service1.ApproveAsync(id, "mgr-1", default);
        await Assert.ThrowsAsync<DomainException>(
            () => service2.RejectAsync(id, "mgr-2", "Receipt missing", default));

        await using var db = NewContext();
        Assert.Equal(ClaimStatus.Approved, (await db.Claims.SingleAsync()).Status);
        Assert.Contains("Approved", (await db.OutboxMessages.SingleAsync()).Payload);
    }

    [Theory]
    [InlineData("10.005", HttpStatusCode.BadRequest)]
    [InlineData("0", HttpStatusCode.BadRequest)]
    [InlineData("10.05", HttpStatusCode.Created)]
    [InlineData("10.500", HttpStatusCode.Created)]
    public async Task Submit_ValidatesAmount(string amount, HttpStatusCode expected)
    {
        var response = await SubmitAsync(Employee("emp-1"), decimal.Parse(amount, CultureInfo.InvariantCulture));

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("ExpenseDb")]
    [InlineData("Storage")]
    public async Task MissingConnectionString_StopsStartup(string name)
    {
        await using var factory = CreateFactory(ConnectionString)
            .WithWebHostBuilder(builder => builder.UseSetting($"ConnectionStrings:{name}", ""));

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains($"Connection string '{name}' is not configured", ex.ToString());
    }

    private static WebApplicationFactory<Program> CreateFactory(string expenseDb) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:ExpenseDb", expenseDb)
            .UseSetting("ConnectionStrings:Storage", "UseDevelopmentStorage=true")
            .ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>(); // The outbox has its own tests.
                services.PostConfigure<JwtBearerOptions>("Bearer", options =>
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = false,
                        ValidateAudience = false,
                        IssuerSigningKey = SigningKey
                    });
            }));

    private HttpClient Employee(string id) => Client(("sub", id));

    private HttpClient Manager(string id) => Client(("sub", id), ("role", "Manager"));

    private HttpClient Client(params (string Type, string Value)[] claims)
    {
        var client = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        if (claims.Length > 0)
        {
            var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Claims = claims.ToDictionary(c => c.Type, c => (object)c.Value),
                Expires = DateTime.UtcNow.AddMinutes(10),
                SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256)
            });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return client;
    }

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, decimal amount) =>
        client.PostAsJsonAsync("/api/claims", new { amount });

    private async Task<Guid> SubmittedClaimAsync(string employeeId)
    {
        var response = await SubmitAsync(Employee(employeeId), 10m);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClaimDto>())!.Id;
    }
}
