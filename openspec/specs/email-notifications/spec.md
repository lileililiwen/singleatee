# email-notifications Specification

## Purpose
TBD - created by archiving change add-email-notifications. Update Purpose after archive.
## Requirements
### Requirement: Email sending abstraction
The system SHALL send transactional email through an `IEmailSender` abstraction with an SMTP implementation configured via connection settings; when no provider is configured, sends SHALL be logged and skipped without error. Every sent message SHALL be recorded in an `EmailLog` (recipient, template key, status, timestamp).

#### Scenario: Unconfigured provider degrades gracefully
- **WHEN** email settings are absent and a notification is due
- **THEN** the send is skipped, logged, and the pipeline continues without failure

### Requirement: Expiry nudge digest
The system SHALL send at most one email per day per user listing stock items in the Expired or Critical buckets, only when at least one such item exists, and only to users who have not opted out.

#### Scenario: Critical item triggers next daily run
- **WHEN** a stock item enters the ≤2-day bucket and the daily job runs
- **THEN** the user receives one digest email naming that item

#### Scenario: No duplicate within 24 hours
- **WHEN** the daily job runs twice with unchanged expiring items
- **THEN** the second run sends nothing (sent-digest marker for the day)

### Requirement: Weekly plan reminder
Users with an active meal plan starting the next day SHALL receive a reminder email on the afternoon before start, containing the plan's shopping list link; users without an active plan MAY receive a re-engagement variant at most once per 14 days.

#### Scenario: Reminder before plan start
- **WHEN** a user's active plan starts tomorrow and reminders are enabled
- **THEN** a reminder email is queued that afternoon

### Requirement: Payment dunning emails
On `invoice.payment_failed`, the system SHALL send a "payment failed — update your card" email with portal link; if the subscription later terminates unpaid, a final confirmation of downgrade SHALL be sent.

#### Scenario: Dunning notice on failure
- **WHEN** a payment-failed webhook is processed
- **THEN** the subscriber receives exactly one dunning email per failed invoice event

### Requirement: Opt-out and compliance
Every user SHALL have per-notification-type opt-out preferences (default: expiry nudges off? no — default ON for expiry+plan, dunning always on as transactional). All emails SHALL include a plain unsubscribe link for optional types and a List-Unsubscribe header.

#### Scenario: Opted-out type never sends
- **WHEN** a user disables expiry nudges
- **THEN** the daily job skips them regardless of bucket state

#### Scenario: Transactional dunning cannot be disabled
- **WHEN** a Pro subscriber attempts to disable payment emails
- **THEN** the preference is rejected as non-opt-out-able

