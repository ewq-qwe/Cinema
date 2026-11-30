using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Platform.ServiceDefaults.Security;

namespace Payments.Api.Controllers;

public sealed record PaymentDto(Guid Id, long BookingId, decimal Amount, string Status, DateTime CreatedAt, string ProcessedBy);

public sealed record ProcessPaymentRequest([Range(1, long.MaxValue)] long BookingId, [Range(0.01, 1_000_000)] decimal Amount);

public sealed record RefundPaymentRequest([Required] Guid PaymentId, [StringLength(200)] string? Reason);

/// <summary>
/// Платежі (демо, у пам'яті). Кожен ендпоінт вимагає свій permission (таблиця 10) — і всі вони є лише в ролі admin.
/// manager / user / guest отримують 403 на будь-який ендпоінт, без токена — 401.
/// </summary>
[ApiController]
[Route("api/payments")]
[Produces("application/json")]
public sealed class PaymentsController(ILogger<PaymentsController> logger) : ControllerBase
{
    private static readonly ConcurrentDictionary<Guid, PaymentDto> Store = new();

    /// <summary>Список платежів.</summary>
    [HttpGet]
    [RequirePermission(Permissions.Payments.Read)]
    public ActionResult<IEnumerable<PaymentDto>> GetAll() => Ok(Store.Values.OrderByDescending(p => p.CreatedAt));

    /// <summary>Провести платіж (заглушка).</summary>
    [HttpPost("process")]
    [RequirePermission(Permissions.Payments.Process)]
    public ActionResult<PaymentDto> Process(ProcessPaymentRequest request)
    {
        var payment = new PaymentDto(Guid.NewGuid(), request.BookingId, request.Amount, "Processed", DateTime.UtcNow, Caller);
        Store[payment.Id] = payment;
        logger.LogInformation("Payment {PaymentId} for booking {BookingId}: {Amount} processed by {Caller}", payment.Id, request.BookingId, request.Amount, Caller);
        return Ok(payment);
    }

    /// <summary>Повернути платіж (заглушка).</summary>
    [HttpPost("refund")]
    [RequirePermission(Permissions.Payments.Refund)]
    public ActionResult<PaymentDto> Refund(RefundPaymentRequest request)
    {
        if (!Store.TryGetValue(request.PaymentId, out var payment))
            return Problem("Платіж не знайдено.", statusCode: StatusCodes.Status404NotFound);
        var refunded = payment with { Status = "Refunded" };
        Store[payment.Id] = refunded;
        logger.LogInformation("Payment {PaymentId} refunded by {Caller}: {Reason}", payment.Id, Caller, request.Reason);
        return Ok(refunded);
    }

    private string Caller => User.FindFirstValue("preferred_username") ?? User.FindFirstValue("unique_name")
                             ?? User.FindFirstValue("client_id") ?? User.FindFirstValue("sub") ?? "unknown";
}
