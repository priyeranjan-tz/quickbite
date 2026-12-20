using Microsoft.AspNetCore.Mvc;
using QuickBite.Application.Common;
using QuickBite.Application.Menu;

namespace QuickBite.Api.Controllers;

[ApiController]
[Route("api/restaurants/{restaurantId:int}/dishes")]
public class DishesController(
    AddDishHandler addDish,
    ListMenuHandler listMenu,
    GetDishHandler getDish,
    EditDishHandler editDish,
    SetDishAvailabilityHandler setAvailability) : ControllerBase
{
    /// <summary>US-05 - Add a dish to the menu.</summary>
    [HttpPost]
    [ProducesResponseType<DishResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DishResponse>> Add(int restaurantId, DishRequest request, CancellationToken ct)
    {
        var dish = await addDish.HandleAsync(restaurantId, request, ct);
        return CreatedAtAction(nameof(Get), new { restaurantId, dishId = dish.Id }, dish);
    }

    /// <summary>US-08 - Browse a restaurant's menu: filter, sort and page.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<DishResponse>>> List(int restaurantId, [FromQuery] DishListQuery query, CancellationToken ct)
        => Ok(await listMenu.HandleAsync(restaurantId, query, ct));

    [HttpGet("{dishId:int}")]
    public async Task<ActionResult<DishResponse>> Get(int restaurantId, int dishId, CancellationToken ct)
        => Ok(await getDish.HandleAsync(restaurantId, dishId, ct));

    /// <summary>US-06 - Edit a dish. Orders already placed keep their own snapshot and are unaffected.</summary>
    [HttpPut("{dishId:int}")]
    public async Task<ActionResult<DishResponse>> Update(int restaurantId, int dishId, DishRequest request, CancellationToken ct)
        => Ok(await editDish.HandleAsync(restaurantId, dishId, request, ct));

    /// <summary>US-07 - Take a dish off sale, or put it back on sale. Dishes are never deleted.</summary>
    [HttpPatch("{dishId:int}/availability")]
    public async Task<ActionResult<DishResponse>> SetAvailability(int restaurantId, int dishId, SetAvailabilityRequest request, CancellationToken ct)
        => Ok(await setAvailability.HandleAsync(restaurantId, dishId, request.IsAvailable!.Value, ct));
}
