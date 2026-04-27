using ERPSB.Data;
using ERPSB.DTOs;
using ERPSB.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ERPSB.Controllers;

/// <summary>
/// GET    /api/accounts         — list all accounts
/// GET    /api/accounts/{id}    — get one account
/// POST   /api/accounts         — create account
/// PUT    /api/accounts/{id}    — update account
/// DELETE /api/accounts/{id}    — delete account
/// </summary>
[ApiController]
[Route("api/accounts")]
public class AccountsController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public AccountsController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET /api/accounts
    [HttpGet]
    public async Task<ActionResult<List<AccountDto>>> GetAll()
    {
        var accounts = await _db.Accounts
            .OrderBy(a => a.Code)
            .Select(a => ToDto(a))
            .ToListAsync();

        return Ok(accounts);
    }

    // GET /api/accounts/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AccountDto>> GetById(Guid id)
    {
        var account = await _db.Accounts.FindAsync(id);
        if (account is null) return NotFound();
        return Ok(ToDto(account));
    }

    // POST /api/accounts
    [HttpPost]
    public async Task<ActionResult<AccountDto>> Create([FromBody] AccountDto req)
    {
        if (!Enum.TryParse<AccountCategory>(req.Category, out var cat))
            return BadRequest($"Invalid category '{req.Category}'.");

        var account = new Account
        {
            Id       = Guid.NewGuid(),
            Code     = req.Code,
            Name     = req.Name,
            Category = cat,
            Balance  = req.Balance,
        };

        _db.Accounts.Add(account);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = account.Id }, ToDto(account));
    }

    // PUT /api/accounts/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AccountDto>> Update(Guid id, [FromBody] AccountDto req)
    {
        var account = await _db.Accounts.FindAsync(id);
        if (account is null) return NotFound();

        if (!Enum.TryParse<AccountCategory>(req.Category, out var cat))
            return BadRequest($"Invalid category '{req.Category}'.");

        account.Code     = req.Code;
        account.Name     = req.Name;
        account.Category = cat;
        account.Balance  = req.Balance;

        await _db.SaveChangesAsync();
        return Ok(ToDto(account));
    }

    // DELETE /api/accounts/{id}
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var account = await _db.Accounts.FindAsync(id);
        if (account is null) return NotFound();

        _db.Accounts.Remove(account);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ── Mapper ────────────────────────────────────────────────
    private static AccountDto ToDto(Account a) => new(
        a.Id, a.Code, a.Name, a.Category.ToString(), a.Balance
    );
}
