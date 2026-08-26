#!/usr/bin/env bash
# Provisions the SoloEats Stripe product and the two Pro prices.
# Usage: STRIPE_API_KEY=sk_live_... ./scripts/stripe-provision.sh
# Prints the price IDs to place in appsettings (Billing:PriceMonthly / Billing:PriceYearly).
set -euo pipefail

: "${STRIPE_API_KEY:?Set STRIPE_API_KEY first}"

auth="Authorization: Bearer ${STRIPE_API_KEY}"

echo "→ Creating product 'SoloEats Pro'…"
PRODUCT_ID=$(curl -sS -X POST https://api.stripe.com/v1/products \
  -H "$auth" \
  -d "name=SoloEats Pro" \
  -d "description=Unlimited imports, 7-day plans, AI substitutions, PDF export, plan archiving" | \
  python3 -c "import sys,json; print(json.load(sys.stdin)['id'])")
echo "  product: ${PRODUCT_ID}"

echo "→ Creating monthly price (\$5.99)…"
PRICE_MONTHLY=$(curl -sS -X POST https://api.stripe.com/v1/prices \
  -H "$auth" \
  -d "product=${PRODUCT_ID}" \
  -d "unit_amount=599" -d "currency=usd" -d "recurring[interval]=month" | \
  python3 -c "import sys,json; print(json.load(sys.stdin)['id'])")
echo "  price_monthly: ${PRICE_MONTHLY}"

echo "→ Creating yearly price (\$49.99)…"
PRICE_YEARLY=$(curl -sS -X POST https://api.stripe.com/v1/prices \
  -H "$auth" \
  -d "product=${PRODUCT_ID}" \
  -d "unit_amount=4999" -d "currency=usd" -d "recurring[interval]=year" | \
  python3 -c "import sys,json; print(json.load(sys.stdin)['id'])")
echo "  price_yearly: ${PRICE_YEARLY}"

cat <<EOF

Add to configuration:
  "Billing": {
    "WebhookSecret": "<from stripe listen / dashboard>",
    "PriceMonthly": "${PRICE_MONTHLY}",
    "PriceYearly": "${PRICE_YEARLY}"
  }
EOF
