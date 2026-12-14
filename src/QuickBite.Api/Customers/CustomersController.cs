using Microsoft.AspNetCore.Mvc;

namespace QuickBite.Api.Customers;

[ApiController]
[Route("api/customers")]
public sealed class CustomersController(CustomerService customers) : ControllerBase
{
    /// <summary>US-09: sign up as a customer.</summary>
    [HttpPost]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CustomerResponse>> SignUp(SignUpRequest request, CancellationToken ct)
    {
        var created = await customers.SignUpAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("{id:int}")]
    public Task<CustomerResponse> Get(int id, CancellationToken ct) => customers.GetAsync(id, ct);
}
