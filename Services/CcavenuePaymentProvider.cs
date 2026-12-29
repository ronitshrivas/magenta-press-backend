using MagentaPress.Domain.Enums;

namespace MagentaPress.Services;

/// <summary>
/// CCAvenue payment provider. CCAvenue is redirect-based: there is no synchronous "charge" call.
/// At checkout the order is left Pending and the order id is returned as the reference; the browser
/// is then sent (via the /api/payments/ccavenue/initiate endpoint) to CCAvenue's hosted page, and
/// the order is confirmed when CCAvenue redirects back to the callback endpoint with a Success
/// status. This mirrors how RazorpayPaymentProvider leaves the order Pending until confirmation.
/// </summary>
public class CcavenuePaymentProvider : IPaymentProvider
{
    public string Name => "ccavenue";

    public Task<PaymentResult> ChargeAsync(Domain.Entities.Order order, CancellationToken ct = default)
        // Order stays pending; the id is the reference the callback matches against.
        => Task.FromResult(new PaymentResult(PaymentStatus.Pending, Name, order.Id));

    public Task<PaymentResult> ChargeAmountAsync(Domain.Entities.Order order, int amountMinor, string currency, string receipt, CancellationToken ct = default)
        // Adjustment payments also go through CCAvenue's hosted page; the receipt (payment id) is the reference.
        => Task.FromResult(new PaymentResult(PaymentStatus.Pending, Name, receipt));
}
