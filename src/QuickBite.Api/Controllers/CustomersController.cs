using Microsoft.AspNetCore.Mvc;
using QuickBite.Application.Common;
using QuickBite.Application.Customers;
using QuickBite.Application.Orders;

namespace QuickBite.Api.Controllers;

[ApiController]
[Route("api/customers")]
public class CustomersController(
    SignUpCustomerHandler signUp,
    GetCustomerHandler getCustomer,
    GetOrderHistoryHandler orderHistory) : ControllerBase
{
    /// <summary>US-09 - Sign up as a customer.</summary>
    [HttpPost]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CustomerResponse>> SignUp(SignUpRequest request, CancellationToken ct)
    {
        var customer = await signUp.HandleAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = customer.Id }, customer);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CustomerResponse>> Get(int id, CancellationToken ct)
        => Ok(await getCustomer.HandleAsync(id, ct));

    /// <summary>US-12 - A customer's order history, newest first, optionally filtered by status.</summary>
    [HttpGet("{customerId:int}/orders")]
    public async Task<ActionResult<PagedResult<OrderSummaryResponse>>> History(
        int customerId, [FromQuery] OrderHistoryQuery query, CancellationToken ct)
        => Ok(await orderHistory.HandleAsync(customerId, query, ct));
}
