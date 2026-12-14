#!/usr/bin/env bash
# Section 15.4: exercises the money path against a running docker-compose stack and exits non-zero
# on the first failure, printing the correlation ID of the failing request so it can be grepped out
# of the Serilog JSON logs.
#
# Usage: PLATFORM_URL=http://localhost:18080 NOVAWALLET_URL=http://localhost:18081 ./scripts/smoke.sh
set -euo pipefail

PLATFORM_URL="${PLATFORM_URL:-http://localhost:18080}"
NOVAWALLET_URL="${NOVAWALLET_URL:-http://localhost:18081}"
POSTGRES_CONTAINER="${POSTGRES_CONTAINER:-novapay-postgres-1}"

last_correlation_id=""

new_uuid() {
    if command -v uuidgen >/dev/null 2>&1; then
        uuidgen
    else
        # Portable fallback (uuidgen is missing on some local dev shells) - good enough for a test key,
        # not meant to be a spec-compliant UUID.
        od -An -tx1 -N16 /dev/urandom | tr -d ' \n' | sed -E 's/(.{8})(.{4})(.{4})(.{4})(.{12})/\1-\2-\3-\4-\5/'
    fi
}

fail() {
    echo "SMOKE TEST FAILED: $1" >&2
    if [ -n "$last_correlation_id" ]; then
        echo "Correlation ID of the failing request: $last_correlation_id" >&2
    fi
    exit 1
}

# Every response carries X-Correlation-Id; curl writes it to a header file we read back so a
# failure can always be attributed to one request, per section 15.4 point 8.
request() {
    local method="$1" url="$2" token="${3:-}" body="${4:-}" idem_key="${5:-}"
    local header_file body_file status
    header_file="$(mktemp)"
    body_file="$(mktemp)"

    local -a curl_args=(-sS -D "$header_file" -o "$body_file" -w '%{http_code}' -X "$method" "$url")
    [ -n "$token" ] && curl_args+=(-H "Authorization: Bearer $token")
    [ -n "$idem_key" ] && curl_args+=(-H "Idempotency-Key: $idem_key")
    if [ -n "$body" ]; then
        curl_args+=(-H "Content-Type: application/json" --data "$body")
    fi

    status="$(curl "${curl_args[@]}")"
    last_correlation_id="$(grep -i '^X-Correlation-Id:' "$header_file" | tr -d '\r' | cut -d' ' -f2- || true)"

    echo "$status" > "${body_file}.status"
    echo "$header_file" > "${body_file}.headers"
    echo "$body_file"
}

response_body() { cat "$1"; }
response_status() { cat "${1}.status"; }
response_header() { grep -i "^$2:" "$(cat "${1}.headers")" | tr -d '\r' | cut -d' ' -f2- || true; }

echo "1. Seeding two customer records (onboarding is out of scope for this phase - see docs/ASSUMPTIONS.md)..."
customer_a="$(new_uuid)"
customer_b="$(new_uuid)"
docker exec "$POSTGRES_CONTAINER" psql -U postgres -d novapay -q -c \
    "insert into ledger.customers (id, kyc_tier, status, created_at) values ('$customer_a', 1, 'ACTIVE', now()), ('$customer_b', 1, 'ACTIVE', now())" \
    >/dev/null || fail "could not seed customer records"

echo "2. Getting dev tokens..."
res="$(request POST "$PLATFORM_URL/dev/identity/token" "" "{\"customerId\":\"$customer_a\"}")"
[ "$(response_status "$res")" = "200" ] || fail "token issuance for customer A returned $(response_status "$res")"
token_a="$(jq -r '.accessToken' "$res")"

res="$(request POST "$PLATFORM_URL/dev/identity/token" "" "{\"customerId\":\"$customer_b\"}")"
[ "$(response_status "$res")" = "200" ] || fail "token issuance for customer B returned $(response_status "$res")"
token_b="$(jq -r '.accessToken' "$res")"

echo "3. Creating two wallets..."
res="$(request POST "$NOVAWALLET_URL/v1/wallets" "$token_a" "{\"customerId\":\"$customer_a\"}")"
[ "$(response_status "$res")" = "201" ] || fail "wallet A creation returned $(response_status "$res"): $(response_body "$res")"
wallet_a="$(jq -r '.walletId' "$res")"

