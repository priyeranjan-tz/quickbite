using Microsoft.AspNetCore.Mvc;
using QuickBite.Application.Common;
using QuickBite.Application.Restaurants;

namespace QuickBite.Api.Controllers;

[ApiController]
[Route("api/restaurants")]
public class RestaurantsController(IRestaurantService restaurants) : ControllerBase
{
    /// <summary>US-01 - Onboard a restaurant (platform admin).</summary>
    [HttpPost]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<RestaurantResponse>> Create(CreateRestaurantRequest request, CancellationToken ct)
    {
        var created = await restaurants.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>US-02 - Browse restaurants, filter by city / open, sort and page.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<RestaurantResponse>>> List([FromQuery] RestaurantListQuery query, CancellationToken ct)
        => Ok(await restaurants.ListAsync(query, ct));

    /// <summary>US-03 - View a restaurant.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RestaurantResponse>> Get(int id, CancellationToken ct)
        => Ok(await restaurants.GetAsync(id, ct));

    /// <summary>US-04 - Open or close a restaurant (restaurant manager).</summary>
    [HttpPatch("{id:int}/open-status")]
    public async Task<ActionResult<RestaurantResponse>> SetOpenStatus(int id, SetOpenStatusRequest request, CancellationToken ct)
        => Ok(await restaurants.SetOpenStatusAsync(id, request.IsOpen!.Value, ct));
}
