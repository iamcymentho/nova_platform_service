namespace Platform.Domain.Transfers;

public enum TransferStatus
{
    Pending,
    Posted,
    Rejected,
    Reversed
}

public enum JournalDirection
{
    Debit,
    Credit
}
