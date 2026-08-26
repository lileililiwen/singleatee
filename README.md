# SoloEats

Dietary planning SaaS for people who cook for one. Import any recipe from the web, validate it against your diet, scale it to exactly one serving, and generate zero-waste weekly meal plans.

## Features

- **Recipe import** — paste a URL from any recipe site; schema.org extraction + LLM fallback for parsing
- **Diet compliance engine** — Keto, Mediterranean, Vegetarian, Vegan, Gluten-free, Low-FODMAP, Standard; user-defined custom modes (Pro)
- **True single-serving scaling** — linear scaling for staples, flavor-preserving curve for seasonings
- **Fridge inventory** — barcode scan (Open Food Facts), expiry tracking, consumption alerts
- **Weekly meal planning** — greedy + local-search planner, stock-first shopping lists grouped by aisle
- **Snack suggestions** — taxonomy-driven candidates validated against your diet, kcal-budget aware
- **Dinner side recommender** — ranks sides by open-pack reuse across the week
- **Subscription billing** — Stripe-backed Free/Pro tiers, webhook-driven provisioning
- **Notifications** — expiry digest, plan reminders, dunning emails, HMAC unsubscribe
- **i18n** — locale negotiation, JSON dictionaries, German (de-DE) pilot
- **SEO** — server-rendered recipe pages, Open Graph, structured data

## Tech Stack

| Layer | Technology |
|-------|-----------|
| Runtime | .NET 8, ASP.NET Core |
| Database | PostgreSQL, EF Core |
| Auth | ASP.NET Identity + JWT |
| Background jobs | Hangfire (optional) |
| Billing | Stripe.net |
| AI | OpenAI-compatible LLM API (optional) |
| Tests | xUnit, InMemory provider |

## Project Structure

```
SoloEats.sln
├── src/
│   ├── SoloEats.Domain/           Entities, enums, value objects
│   ├── SoloEats.DietEngine/       Rule evaluation, alias resolution, compliance
│   ├── SoloEats.Infrastructure/   EF Core, seeding, evaluator, stock
│   ├── SoloEats.Importer/         Recipe fetch, schema.org, LLM synthesis, scaling
│   ├── SoloEats.Planner/          Plan generation, shopping list, snacks, sides
│   ├── SoloEats.Notifications/    Email templates, expiry digest, plan reminders
│   └── SoloEats.Api/              Endpoints, auth, billing, Razor pages, SPA
├── tests/
│   └── SoloEats.Tests/            198 integration + unit tests
├── openspec/                      Spec-driven change management
└── scripts/                       Stripe provisioning
```

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- PostgreSQL 14+ (or use the in-memory provider for testing)
- (Optional) Stripe account for billing
- (Optional) OpenAI-compatible API key for LLM recipe synthesis

## Getting Started

```bash
# Clone
git clone <repo-url> && cd singleatee

# Restore
dotnet restore

# Run tests (no database required)
dotnet test

# Configure
cat > src/SoloEats.Api/appsettings.Development.json << 'EOF'
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Database=soloeats;Username=postgres;Password=postgres"
  },
  "Jwt": {
    "Key": "dev-only-signing-key-change-me-in-production-0123456789"
  },
  "Llm": {
    "ApiKey": "your-openai-key",
    "Model": "gpt-4o-mini"
  },
  "Billing": {
    "SecretKey": "sk_test_...",
    "WebhookSecret": "whsec_..."
  }
}
EOF

# Run
dotnet run --project src/SoloEats.Api
```

The API starts at `http://localhost:5000`. Static SPA pages are served from `wwwroot/`.

## API Overview

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/auth/register` | Create account |
| POST | `/api/auth/login` | Get JWT token |
| GET/PUT | `/api/me/profile` | Diet profile |
| POST | `/api/imports/` | Import recipe from URL |
| GET | `/api/recipes` | List imported recipes |
| POST | `/api/fridge` | Add fridge item |
| GET | `/api/fridge/lookup?barcode=...` | Barcode lookup |
| POST | `/api/plans/generate` | Generate meal plan |
| GET | `/api/plans/{id}` | Get plan details |
| POST | `/api/plans/{id}/swap` | Swap a meal |
| POST | `/api/plans/{id}/mark-cooked` | Mark meal cooked |
| GET | `/api/plans/{id}/shopping-list` | Shopping list |
| GET | `/api/i18n/{locale}` | Localized string bundle |
| POST | `/api/diets/custom` | Create custom diet mode (Pro) |

## Testing

```bash
# All tests (198)
dotnet test

# Filter by category
dotnet test --filter "PlanApiTests"
dotnet test --filter "SnackSideTests"
dotnet test --filter "I18nTests"
dotnet test --filter "CustomDietModeTests"
```

Tests use the EF Core InMemory provider — no PostgreSQL required.

## Configuration

Key settings in `appsettings.json` or environment variables:

| Key | Description | Default |
|-----|-------------|---------|
| `ConnectionStrings.Default` | PostgreSQL connection | `Host=localhost;Database=soloeats;Username=postgres;Password=postgres` |
| `Jwt:Key` | JWT signing key (min 32 chars) | dev-only key |
| `Llm:ApiKey` | OpenAI API key for recipe synthesis | — |
| `Llm:BaseUrl` | Custom LLM endpoint | `https://api.openai.com/v1` |
| `Llm:Model` | Model name | `gpt-4o-mini` |
| `Billing:SecretKey` | Stripe secret key | — |
| `Billing:WebhookSecret` | Stripe webhook secret | — |
| `Billing:PriceMonthly` | Stripe price ID | — |
| `Billing:PriceYearly` | Stripe price ID | — |
| `Email:Host` | SMTP host | — |
| `Email:From` | Sender address | `noreply@soloeats.app` |
| `App:PublicBaseUrl` | Public URL for emails/unsub | `http://localhost:5000` |
| `Seo:GoogleApiKey` | Google Custom Search key | — |
| `Seo:GoogleCx` | Search engine ID | — |
| `Hangfire` (connection string) | Enable background jobs | — |

## Stripe Provisioning

```bash
STRIPE_API_KEY=sk_test_... ./scripts/stripe-provision.sh
```

Creates the product and two prices, then prints the IDs to add to configuration.

## Localization

Add a locale by creating `src/SoloEats.Api/Localization/{locale}.json` with translated keys. The i18n framework automatically picks it up with en-US fallback.

Currently supported: **en-US**, **de-DE**.

## License

Proprietary. All rights reserved.
