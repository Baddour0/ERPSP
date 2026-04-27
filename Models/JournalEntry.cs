namespace ERPSB.Models;

public class JournalEntry
{
    public Guid Id { get; set; }
    public DateTime Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;

    // Navigation Properties
    public ICollection<JournalLine> JournalLines { get; set; } = new List<JournalLine>();
}
