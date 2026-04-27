using ERPSB.Data;
using ERPSB.DTOs;
using ERPSB.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ERPSB.Controllers;

/// <summary>
/// GET    /api/invoices                      — list all invoices (with partner)
/// GET    /api/invoices/{id}                 — get invoice + lines + partner
/// POST   /api/invoices                      — create invoice + auto-compute totals
/// PUT    /api/invoices/{id}                 — full update
/// PATCH  /api/invoices/{id}/status          — change status only (Draft→Sent→Paid)
/// DELETE /api/invoices/{id}                 — delete invoice
/// </summary>
[ApiController]
[Route("api/invoices")]
public class InvoicesController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public InvoicesController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET /api/invoices
    [HttpGet]
    public async Task<ActionResult<List<InvoiceDto>>> GetAll()
    {
        var invoices = await _db.Invoices
            .Include(i => i.Partner)
            .Include(i => i.InvoiceLines)
            .OrderByDescending(i => i.IssueDate)
            .ToListAsync();

        return Ok(invoices.Select(ToDto).ToList());
    }

    // GET /api/invoices/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<InvoiceDto>> GetById(Guid id)
    {
        var invoice = await _db.Invoices
            .Include(i => i.Partner)
            .Include(i => i.InvoiceLines)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (invoice is null) return NotFound();
        return Ok(ToDto(invoice));
    }

    // POST /api/invoices
    [HttpPost]
    public async Task<ActionResult<InvoiceDto>> Create([FromBody] CreateInvoiceRequest req)
    {
        // Validate partner exists
        var partner = await _db.Partners.FindAsync(req.PartnerId);
        if (partner is null)
            return BadRequest($"Partner with ID '{req.PartnerId}' not found.");

        if (!Enum.TryParse<InvoiceStatus>(req.Status, out var status))
            status = InvoiceStatus.Draft;

        // Build lines and compute totals
        var lines    = BuildLines(req.Lines);
        var subTotal = lines.Sum(l => l.Quantity * l.UnitPrice);
        var taxAmt   = lines.Sum(l => l.Quantity * l.UnitPrice * l.TaxRate / 100m);

        var invoice = new Invoice
        {
            Id            = Guid.NewGuid(),
            InvoiceNumber = req.InvoiceNumber,
            IssueDate     = req.IssueDate.ToUniversalTime(),
            PartnerId     = req.PartnerId,
            Status        = status,
            SubTotal      = subTotal,
            TaxAmount     = taxAmt,
            Total         = subTotal + taxAmt,
            InvoiceLines  = lines,
        };

        _db.Invoices.Add(invoice);
        await _db.SaveChangesAsync();

        // Reload with navigation props for the response
        await _db.Entry(invoice).Reference(i => i.Partner).LoadAsync();
        return CreatedAtAction(nameof(GetById), new { id = invoice.Id }, ToDto(invoice));
    }

    // PUT /api/invoices/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<InvoiceDto>> Update(Guid id, [FromBody] CreateInvoiceRequest req)
    {
        var invoice = await _db.Invoices
            .Include(i => i.InvoiceLines)
            .Include(i => i.Partner)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (invoice is null) return NotFound();

        var partner = await _db.Partners.FindAsync(req.PartnerId);
        if (partner is null) return BadRequest($"Partner '{req.PartnerId}' not found.");

        if (!Enum.TryParse<InvoiceStatus>(req.Status, out var status))
            status = InvoiceStatus.Draft;

        // Replace lines
        _db.InvoiceLines.RemoveRange(invoice.InvoiceLines);
        var lines    = BuildLines(req.Lines);
        var subTotal = lines.Sum(l => l.Quantity * l.UnitPrice);
        var taxAmt   = lines.Sum(l => l.Quantity * l.UnitPrice * l.TaxRate / 100m);

        invoice.InvoiceNumber = req.InvoiceNumber;
        invoice.IssueDate     = req.IssueDate.ToUniversalTime();
        invoice.PartnerId     = req.PartnerId;
        invoice.Status        = status;
        invoice.SubTotal      = subTotal;
        invoice.TaxAmount     = taxAmt;
        invoice.Total         = subTotal + taxAmt;
        invoice.InvoiceLines  = lines;

        await _db.SaveChangesAsync();
        await _db.Entry(invoice).Reference(i => i.Partner).LoadAsync();
        return Ok(ToDto(invoice));
    }

    // PATCH /api/invoices/{id}/status
    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<InvoiceDto>> UpdateStatus(Guid id, [FromBody] UpdateInvoiceStatusRequest req)
    {
        var invoice = await _db.Invoices
            .Include(i => i.Partner)
            .Include(i => i.InvoiceLines)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (invoice is null) return NotFound();

        if (!Enum.TryParse<InvoiceStatus>(req.Status, out var status))
            return BadRequest($"Invalid status '{req.Status}'.");

        invoice.Status = status;
        await _db.SaveChangesAsync();
        return Ok(ToDto(invoice));
    }

    // DELETE /api/invoices/{id}
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var invoice = await _db.Invoices
            .Include(i => i.InvoiceLines)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (invoice is null) return NotFound();

        _db.InvoiceLines.RemoveRange(invoice.InvoiceLines);
        _db.Invoices.Remove(invoice);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ── Helpers ──────────────────────────────────────────────

    private static List<InvoiceLine> BuildLines(List<CreateInvoiceLineRequest> requests) =>
        requests.Select(r => new InvoiceLine
        {
            Id          = Guid.NewGuid(),
            Description = r.Description,
            Quantity    = r.Quantity,
            UnitPrice   = r.UnitPrice,
            TaxRate     = r.TaxRate,
        }).ToList();

    private static InvoiceDto ToDto(Invoice i) => new(
        i.Id,
        i.InvoiceNumber,
        i.IssueDate,
        i.Partner is null
            ? new PartnerDto(i.PartnerId, "—", string.Empty, string.Empty, "Customer")
            : new PartnerDto(i.Partner.Id, i.Partner.Name, i.Partner.TaxId, i.Partner.Address, i.Partner.Type.ToString()),
        i.SubTotal,
        i.TaxAmount,
        i.Total,
        i.Status.ToString(),
        i.JournalEntryId,
        i.InvoiceLines.Select(l => new InvoiceLineDto(
            l.Id,
            l.Description,
            l.Quantity,
            l.UnitPrice,
            l.TaxRate,
            l.Quantity * l.UnitPrice * (1 + l.TaxRate / 100m)
        )).ToList()
    );
}
