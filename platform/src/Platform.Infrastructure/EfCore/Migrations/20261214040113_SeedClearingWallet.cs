using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Platform.Infrastructure.EfCore.Migrations
{
    /// <summary>
    /// Section 6: a simulated inbound NIP credit is modelled as a transfer from a system clearing wallet
    /// (Platform.Domain.Wallets.WellKnownWallets), so the double-entry invariant still holds. This wallet
    /// is pre-funded with a very large balance - see docs/ASSUMPTIONS.md.
    /// </summary>
    public partial class SeedClearingWallet : Migration
    {
        private const string ClearingCustomerId = "00000000-0000-0000-0000-00000000000c";
        private const string ClearingWalletId = "00000000-0000-0000-0000-000000000001";
        private const long ClearingWalletBalanceKobo = 100_000_000_000_000; // NGN 1,000,000,000,000.00

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                insert into ledger.customers (id, kyc_tier, status, created_at)
                values ('{ClearingCustomerId}', 3, 'ACTIVE', now())
                on conflict (id) do nothing;
                """);

            migrationBuilder.Sql($"""
                insert into ledger.wallets (id, customer_id, currency, balance_kobo, status, version, created_at)
                values ('{ClearingWalletId}', '{ClearingCustomerId}', 'NGN', {ClearingWalletBalanceKobo}, 'ACTIVE', 0, now())
                on conflict (id) do nothing;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"delete from ledger.wallets where id = '{ClearingWalletId}';");
            migrationBuilder.Sql($"delete from ledger.customers where id = '{ClearingCustomerId}';");
        }
    }
}
