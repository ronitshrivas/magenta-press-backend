using MagentaPress.Domain.Enums;

namespace MagentaPress.Services;

public record PaymentResult(PaymentStatus Status, string Provider, string? Reference);

/// <summary>
/// Abstraction over a payment gateway. The default implementation supports "disabled"
/// (never collects payment) and "test" (immediately succeeds, for local workflow review).
/// A real gateway (e.g. Razorpay) implements this interface and is swapped in via DI.
/// </summary>
public interface IPaymentProvider
{
    string Name { get; }
    Task<PaymentResult> ChargeAsync(Domain.Entities.Order order, CancellationToken ct = default);
}

/// <summary>Non-collecting / test payment provider selected by the "Payments:Provider" setting.</summary>
public class StubPaymentProvider : IPaymentProvider
{
    private readonly PaymentOptions _options;
    public StubPaymentProvider(Microsoft.Extensions.Options.IOptions<PaymentOptions> options) => _options = options.Value;

    public string Name => _options.Provider;

    public Task<PaymentResult> ChargeAsync(Domain.Entities.Order order, CancellationToken ct = default)
    {
        // "disabled": leave the order payment pending (no gateway configured).
        // "test": mark it succeeded so the full order lifecycle can be exercised locally.
        if (string.Equals(_options.Provider, "test", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(new PaymentResult(PaymentStatus.Succeeded, "test", $"test_{order.Id}"));

        return Task.FromResult(new PaymentResult(PaymentStatus.Pending, "disabled", null));
    }
}
