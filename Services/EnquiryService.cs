using MagentaPress.Data;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Services;

public interface IEnquiryService
{
    Task<string> SubmitAsync(string name, string email, string? phone, string topic, string message, CancellationToken ct = default);
}

public class EnquiryService : IEnquiryService
{
    private readonly AppDbContext _db;
    public EnquiryService(AppDbContext db) => _db = db;

    public async Task<string> SubmitAsync(string name, string email, string? phone, string topic, string message, CancellationToken ct = default)
    {
        var enquiry = new Enquiry { Name = name, Email = email, Phone = phone, Topic = topic, Message = message };
        _db.Enquiries.Add(enquiry);
        await _db.SaveChangesAsync(ct);
        return enquiry.Id;
    }
}
