using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ExpenseFlow.Application.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseFlow.Api.Controllers;

public record SubmitClaimRequest([Range(0.01, 1_000_000), MaxDecimalPlaces(2)] decimal Amount);

public record RejectClaimRequest([Required, StringLength(500)] string Reason);

[ApiController]
[Authorize]
[Route("api/claims")]
public class ClaimsController(ClaimService service) : ControllerBase
{
    // The token's "sub" claim. The default authorization policy rejects tokens without one.
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("The authenticated user has no subject claim.");
    private bool IsManager => User.IsInRole("Manager");

    [HttpPost]
    public async Task<ActionResult<ClaimDto>> Submit(SubmitClaimRequest request, CancellationToken ct)
    {
        var claim = await service.SubmitAsync(UserId, request.Amount, ct);
        return CreatedAtAction(nameof(Get), new { id = claim.Id }, claim);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ClaimDto>> Get(Guid id, CancellationToken ct)
    {
        var claim = await service.GetAsync(id, UserId, IsManager, ct);
        return claim is null ? NotFound() : Ok(claim);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ClaimDto>>> List(
        CancellationToken ct,
        [FromQuery, Range(1, 100_000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20) =>
        Ok(await service.ListAsync(UserId, IsManager, page, pageSize, ct));

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult<ClaimDto>> Approve(Guid id, CancellationToken ct)
    {
        var claim = await service.ApproveAsync(id, UserId, ct);
        return claim is null ? NotFound() : Ok(claim);
    }

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult<ClaimDto>> Reject(Guid id, RejectClaimRequest request, CancellationToken ct)
    {
        var claim = await service.RejectAsync(id, UserId, request.Reason, ct);
        return claim is null ? NotFound() : Ok(claim);
    }
}