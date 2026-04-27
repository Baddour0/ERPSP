namespace ERPSB.Models;

public class Partner
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TaxId { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public PartnerType Type { get; set; }

    // Navigation Properties
    public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
}
