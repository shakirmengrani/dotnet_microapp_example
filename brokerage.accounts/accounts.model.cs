using System;
using System.Collections.Generic;

namespace brokerage.accounts;

// 1. Chart of Accounts (COA) Account
public class Account
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string AccountCode { get; set; } = string.Empty; // e.g., "1010" for Cash, "2010" for AP
    public string Name { get; set; } = string.Empty;
    public AccountType Type { get; set; }
    public decimal CurrentBalance { get; set; } = 0.00m;
    public string Currency { get; set; } = "USD";
    public bool IsActive { get; set; } = true;
}

public enum AccountType
{
    Asset,       // Debit increase (+) / Credit decrease (-)
    Liability,   // Credit increase (+) / Debit decrease (-)
    Equity,      // Credit increase (+) / Debit decrease (-)
    Revenue,     // Credit increase (+) / Debit decrease (-)
    Expense      // Debit increase (+) / Credit decrease (-)
}

// 2. Journal Entry (The Wrapper Header)
public class JournalEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ReferenceNumber { get; set; } = string.Empty; // Transaction reference or invoice ID
    public string Description { get; set; } = string.Empty;
    public DateTime PostingDate { get; set; } = DateTime.UtcNow;
    public List<JournalLine> Lines { get; set; } = new();
}

// 3. Journal Line (Individual Debit/Credit legs)
public class JournalLine
{
    public string AccountId { get; set; } = string.Empty;
    public string AccountCode { get; set; } = string.Empty;
    public decimal Debit { get; set; } = 0.00m;
    public decimal Credit { get; set; } = 0.00m;
}