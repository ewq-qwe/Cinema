using Booking.Bll.Dtos;
using Booking.Bll.Services;
using Microsoft.AspNetCore.Mvc;
using Platform.ServiceDefaults.Security;

namespace Booking.Api.Controllers;

/// <summary>Глядачі: CRUD. Тонкий адаптер — лише HTTP, уся логіка в BLL.</summary>
[ApiController]
[Route("api/customers")]
[Produces("application/json")]
public sealed class CustomersController(ICustomerService customers, IBookingService bookings) : ControllerBase
{
    /// <summary>Пошук глядачів за іменем або email з пагінацією.</summary>
    [RequirePermission(Permissions.Bookings.Read)]
    [HttpGet]
    [ProducesResponseType<PagedResultDto<CustomerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<CustomerDto>>> Search(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await customers.SearchAsync(search, page, pageSize, ct));

    /// <summary>Глядач за Id.</summary>
    [RequirePermission(Permissions.Bookings.Read)]
    [HttpGet("{id:long}")]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerDto>> GetById(long id, CancellationToken ct)
        => Ok(await customers.GetAsync(id, ct));

    /// <summary>Створити глядача.</summary>
    [RequirePermission(Permissions.Bookings.Create)]
    [HttpPost]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CustomerDto>> Create(CreateCustomerDto input, CancellationToken ct)
    {
        var created = await customers.CreateAsync(input, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Оновити глядача (потрібен RowVersion з GET — оптимістична конкурентність).</summary>
    [RequirePermission(Permissions.Bookings.Update)]
    [HttpPut("{id:long}")]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CustomerDto>> Update(long id, UpdateCustomerDto input, CancellationToken ct)
        => Ok(await customers.UpdateAsync(id, input, ct));

    /// <summary>Видалити глядача (м'яке видалення).</summary>
    [RequirePermission(Permissions.Bookings.Delete)]
    [HttpDelete("{id:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await customers.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Бронювання глядача, нові спочатку.</summary>
    [RequirePermission(Permissions.Bookings.Read)]
    [HttpGet("{id:long}/bookings")]
    [ProducesResponseType<PagedResultDto<BookingDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResultDto<BookingDto>>> GetBookings(
        long id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await bookings.GetByCustomerAsync(id, page, pageSize, ct));
}
