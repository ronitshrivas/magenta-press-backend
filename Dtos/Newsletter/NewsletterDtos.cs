using System.ComponentModel.DataAnnotations;

namespace MagentaPress.Dtos.Newsletter;

public class SubscribeRequest
{
    [Required, EmailAddress, MaxLength(320)] public string Email { get; set; } = string.Empty;
    [MaxLength(100)] public string? Source { get; set; }
}

public class SubscribeResultDto
{
    public bool Subscribed { get; set; }
    public bool AlreadySubscribed { get; set; }
    public string Message { get; set; } = string.Empty;
}

/// <summary>Admin view of a subscriber.</summary>
public class SubscriberDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string Source { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UnsubscribedAt { get; set; }
}
