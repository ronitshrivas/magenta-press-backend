using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Common;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Public contact / enquiry form submission.</summary>
[ApiController]
[Route("api/enquiries")]
public class EnquiryController : ControllerBase
{
    private readonly IEnquiryService _enquiries;
    public EnquiryController(IEnquiryService enquiries) => _enquiries = enquiries;

    [HttpPost]
    public async Task<IActionResult> Submit(EnquiryRequest req, CancellationToken ct)
    {
        var id = await _enquiries.SubmitAsync(req.Name, req.Email, req.Phone, req.Topic, req.Message, ct);
        return Ok(new { id, status = "received" });
    }
}
