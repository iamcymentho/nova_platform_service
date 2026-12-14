using Platform.Domain.Wallets;
using Platform.Shared.Errors;
using Platform.Shared.Money;

namespace Platform.Domain.Rules;

/// <summary>
/// Pure, DB-free validation for the money path (section 4 and section 6.3 steps 3-4).
/// The locked transaction in Platform.Persistence calls these after taking the row locks, so the rule
/// itself stays unit-testable and the SQL mechanics stay out of the domain layer.
/// </summary>
public static class TransferRules
{
    public static void ValidateAmountPositive(Kobo amount)
    {
        if (!amount.IsPositive)
        {
            throw new ValidationFailedException(
                "Amount must be greater than zero.",
                new Dictionary<string, string[]> { ["amountKobo"] = ["Amount must be greater than zero."] });
        }
    }

    public static void ValidateDistinctWallets(Guid sourceWalletId, Guid destinationWalletId)
    {
        if (sourceWalletId == destinationWalletId)
        {
            throw new ValidationFailedException(
                "Source and destination wallet must be different.",
                new Dictionary<string, string[]> { ["destinationWalletId"] = ["Must differ from sourceWalletId."] });
        }
    }

    public static void ValidateWalletExists(WalletSnapshot? wallet, string role)
    {
        if (wallet is null)
            throw new NotFoundDomainException($"{role} wallet was not found.");
    }

    public static void ValidateWalletActive(WalletSnapshot wallet, string role)
    {
        if (wallet.Status != WalletStatus.Active)
            throw new WalletNotActiveException($"{role} wallet {wallet.Id} is not active.");
    }

    public static void ValidateSufficientFunds(WalletSnapshot source, Kobo amount)
    {
        if (source.BalanceKobo < amount)
            throw new InsufficientFundsException();
    }

    public static void ValidateDailyLimit(Kobo alreadySpentToday, Kobo amount, Kobo dailyLimit)
    {
        if (alreadySpentToday + amount > dailyLimit)
            throw new DailyLimitExceededException();
    }
}
