using System.Collections.Concurrent;

namespace Auth.Api.Services;

public sealed record EmailMessage(string To, string Subject, string Body, string? Token, DateTime SentAt);

/// <summary>Надсилання листів (підтвердження email, скидання пароля).</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, string? token, CancellationToken ct);
}

/// <summary>
/// Mock для Development: лист пишеться в лог і в пам'ять (останні 50) — їх видно через GET /auth/dev/outbox.
/// У Production тут був би SMTP / SendGrid.
/// </summary>
public sealed class DevEmailSender(ILogger<DevEmailSender> logger) : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _outbox = new();

    public IReadOnlyCollection<EmailMessage> Outbox => _outbox.ToArray();

    public Task SendAsync(string to, string subject, string body, string? token, CancellationToken ct)
    {
        _outbox.Enqueue(new EmailMessage(to, subject, body, token, DateTime.UtcNow));
        while (_outbox.Count > 50) _outbox.TryDequeue(out _);
        logger.LogInformation("Email (mock) to {To}: {Subject}", to, subject);
        return Task.CompletedTask;
    }
}
