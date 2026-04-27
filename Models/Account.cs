namespace ERPSB.Models;

public class Account
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AccountCategory Category { get; set; }
    public decimal Balance { get; set; }

    // Navigation Properties
    public ICollection<JournalLine> JournalLines { get; set; } = new List<JournalLine>();
}
