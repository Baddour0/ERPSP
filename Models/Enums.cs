namespace ERPSB.Models;

public enum AccountCategory
{
    Asset,
    Liability,
    Equity,
    Income,
    Expense
}

public enum InvoiceStatus
{
    Draft,
    Sent,
    Paid,
    Overdue
}

public enum PartnerType
{
    Customer,
    Vendor
}
