using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using QuickBite.Application.Orders;

namespace QuickBite.Api.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController(
    PlaceOrderHandler placeOrder,
    GetOrderHandler getOrder,
    AdvanceOrderStatusHandler advanceStatus,
    CancelOrderHandler cancelOrder) : ControllerBase
{
    /// <summary>US-10 - Place an order.</summary>
    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OrderResponse>> Place(PlaceOrderRequest request, CancellationToken ct)
    {
        var order = await placeOrder.HandleAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = order.Id }, order);
    }

    /// <summary>US-11 - Full details of one order.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderResponse>> Get(int id, CancellationToken ct)
        => Ok(await getOrder.HandleAsync(id, ct));

    /// <summary>US-13 - Restaurant manager moves the order one step forward.</summary>
    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<OrderResponse>> UpdateStatus(int id, UpdateOrderStatusRequest request, CancellationToken ct)
        => Ok(await advanceStatus.HandleAsync(id, request.Status!.Value, ct));

    /// <summary>US-14 / US-16 - Customer cancels an order that is still Placed, giving a reason.</summary>
    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<OrderResponse>> Cancel(
        int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelOrderRequest? request, CancellationToken ct)
    {
        // No body at all (what a Sprint 1 client sends) is the same mistake as an empty reason: 400, not 415.
        if (request is null)
        {
            ModelState.AddModelError(nameof(CancelOrderRequest.Reason), "A cancellation reason is required.");
            return ValidationProblem(ModelState);
        }

        return Ok(await cancelOrder.HandleAsync(id, request.Reason, ct));
    }
}
