namespace ERPSB.Models;

public class JournalLine
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public Guid JournalEntryId { get; set; }

    // Navigation Properties
    public Account Account { get; set; } = null!;
    public JournalEntry JournalEntry { get; set; } = null!;
}
