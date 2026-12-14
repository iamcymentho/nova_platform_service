using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Platform.Infrastructure.EfCore.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ledger");

            migrationBuilder.CreateTable(
                name: "audit_log",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    entity_type = table.Column<string>(type: "text", nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    before_kobo = table.Column<long>(type: "bigint", nullable: true),
                    after_kobo = table.Column<long>(type: "bigint", nullable: true),
                    actor = table.Column<string>(type: "text", nullable: false),
                    correlation_id = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_log", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "customers",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kyc_tier = table.Column<short>(type: "smallint", nullable: false),
                    bvn_hash = table.Column<byte[]>(type: "bytea", nullable: true),
                    bvn_encrypted = table.Column<byte[]>(type: "bytea", nullable: true),
                    nin_hash = table.Column<byte[]>(type: "bytea", nullable: true),
                    nin_encrypted = table.Column<byte[]>(type: "bytea", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_customers", x => x.id);
                    table.CheckConstraint("ck_customers_kyc_tier", "kyc_tier between 0 and 3");
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    topic = table.Column<string>(type: "text", nullable: false),
                    message_key = table.Column<string>(type: "text", nullable: false),
                    payload_json = table.Column<string>(type: "jsonb", nullable: false),
                    schema_version = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox_messages", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "wallets",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    balance_kobo = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wallets", x => x.id);
                    table.CheckConstraint("ck_wallets_balance_non_negative", "balance_kobo >= 0");
                    table.CheckConstraint("ck_wallets_currency", "currency = 'NGN'");
                    table.CheckConstraint("ck_wallets_status", "status in ('ACTIVE','FROZEN','CLOSED')");
                    table.ForeignKey(
                        name: "fk_wallets_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "ledger",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "transfers",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_wallet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    destination_wallet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount_kobo = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    idempotency_key = table.Column<string>(type: "text", nullable: false),
                    payload_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    reference = table.Column<string>(type: "text", nullable: true),
                    reversal_of = table.Column<Guid>(type: "uuid", nullable: true),
                    rejection_problem_type = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transfers", x => x.id);
                    table.CheckConstraint("ck_transfers_amount_positive", "amount_kobo > 0");
                    table.CheckConstraint("ck_transfers_distinct_wallets", "source_wallet_id <> destination_wallet_id");
                    table.CheckConstraint("ck_transfers_status", "status in ('POSTED','REJECTED','REVERSED','PENDING')");
                    table.ForeignKey(
                        name: "fk_transfers_transfers_reversal_of",
                        column: x => x.reversal_of,
                        principalSchema: "ledger",
                        principalTable: "transfers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transfers_wallets_destination_wallet_id",
                        column: x => x.destination_wallet_id,
                        principalSchema: "ledger",
                        principalTable: "wallets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transfers_wallets_source_wallet_id",
                        column: x => x.source_wallet_id,
                        principalSchema: "ledger",
                        principalTable: "wallets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "journal_entries",
                schema: "ledger",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    transfer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    wallet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    direction = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    amount_kobo = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_journal_entries", x => x.id);
                    table.CheckConstraint("ck_journal_amount_positive", "amount_kobo > 0");
                    table.CheckConstraint("ck_journal_direction", "direction in ('DR','CR')");
                    table.ForeignKey(
                        name: "fk_journal_entries_transfers_transfer_id",
                        column: x => x.transfer_id,
                        principalSchema: "ledger",
                        principalTable: "transfers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_journal_entries_wallets_wallet_id",
                        column: x => x.wallet_id,
                        principalSchema: "ledger",
                        principalTable: "wallets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_journal_entries_transfer_id",
                schema: "ledger",
                table: "journal_entries",
                column: "transfer_id");

            migrationBuilder.CreateIndex(
                name: "ix_journal_entries_wallet_id_created_at_id",
                schema: "ledger",
                table: "journal_entries",
                columns: new[] { "wallet_id", "created_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_published_at",
                schema: "ledger",
                table: "outbox_messages",
                column: "published_at",
                filter: "published_at is null");

            migrationBuilder.CreateIndex(
                name: "ix_transfers_destination_wallet_id",
                schema: "ledger",
                table: "transfers",
                column: "destination_wallet_id");

            migrationBuilder.CreateIndex(
                name: "ix_transfers_idempotency_key",
                schema: "ledger",
                table: "transfers",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_transfers_reversal_of",
                schema: "ledger",
                table: "transfers",
                column: "reversal_of");

            migrationBuilder.CreateIndex(
                name: "ix_transfers_source_wallet_id_created_at",
                schema: "ledger",
                table: "transfers",
                columns: new[] { "source_wallet_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_wallets_customer_id",
                schema: "ledger",
                table: "wallets",
                column: "customer_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_log",
                schema: "ledger");

            migrationBuilder.DropTable(
                name: "journal_entries",
                schema: "ledger");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "ledger");

            migrationBuilder.DropTable(
                name: "transfers",
                schema: "ledger");

            migrationBuilder.DropTable(
                name: "wallets",
                schema: "ledger");

            migrationBuilder.DropTable(
                name: "customers",
                schema: "ledger");
        }
    }
}
