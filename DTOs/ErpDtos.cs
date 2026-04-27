namespace ERPSB.DTOs;

// ── Partner DTOs ──────────────────────────────────────────────

public record PartnerDto(
    Guid Id,
    string Name,
    string TaxId,
    string Address,
    string Type           // "Customer" | "Vendor"
);

public record CreatePartnerRequest(
    string Name,
    string TaxId,
    string Address,
    string Type
);

// ── Account DTOs ──────────────────────────────────────────────

public record AccountDto(
    Guid Id,
    string Code,
    string Name,
    string Category,      // "Asset" | "Liability" | "Equity" | "Income" | "Expense"
    decimal Balance
);

// ── Invoice DTOs ──────────────────────────────────────────────

public record InvoiceLineDto(
    Guid Id,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    decimal Total           // computed: Quantity * UnitPrice * (1 + TaxRate/100)
);

public record InvoiceDto(
    Guid Id,
    string InvoiceNumber,
    DateTime IssueDate,
    PartnerDto Partner,
    decimal SubTotal,
    decimal TaxAmount,
    decimal Total,
    string Status,          // "Draft" | "Sent" | "Paid" | "Overdue"
    Guid? JournalEntryId,
    List<InvoiceLineDto> InvoiceLines
);

public record CreateInvoiceLineRequest(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxRate
);

public record CreateInvoiceRequest(
    string InvoiceNumber,
    DateTime IssueDate,
    Guid PartnerId,
    string Status,
    string? Notes,
    List<CreateInvoiceLineRequest> Lines
);

public record UpdateInvoiceStatusRequest(string Status);

// ── Journal DTOs ──────────────────────────────────────────────

public record JournalLineDto(
    Guid Id,
    AccountDto Account,
    decimal Debit,
    decimal Credit
);

public record JournalEntryDto(
    Guid Id,
    string Reference,
    DateTime Date,
    string Description,
    List<JournalLineDto> Lines
);

public record CreateJournalLineRequest(
    Guid AccountId,
    decimal Debit,
    decimal Credit
);

public record CreateJournalEntryRequest(
    DateTime Date,
    string Description,
    string Reference,
    List<CreateJournalLineRequest> Lines
);
