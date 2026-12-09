using System.ComponentModel.DataAnnotations;

namespace MagentaPress.Dtos.Common;

public class EnquiryRequest
{
    [Required, MaxLength(120)] public string Name { get; set; } = string.Empty;
    [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = string.Empty;
    [MaxLength(30)] public string? Phone { get; set; }
    [Required, MaxLength(120)] public string Topic { get; set; } = string.Empty;
    [Required, MaxLength(5000)] public string Message { get; set; } = string.Empty;
}
