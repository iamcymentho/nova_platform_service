-- Section 5.1: table grants for ledger_app, applied after the migrator creates the schema.
-- No UPDATE or DELETE on audit_log or journal_entries - both are append-only.

grant select, insert, update on
    ledger.customers,
    ledger.wallets,
    ledger.transfers,
    ledger.outbox_messages
to ledger_app;

grant select, insert on ledger.journal_entries to ledger_app;
grant select, insert on ledger.audit_log to ledger_app;

grant usage, select on all sequences in schema ledger to ledger_app;
