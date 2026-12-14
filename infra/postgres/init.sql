-- Section 5.1: database roles. Runs once via postgres's docker-entrypoint-initdb.d, as the postgres superuser.
-- The application never connects as a superuser; table-level grants are applied by infra/postgres/grants.sql
-- after migrations create the tables (see migrator service in docker-compose.yml).

create role ledger_migrator login password 'change_me_migrator_password';
create role ledger_app login password 'change_me_app_password';

create database novapay owner postgres;

\connect novapay

create schema if not exists ledger authorization ledger_migrator;

grant usage on schema ledger to ledger_app;
