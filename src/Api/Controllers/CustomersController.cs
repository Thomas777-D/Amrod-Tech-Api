using Api.Application.Customers;
using Api.Application.Exceptions;
using Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/customers")]
[Authorize(Policy = AuthPolicies.ReadPolicy)]
[Produces("application/json")]
public class CustomersController(ICustomerService customerService) : ControllerBase
{
    /// <summary>Create a new customer in a country.</summary>
    [HttpPost]
    [Authorize(Policy = AuthPolicies.WritePolicy)]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateCustomerRequest request, CancellationToken ct)
    {
        try
        {
            var customer = await customerService.CreateAsync(request, ct);
            return CreatedAtAction(nameof(GetById), new { id = customer.Id }, customer);
        }
        catch (ValidationException ex)
        {
            return Problem(ex.Message, statusCode: 400, title: "Validation Error");
        }
    }

    /// <summary>Get a customer by ID.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var customer = await customerService.GetByIdAsync(id, ct);
        return customer is null ? NotFound() : Ok(customer);
    }

    /// <summary>List/search customers with pagination.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(CustomerListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await customerService.ListAsync(search, page, pageSize, ct);
        return Ok(result);
    }
}
