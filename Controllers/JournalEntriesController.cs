using ERPSB.Data;
using ERPSB.DTOs;
using ERPSB.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ERPSB.Controllers;

/// <summary>
/// GET    /api/journal-entries          — list all entries (with lines + accounts)
/// GET    /api/journal-entries/{id}     — get one entry
/// POST   /api/journal-entries          — create a balanced journal entry
/// DELETE /api/journal-entries/{id}     — delete an entry
/// </summary>
[ApiController]
[Route("api/journal-entries")]
public class JournalEntriesController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public JournalEntriesController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET /api/journal-entries
    [HttpGet]
    public async Task<ActionResult<List<JournalEntryDto>>> GetAll()
    {
        var entries = await _db.JournalEntries
            .Include(je => je.JournalLines)
                .ThenInclude(jl => jl.Account)
            .OrderByDescending(je => je.Date)
            .ToListAsync();

        return Ok(entries.Select(ToDto).ToList());
    }

    // GET /api/journal-entries/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<JournalEntryDto>> GetById(Guid id)
    {
        var entry = await _db.JournalEntries
            .Include(je => je.JournalLines)
                .ThenInclude(jl => jl.Account)
            .FirstOrDefaultAsync(je => je.Id == id);

        if (entry is null) return NotFound();
        return Ok(ToDto(entry));
    }

    // POST /api/journal-entries
    [HttpPost]
    public async Task<ActionResult<JournalEntryDto>> Create([FromBody] CreateJournalEntryRequest req)
    {
        // Validate double-entry balance
        var totalDebit  = req.Lines.Sum(l => l.Debit);
        var totalCredit = req.Lines.Sum(l => l.Credit);
        if (Math.Abs(totalDebit - totalCredit) > 0.01m)
            return BadRequest($"Journal entry is not balanced. Debit={totalDebit}, Credit={totalCredit}");

        // Validate all accounts exist
        var accountIds = req.Lines.Select(l => l.AccountId).Distinct().ToList();
        var accounts   = await _db.Accounts
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id);

        var missing = accountIds.Where(id => !accounts.ContainsKey(id)).ToList();
        if (missing.Any())
            return BadRequest($"Account(s) not found: {string.Join(", ", missing)}");

        var entry = new JournalEntry
        {
            Id          = Guid.NewGuid(),
            Date        = req.Date.ToUniversalTime(),
            Description = req.Description,
            Reference   = req.Reference,
            JournalLines = req.Lines.Select(l => new JournalLine
            {
                Id        = Guid.NewGuid(),
                AccountId = l.AccountId,
                Debit     = l.Debit,
                Credit    = l.Credit,
            }).ToList(),
        };

        _db.JournalEntries.Add(entry);

        // Update account balances (debit increases asset/expense, credit increases liability/equity/income)
        foreach (var line in req.Lines)
        {
            var account = accounts[line.AccountId];
            var netEffect = account.Category switch
            {
                AccountCategory.Asset   or AccountCategory.Expense  => line.Debit  - line.Credit,
                AccountCategory.Liability or AccountCategory.Equity
                    or AccountCategory.Income                        => line.Credit - line.Debit,
                _ => 0m
            };
            account.Balance += netEffect;
        }

        await _db.SaveChangesAsync();

        // Reload for response
        await _db.Entry(entry)
            .Collection(je => je.JournalLines)
            .Query()
            .Include(jl => jl.Account)
            .LoadAsync();

        return CreatedAtAction(nameof(GetById), new { id = entry.Id }, ToDto(entry));
    }

    // DELETE /api/journal-entries/{id}
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var entry = await _db.JournalEntries
            .Include(je => je.JournalLines)
            .FirstOrDefaultAsync(je => je.Id == id);

        if (entry is null) return NotFound();

        _db.JournalLines.RemoveRange(entry.JournalLines);
        _db.JournalEntries.Remove(entry);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ── Mapper ────────────────────────────────────────────────
    private static JournalEntryDto ToDto(JournalEntry je) => new(
        je.Id,
        je.Reference,
        je.Date,
        je.Description,
        je.JournalLines.Select(l => new JournalLineDto(
            l.Id,
            new AccountDto(l.Account.Id, l.Account.Code, l.Account.Name, l.Account.Category.ToString(), l.Account.Balance),
            l.Debit,
            l.Credit
        )).ToList()
    );
}
