using System.Security.Claims;
using Booking.Api.Metrics;
using Booking.Bll.Dtos;
using Booking.Bll.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Platform.ServiceDefaults.Security;

namespace Booking.Api.Controllers;

/// <summary>
/// Бронювання квитків: створення, оплата, скасування, вхід у зал.
/// Лаб. 09: кожен ендпоінт вимагає permission (таблиця 3.3.1, orders → bookings). Рішення приймається ЛОКАЛЬНО з токена:
/// manager може змінювати (cancel / pay) і підтверджувати вхід (check-in), але DELETE — лише admin (403 для manager).
/// </summary>
[ApiController]
[Route("api/bookings")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
// Лаб. 07: операції запису вимірюються (bookings.operation.duration) і рахуються бізнес-лічильниками.
public sealed class BookingsController(IBookingService bookings, ICustomerService customers, IAuthorizationService authorization,
    BookingMetrics metrics) : ControllerBase
{
    /// <summary>
    /// Бронювання: персонал (є bookings:update) бачить бронювання будь-якого глядача (?customerId=),
    /// звичайний користувач — лише ВЛАСНІ (глядач з email із токена).
    /// </summary>
    [HttpGet]
    [RequirePermission(Permissions.Bookings.Read)]
    [ProducesResponseType<PagedResultDto<BookingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<BookingDto>>> GetList(
        [FromQuery] long? customerId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var isStaff = (await authorization.AuthorizeAsync(User, Permissions.Bookings.Update)).Succeeded;
        if (customerId is not null && isStaff)
            return Ok(await bookings.GetByCustomerAsync(customerId.Value, page, pageSize, ct));

        // Claims у бізнес-логіці: «мої бронювання» — глядач з email, що в токені (Auth Service / IdentityServer / Keycloak)
        var email = User.FindFirstValue("email");
        if (string.IsNullOrEmpty(email))
            return Ok(new PagedResultDto<BookingDto> { Page = page, PageSize = pageSize });
        var me = (await customers.SearchAsync(email, 1, 5, ct)).Items
            .FirstOrDefault(c => string.Equals(c.Email, email, StringComparison.OrdinalIgnoreCase));
        return me is null
            ? Ok(new PagedResultDto<BookingDto> { Page = page, PageSize = pageSize })
            : Ok(await bookings.GetByCustomerAsync(me.Id, page, pageSize, ct));
    }

    /// <summary>Бронювання з квитками та оплатою.</summary>
    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.Bookings.Read)]
    [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDto>> GetById(long id, CancellationToken ct)
        => Ok(await bookings.GetAsync(id, ct));

    /// <summary>Забронювати місця на сеанс (транзакція: бронювання + квитки, ціни — знімок).</summary>
    [HttpPost]
    [RequirePermission(Permissions.Bookings.Create)]
    [ProducesResponseType<BookingDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingDto>> Create(CreateBookingDto input, CancellationToken ct)
    {
        var created = await metrics.MeasureAsync("create", () => bookings.CreateAsync(input, ct));
        metrics.BookingCreated(created.Status, created.Tickets.Count);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Оплатити (транзакція: статус бронювання + запис оплати). Повтор з тим самим TransactionId — без подвійної оплати.</summary>
    [HttpPost("{id:long}/pay")]
    [RequirePermission(Permissions.Bookings.Update)]
    [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingDto>> Pay(long id, PayBookingDto input, CancellationToken ct)
    {
        var paid = await metrics.MeasureAsync("pay", () => bookings.PayAsync(id, input, ct));
        metrics.BookingPaid(input.Method);
        return Ok(paid);
    }

    /// <summary>Змінити бронювання — скасувати (лише до початку сеансу). Permission bookings:update.</summary>
    [HttpPost("{id:long}/cancel")]
    [RequirePermission(Permissions.Bookings.Update)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(long id, CancelBookingDto input, CancellationToken ct)
    {
        await metrics.MeasureAsync("cancel", () => bookings.CancelAsync(id, input, ct));
        metrics.BookingCancelled();
        return NoContent();
    }

    /// <summary>
    /// Видалити бронювання (адміністративно): бронювання анулюється зі статусом Cancelled, історія й квитки лишаються
    /// для звітності (фізичне видалення продажів у кінотеатрі неприпустиме). Permission bookings:delete — лише admin.
    /// </summary>
    [HttpDelete("{id:long}")]
    [RequirePermission(Permissions.Bookings.Delete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var admin = User.FindFirstValue("preferred_username") ?? User.FindFirstValue("unique_name") ?? User.FindFirstValue("sub");
        await metrics.MeasureAsync("delete", () => bookings.CancelAsync(id, new CancelBookingDto { Reason = $"Анульовано адміністратором {admin}" }, ct));
        metrics.BookingCancelled();
        return NoContent();
    }

    /// <summary>Підтвердити вхід у зал (approve): Paid → Used. Неоплачене або вже використане бронювання → 409.</summary>
    [HttpPost("{id:long}/check-in")]
    [RequirePermission(Permissions.Bookings.Approve)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CheckIn(long id, CancellationToken ct)
    {
        await metrics.MeasureAsync("check-in", () => bookings.CheckInAsync(id, ct));
        metrics.BookingCheckedIn();
        return NoContent();
    }
}
