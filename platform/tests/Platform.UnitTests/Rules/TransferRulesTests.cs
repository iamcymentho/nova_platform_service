using Platform.Domain.Rules;
using Platform.Domain.Wallets;
using Platform.Shared.Errors;
using Platform.Shared.Money;

namespace Platform.UnitTests.Rules;

public class TransferRulesTests
{
    private static WalletSnapshot Wallet(Kobo balance, WalletStatus status = WalletStatus.Active) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "NGN", balance, status, Version: 0);

    [Fact]
    public void ValidateAmountPositive_rejects_zero()
    {
        Assert.Throws<ValidationFailedException>(() => TransferRules.ValidateAmountPositive(Kobo.Zero));
    }

    [Fact]
    public void ValidateAmountPositive_accepts_positive()
    {
        TransferRules.ValidateAmountPositive(Kobo.FromKobo(1));
    }

    [Fact]
    public void ValidateDistinctWallets_rejects_same_wallet()
    {
        var id = Guid.NewGuid();
        Assert.Throws<ValidationFailedException>(() => TransferRules.ValidateDistinctWallets(id, id));
    }

    [Fact]
    public void ValidateDistinctWallets_accepts_different_wallets()
    {
        TransferRules.ValidateDistinctWallets(Guid.NewGuid(), Guid.NewGuid());
    }

    [Fact]
    public void ValidateWalletExists_rejects_null()
    {
        Assert.Throws<NotFoundDomainException>(() => TransferRules.ValidateWalletExists(null, "Source"));
    }

    [Fact]
    public void ValidateWalletExists_accepts_present_wallet()
    {
        TransferRules.ValidateWalletExists(Wallet(Kobo.Zero), "Source");
    }

    [Theory]
    [InlineData(WalletStatus.Frozen)]
    [InlineData(WalletStatus.Closed)]
    public void ValidateWalletActive_rejects_non_active(WalletStatus status)
    {
        var wallet = Wallet(Kobo.Zero, status);
        Assert.Throws<WalletNotActiveException>(() => TransferRules.ValidateWalletActive(wallet, "Source"));
    }

    [Fact]
    public void ValidateWalletActive_accepts_active()
    {
        TransferRules.ValidateWalletActive(Wallet(Kobo.Zero, WalletStatus.Active), "Source");
    }

    [Fact]
    public void ValidateSufficientFunds_rejects_when_balance_below_amount()
    {
        var wallet = Wallet(Kobo.FromKobo(100));
        Assert.Throws<InsufficientFundsException>(() => TransferRules.ValidateSufficientFunds(wallet, Kobo.FromKobo(101)));
    }

    [Fact]
    public void ValidateSufficientFunds_accepts_when_balance_equals_amount()
    {
        var wallet = Wallet(Kobo.FromKobo(100));
        TransferRules.ValidateSufficientFunds(wallet, Kobo.FromKobo(100));
    }

    [Fact]
    public void ValidateDailyLimit_rejects_when_total_exceeds_limit()
    {
        Assert.Throws<DailyLimitExceededException>(() =>
            TransferRules.ValidateDailyLimit(Kobo.FromKobo(400), Kobo.FromKobo(200), Kobo.FromKobo(500)));
    }

    [Fact]
    public void ValidateDailyLimit_accepts_when_total_equals_limit()
    {
        TransferRules.ValidateDailyLimit(Kobo.FromKobo(300), Kobo.FromKobo(200), Kobo.FromKobo(500));
    }
}
