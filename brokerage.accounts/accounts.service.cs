using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using MongoDB.Driver;
using brokerage.Contract;

namespace brokerage.accounts; // 👈 Updated Namespace

public class AccountsService
{
    private readonly IMongoDatabase _db;
    private readonly IMongoCollection<Account> _accounts;
    private readonly IMongoCollection<JournalEntry> _journal;

    public AccountsService(IMongoDatabase db)
    {
        _db = db;
        _accounts = _db.GetCollection<Account>("accounts");
        _journal = _db.GetCollection<JournalEntry>("general_ledger");
    }

    public async Task SeedChartOfAccountsAsync()
    {
        var count = await _accounts.CountDocumentsAsync(_ => true);
        if (count > 0) return;

        var initialCOA = new List<Account>
        {
            new() { AccountCode = "1010", Name = "Cash & Clearing Account", Type = AccountType.Asset },
            new() { AccountCode = "1200", Name = "Accounts Receivable", Type = AccountType.Asset },
            new() { AccountCode = "2010", Name = "Accounts Payable", Type = AccountType.Liability },
            new() { AccountCode = "2200", Name = "Customer Escrow Deposits", Type = AccountType.Liability },
            new() { AccountCode = "3000", Name = "Retained Earnings", Type = AccountType.Equity },
            new() { AccountCode = "4010", Name = "Brokerage Commission Revenue", Type = AccountType.Revenue },
            new() { AccountCode = "5010", Name = "Platform Transaction Fees", Type = AccountType.Expense }
        };

        await _accounts.InsertManyAsync(initialCOA);
    }

    public async Task<List<Account>> GetChartOfAccountsAsync() => 
        await _accounts.Find(_ => true).ToListAsync();

    public async Task<IResult> PostJournalEntryAsync(JournalEntry entry)
    {
        if (entry.Lines == null || entry.Lines.Count < 2)
            return Results.BadRequest("A double-entry transaction requires at least 2 distinct lines.");

        decimal totalDebits = entry.Lines.Sum(l => l.Debit);
        decimal totalCredits = entry.Lines.Sum(l => l.Credit);

        if (totalDebits != totalCredits)
        {
            return Results.BadRequest($"Accounting Transaction is Unbalanced. Total Debits: {totalDebits}, Total Credits: {totalCredits}");
        }

        if (totalDebits <= 0)
        {
            return Results.BadRequest("Transaction amounts must be greater than zero.");
        }

        using var session = await _db.Client.StartSessionAsync();
        session.StartTransaction();

        try
        {
            foreach (var line in entry.Lines)
            {
                var account = await _accounts.Find(session, a => a.Id == line.AccountId || a.AccountCode == line.AccountCode)
                    .FirstOrDefaultAsync();

                if (account == null)
                {
                    throw new Exception($"Account '{line.AccountCode ?? line.AccountId}' does not exist in the Chart of Accounts.");
                }

                decimal balanceImpact = CalculateBalanceImpact(account.Type, line.Debit, line.Credit);

                var update = Builders<Account>.Update.Inc(a => a.CurrentBalance, balanceImpact);
                await _accounts.UpdateOneAsync(session, a => a.Id == account.Id, update);

                line.AccountId = account.Id;
                line.AccountCode = account.AccountCode;
            }

            entry.PostingDate = DateTime.UtcNow;
            await _journal.InsertOneAsync(session, entry);

            await session.CommitTransactionAsync();
            return Results.Ok(new { Message = "Journal Entry successfully posted.", EntryId = entry.Id });
        }
        catch (Exception ex)
        {
            await session.AbortTransactionAsync();
            return Results.BadRequest($"Ledger Posting Failed: {ex.Message}");
        }
    }

    private decimal CalculateBalanceImpact(AccountType type, decimal debit, decimal credit)
    {
        return type switch
        {
            AccountType.Asset or AccountType.Expense => debit - credit,
            AccountType.Liability or AccountType.Equity or AccountType.Revenue => credit - debit,
            _ => throw new ArgumentOutOfRangeException(nameof(type), "Unknown Account Classification.")
        };
    }
}