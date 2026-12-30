using System.ComponentModel.DataAnnotations;
using ExpenseFlow.Application.Claims;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseFlow.Api.Controllers;

public record SubmitClaimRequest(
    [Required, StringLength(100)] string EmployeeId,
    [Range(0.01, 1_000_000)] decimal Amount);

public record ApproveClaimRequest([Required, StringLength(100)] string ManagerId);

public record RejectClaimRequest(
    [Required, StringLength(100)] string ManagerId,
    [Required, StringLength(500)] string Reason);

[ApiController]
[Route("api/claims")]
public class ClaimsController(ClaimService service) : ControllerBase
{
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ClaimDto>> Approve(Guid id, ApproveClaimRequest request, CancellationToken ct)
    {
        var claim = await service.ApproveAsync(id, request.ManagerId, ct);
        return claim is null ? NotFound() : Ok(claim);
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ClaimDto>> Reject(Guid id, RejectClaimRequest request, CancellationToken ct)
    {
        var claim = await service.RejectAsync(id, request.ManagerId, request.Reason, ct);
        return claim is null ? NotFound() : Ok(claim);
    }
    
    [HttpPost]
    public async Task<ActionResult<ClaimDto>> Submit(SubmitClaimRequest request, CancellationToken ct)
    {
        var claim = await service.SubmitAsync(request.EmployeeId, request.Amount, ct);
        return CreatedAtAction(nameof(Get), new { id = claim.Id }, claim);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ClaimDto>> Get(Guid id, CancellationToken ct)
    {
        var claim = await service.GetAsync(id, ct);
        return claim is null ? NotFound() : Ok(claim);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ClaimDto>>> List(
        CancellationToken ct,
        [FromQuery, Range(1, 100_000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20) =>
        Ok(await service.ListAsync(page, pageSize, ct));
}