using ERPSB.Data;
using ERPSB.DTOs;
using ERPSB.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ERPSB.Controllers;

/// <summary>
/// GET  /api/partners          — list all partners
/// GET  /api/partners/{id}     — get one partner
/// POST /api/partners          — create a partner
/// PUT  /api/partners/{id}     — update a partner
/// DELETE /api/partners/{id}   — delete a partner
/// </summary>
[ApiController]
[Route("api/partners")]
public class PartnersController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public PartnersController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET /api/partners
    [HttpGet]
    public async Task<ActionResult<List<PartnerDto>>> GetAll()
    {
        var partners = await _db.Partners
            .OrderBy(p => p.Name)
            .Select(p => ToDto(p))
            .ToListAsync();

        return Ok(partners);
    }

    // GET /api/partners/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PartnerDto>> GetById(Guid id)
    {
        var partner = await _db.Partners.FindAsync(id);
        if (partner is null) return NotFound();
        return Ok(ToDto(partner));
    }

    // POST /api/partners
    [HttpPost]
    public async Task<ActionResult<PartnerDto>> Create([FromBody] CreatePartnerRequest req)
    {
        if (!Enum.TryParse<PartnerType>(req.Type, out var type))
            return BadRequest($"Invalid partner type '{req.Type}'. Use 'Customer' or 'Vendor'.");

        var partner = new Partner
        {
            Id      = Guid.NewGuid(),
            Name    = req.Name,
            TaxId   = req.TaxId   ?? string.Empty,
            Address = req.Address ?? string.Empty,
            Type    = type,
        };

        _db.Partners.Add(partner);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = partner.Id }, ToDto(partner));
    }

    // PUT /api/partners/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PartnerDto>> Update(Guid id, [FromBody] CreatePartnerRequest req)
    {
        var partner = await _db.Partners.FindAsync(id);
        if (partner is null) return NotFound();

        if (!Enum.TryParse<PartnerType>(req.Type, out var type))
            return BadRequest($"Invalid partner type '{req.Type}'.");

        partner.Name    = req.Name;
        partner.TaxId   = req.TaxId   ?? string.Empty;
        partner.Address = req.Address ?? string.Empty;
        partner.Type    = type;

        await _db.SaveChangesAsync();
        return Ok(ToDto(partner));
    }

    // DELETE /api/partners/{id}
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var partner = await _db.Partners.FindAsync(id);
        if (partner is null) return NotFound();

        _db.Partners.Remove(partner);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ── Mapper ───────────────────────────────────────────────
    private static PartnerDto ToDto(Partner p) => new(
        p.Id, p.Name, p.TaxId, p.Address, p.Type.ToString()
    );
}
