## Context

Solo-operator product: email infra must be boring. SMTP via any provider (Mailgun/SES/Gmail app-password for dev). Templates as embedded files so copy edits don't need recompiles.

## Goals / Non-Goals

**Goals:**
- Zero-dependency abstraction; deterministic tests with stub sender.
- One email per user per day maximum for optional types.

**Non-Goals:**
- In-app notification center (future).
- Rich HTML design system — single simple responsive template.

## Decisions

1. **`IEmailSender` + `SmtpEmailSender`** using `System.Net.Mail.SmtpClient` replacement `MailKit`? — No: keep zero extra deps, use `System.Net.Mail` (adequate for transactional volume); MailKit swap later if STARTTLS issues arise.
   - Alternative considered: direct SendGrid/Mailgun API SDKs — rejected, vendor lock for no gain at this scale.
2. **Templates as embedded `.md`/`.html` files with `{{token}}` substitution**, same pattern as legal pages.
3. **Sent-marker table (`EmailLog`) doubles as dedupe**: unique index on (UserId, TemplateKey, Day) for daily digests.
4. **Scheduling:** Hangfire recurring jobs (expiry digest 08:00 UTC, plan reminders 15:00 local-approx UTC, dunning event-driven from webhook handler). Without Hangfire, jobs are registered but never fire — acceptable dev behavior.
5. **Preferences on `NotificationPreference` row per user** created lazily; missing row = all defaults ON.

## Risks / Trade-offs

- [Spam-foldering hurts the loop] → SPF/DKIM setup documented in ops runbook; List-Unsubscribe headers from day one.
- [UTC send times hit odd local hours] → v1 accepts fixed UTC slots; per-timezone scheduling deferred.

## Migration Plan

Additive schema; jobs register idempotently at startup.

## Open Questions

- Re-engagement email copy and 14-day cadence — confirm with first cohort data.
