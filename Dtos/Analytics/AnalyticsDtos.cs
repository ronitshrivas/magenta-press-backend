using System.ComponentModel.DataAnnotations;

namespace MagentaPress.Dtos.Analytics;

/// <summary>Sent by the storefront to record a page view. All fields optional except path.</summary>
public class RecordVisitRequest
{
    [Required, MaxLength(2048)]
    public string Path { get; set; } = string.Empty;

    [MaxLength(2048)]
    public string? Referrer { get; set; }

    /// <summary>An anonymous, client-generated session id (e.g. a random string stored in the
    /// browser). Optional; used to group page views into sessions.</summary>
    [MaxLength(100)]
    public string? SessionId { get; set; }
}

// ---------- Stats responses ----------

public class VisitorSummaryDto
{
    public int RangeDays { get; set; }
    public long TotalVisits { get; set; }
    public long UniqueVisitors { get; set; }
    public long VisitsToday { get; set; }
    public long UniqueVisitorsToday { get; set; }
}

public class DailyVisitsDto
{
    public string Date { get; set; } = string.Empty; // yyyy-MM-dd
    public long Visits { get; set; }
    public long UniqueVisitors { get; set; }
}

public class TopPageDto
{
    public string Path { get; set; } = string.Empty;
    public long Visits { get; set; }
}

public class TopReferrerDto
{
    public string Referrer { get; set; } = string.Empty;
    public long Visits { get; set; }
}
