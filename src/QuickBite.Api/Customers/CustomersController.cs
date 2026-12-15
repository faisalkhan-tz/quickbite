using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace QuickBite.Api.Customers;

[ApiController]
[Route("api/customers")]
public sealed class CustomersController(CustomerService customers) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Sign up as a customer")]
    [EndpointDescription(
        "US-09. Registers a customer with a full name, an email address (one account per address, in any letter " +
        "case) and a 10-digit phone number. 400 for an invalid field; 409 if the email is already registered.")]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CustomerResponse>> SignUp(SignUpRequest request, CancellationToken ct)
    {
        var created = await customers.SignUpAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("{id:int}")]
    [EndpointSummary("View a customer")]
    [EndpointDescription("A customer's details. 404 if the customer doesn't exist.")]
    public Task<CustomerResponse> Get(int id, CancellationToken ct) => customers.GetAsync(id, ct);
}