res="$(request POST "$NOVAWALLET_URL/v1/wallets" "$token_b" "{\"customerId\":\"$customer_b\"}")"
[ "$(response_status "$res")" = "201" ] || fail "wallet B creation returned $(response_status "$res"): $(response_body "$res")"
wallet_b="$(jq -r '.walletId' "$res")"

echo "4. Crediting wallet A with NGN 10,000.00..."
res="$(request POST "$NOVAWALLET_URL/v1/wallets/$wallet_a/credit" "$token_a" \
    '{"amountNaira":"10000.00","reference":"smoke-credit"}' "smoke-credit-$(new_uuid)")"
[ "$(response_status "$res")" = "201" ] || fail "credit returned $(response_status "$res"): $(response_body "$res")"

echo "5. Transferring NGN 2,500.00 from A to B with an idempotency key..."
transfer_key="smoke-transfer-$(new_uuid)"
transfer_body="{\"sourceWalletId\":\"$wallet_a\",\"destinationWalletId\":\"$wallet_b\",\"amountNaira\":\"2500.00\",\"reference\":\"smoke-transfer\"}"
res="$(request POST "$NOVAWALLET_URL/v1/transfers" "$token_a" "$transfer_body" "$transfer_key")"
[ "$(response_status "$res")" = "201" ] || fail "transfer returned $(response_status "$res"): $(response_body "$res")"
transfer_id="$(jq -r '.transferId' "$res")"

echo "6. Replaying the same transfer request and checking Idempotent-Replayed: true..."
res="$(request POST "$NOVAWALLET_URL/v1/transfers" "$token_a" "$transfer_body" "$transfer_key")"
[ "$(response_status "$res")" = "200" ] || fail "replay returned $(response_status "$res") (expected 200)"
[ "$(response_header "$res" "Idempotent-Replayed")" = "true" ] || fail "replay is missing Idempotent-Replayed: true header"
replay_transfer_id="$(jq -r '.transferId' "$res")"
[ "$replay_transfer_id" = "$transfer_id" ] || fail "replay returned a different transferId ($replay_transfer_id != $transfer_id)"

echo "7. Reading both balances and checking the arithmetic..."
res="$(request GET "$NOVAWALLET_URL/v1/wallets/$wallet_a/balance" "$token_a")"
[ "$(response_status "$res")" = "200" ] || fail "balance A returned $(response_status "$res")"
balance_a="$(jq -r '.balanceKobo' "$res")"
[ "$balance_a" = "750000" ] || fail "wallet A balance is $balance_a kobo, expected 750000 (10000.00 credited - 2500.00 transferred)"

res="$(request GET "$NOVAWALLET_URL/v1/wallets/$wallet_b/balance" "$token_b")"
[ "$(response_status "$res")" = "200" ] || fail "balance B returned $(response_status "$res")"
balance_b="$(jq -r '.balanceKobo' "$res")"
[ "$balance_b" = "250000" ] || fail "wallet B balance is $balance_b kobo, expected 250000 (2500.00 transferred in)"

echo "8. Reading the statement and checking the two journal entries sum to zero..."
res="$(request GET "$NOVAWALLET_URL/v1/wallets/$wallet_a/statement" "$token_a")"
[ "$(response_status "$res")" = "200" ] || fail "statement returned $(response_status "$res")"
debit_amount="$(jq -r --arg tid "$transfer_id" '.entries[] | select(.transferId == $tid and .direction == "Debit") | .amountKobo' "$res")"
[ "$debit_amount" = "250000" ] || fail "statement is missing the expected debit entry for transfer $transfer_id"

sum="$(docker exec "$POSTGRES_CONTAINER" psql -U postgres -d novapay -t -A -c \
    "select coalesce(sum(case when direction = 'DR' then amount_kobo else -amount_kobo end), -1) from ledger.journal_entries where transfer_id = '$transfer_id'")"
[ "$sum" = "0" ] || fail "journal entries for transfer $transfer_id do not sum to zero (got $sum)"

echo "9. Checking /health/ready on both services..."
res="$(request GET "$PLATFORM_URL/health/ready")"
[ "$(response_status "$res")" = "200" ] || fail "platform /health/ready returned $(response_status "$res")"
res="$(request GET "$NOVAWALLET_URL/health/ready")"
[ "$(response_status "$res")" = "200" ] || fail "novawallet /health/ready returned $(response_status "$res")"

echo "SMOKE TEST PASSED"
