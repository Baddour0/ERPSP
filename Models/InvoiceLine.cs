namespace ERPSB.Models;

public class InvoiceLine
{
    public Guid Id { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxRate { get; set; }
    
    public Guid InvoiceId { get; set; }

    // Navigation Properties
    public Invoice Invoice { get; set; } = null!;
}
