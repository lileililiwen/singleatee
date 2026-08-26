## 1. Auth Foundation

- [x] 1.1 Set up ASP.NET Identity with JWT issuance and `/api/auth/register|login` endpoints
- [x] 1.2 Add `IUserContext` scoped service resolving current user + profile per request

## 2. Profile Domain & API

- [x] 2.1 Add entities `DietProfile`, `ProfileBlacklistItem` with EF configuration
- [x] 2.2 Implement `PUT /api/me/profile` (pattern, calorie target, preference) with validation
- [x] 2.3 Implement blacklist CRUD endpoints resolving free text via alias resolver
- [x] 2.4 Enforce onboarding gate middleware/endpoint filter for diet-dependent routes

## 3. Rule Engine Integration

- [x] 3.1 Extend evaluation pipeline to merge personal blacklist into verdicts
- [x] 3.2 Stub `ISubscriptionLimits` with free-tier pattern-switch counting

## 4. Onboarding UI

- [x] 4.1 Build Diet Profile Settings page: mode picker, blacklist editor, calorie/preference inputs
- [x] 4.2 Redirect incomplete profiles to onboarding from gated pages

## 5. Tests

- [x] 5.1 Integration tests: profile CRUD, gate behavior, blacklist resolution
- [x] 5.2 Unit tests: personal-blacklist merging into rule-engine verdicts
