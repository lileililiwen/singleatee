## 1. Infrastructure

- [x] 1.1 Create `SoloEats.Notifications` project: `IEmailSender`, `SmtpEmailSender`, `NullEmailSender` (unconfigured), `EmailLog` entity + EF config + migration
- [x] 1.2 Template engine: embedded templates, `{{token}}` substitution, template-key registry
- [x] 1.3 `NotificationPreference` entity (per-type opt-out) + API `GET/PUT /api/me/notifications`

## 2. Notification Types

- [x] 2.1 Expiry digest job: query Critical/Expired buckets, day-marker dedupe via EmailLog unique index
- [x] 2.2 Weekly plan reminder job: active-plan-starts-tomorrow query + re-engagement variant (14-day throttle)
- [x] 2.3 Dunning emails wired into billing webhook handler (payment_failed → notice; unpaid→downgrade confirmation)

## 3. Scheduling & Compliance

- [x] 3.1 Hangfire recurring registrations (08:00 UTC digest, 15:00 UTC reminders); no-op without Hangfire
- [x] 3.2 Unsubscribe link + List-Unsubscribe header on optional types; dunning marked transactional

## 4. Tests

- [x] 4.1 Unit tests: token substitution, dedupe marker, preference gating (opted-out skip, dunning always-on)
- [x] 4.2 Integration tests: expiry digest end-to-end with stub sender; reminder fires only when plan starts tomorrow
