using System.ComponentModel.DataAnnotations;
using MagentaPress.Domain.Enums;

namespace MagentaPress.Dtos.Commerce;

// ---------- Cart ----------
public class AddToCartRequest
{
    [Required] public string BookId { get; set; } = string.Empty;
    [Range(1, 10)] public int Quantity { get; set; } = 1;
}

public class UpdateCartItemRequest
{
    [Range(1, 10)] public int Quantity { get; set; }
}

/// <summary>A cart line with the price resolved server-side from the current catalogue.</summary>
public class CartLineDto
{
    public string BookId { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public ProductType Type { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public int PriceMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public string Language { get; set; } = string.Empty;
    public Availability Availability { get; set; }
    public int LineTotalMinor => PriceMinor * Quantity;
}

public class CartDto
{
    public List<CartLineDto> Lines { get; set; } = new();
    public int SubtotalMinor { get; set; }
    public int ItemCount { get; set; }
    public string Currency { get; set; } = "INR";
}

// ---------- Wishlist ----------
public class WishlistToggleRequest
{
    [Required] public string BookId { get; set; } = string.Empty;
}

// ---------- Addresses ----------
public class AddressRequest
{
    [Required, MaxLength(120)] public string FullName { get; set; } = string.Empty;
    [Required, MaxLength(20)]  public string Phone { get; set; } = string.Empty;
    [Required, MaxLength(200)] public string Line1 { get; set; } = string.Empty;
    [MaxLength(200)]           public string? Line2 { get; set; }
    [Required, MaxLength(100)] public string City { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string State { get; set; } = string.Empty;
    // Postal / ZIP code. For India this must be a 6-digit pincode (validated in code against
    // the destination country); other countries use their own formats, so no fixed regex here.
    [MaxLength(20)]
    public string Pincode { get; set; } = string.Empty;
    [MaxLength(80)] public string Country { get; set; } = "India";
    public bool IsDefault { get; set; }
}

public class AddressDto : AddressRequest
{
    public string Id { get; set; } = string.Empty;
}

// ---------- Checkout / Orders ----------
public class CheckoutRequest
{
    /// <summary>Id of a saved address to ship to. Either this or <see cref="Address"/> is required.</summary>
    public string? AddressId { get; set; }

    /// <summary>An inline address (used when the customer did not save one).</summary>
    public AddressRequest? Address { get; set; }
}

public class QuoteDto
{
    public int SubtotalMinor { get; set; }
    public int ShippingMinor { get; set; }
    public int TotalMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public bool PincodeServiceable { get; set; }
    public string DeliveryEstimate { get; set; } = string.Empty;
}

public class OrderItemDto
{
    public string BookId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public ProductType Type { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int PriceMinor { get; set; }
}

public class OrderDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<OrderItemDto> Items { get; set; } = new();
    public int SubtotalMinor { get; set; }
    public int ShippingMinor { get; set; }
    public int TotalMinor { get; set; }
    public int OriginalTotalMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public OrderStatus Status { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public string PaymentProvider { get; set; } = string.Empty;
    public string? PaymentReference { get; set; }
    public AddressDto Address { get; set; } = new();
    public string? TrackingCode { get; set; }
    public RequestStatus? CancellationStatus { get; set; }
    public RequestStatus? ReturnStatus { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class DownloadTicketResponse
{
    public string Url { get; set; } = string.Empty;
    public int ExpiresInSeconds { get; set; }
}
