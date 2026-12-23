# RangePass — Codex Project Handoff

**Status:** Product definition and implementation brief  
**Prepared:** November 24, 2026  
**Project type:** Consumer mobile application with optional participating-range integrations  
**Primary platforms:** iOS and Android using .NET MAUI Blazor Hybrid  
**Primary audience:** Firearms range customers, especially California CCW holders

---

## 1. Mission

Build **RangePass**, a mobile-first digital range-visit journal that allows users to document their visits to shooting ranges and retain supporting evidence in one secure place.

An actual shooting range has expressed interest in this concept and specifically requested that customers be able to:

1. Check in to a range.
2. Log the **date and time** of the visit.
3. Record **how many rounds they fired**.
4. Attach **photos of targets**.
5. Attach **photos of receipts** as supporting evidence.

Users should then be able to review their visit history and export a coherent training record. The first goal is a working pilot with that range, not an elaborate firearms management platform.

### Important legal/product distinction

The range believes California may eventually require CCW holders to prove ongoing practice or training between renewals. **Treat that as an unverified future possibility, not an existing legal requirement.** Do not claim that RangePass is government-approved, legally required, or sufficient to satisfy a CCW issuing authority. Any future compliance module must be based on verified statutes, regulations, and the accepting authority's requirements.

A user-entered session is **self-reported**. A receipt or target image is **user-supplied evidence**, not independent confirmation of attendance, date, or rounds fired. A future range-verified visit may prove attendance, but only to the extent actually confirmed by an authorized range representative.

## 2. Business objective and assumptions

- Owner is an experienced full-stack C#/.NET/Blazor developer building this as a side business.
- Initial distribution partner is a shooting range willing to introduce the app to customers.
- The **consumer pays**; the range is primarily a discovery/distribution partner, with optional administrative or verification features later.
- The long-term objective is approximately **$2,000/month in side income**. Do not confuse revenue with profit.
- Pricing hypotheses to validate: approximately **$4.99/month** or **$29.99/year** for a premium account. These are experiments, **not finalized pricing**.
- First pilot can be free; add production billing only after demonstrating sustained usage and willingness to pay.
- The app must work at **any range**, not only a participating partner.

**North-star metric:** Users who log a second and third genuine range visit, not merely app installs.

Early validation measures: activated users; completed visits; visit-to-visit retention; evidence attachment rate; PDF export usage; purchase intent/conversion; cost to store evidence per active user.

## 3. Product principles

1. **Fast check-in.** A user should be able to start a visit in seconds.
2. **Evidence first.** Make target and receipt capture seamless using the phone camera or photo picker.
3. **Accuracy without overclaiming.** Distinguish self-reported facts from upload timestamps and any independently verified assertions.
4. **Privacy first.** Records are private unless the user deliberately shares or exports them.
5. **Works anywhere.** No partnership or verification is required to log a range visit.
6. **Minimal MVP.** Do not build firearms inventory, tactical drills, ballistics calculators, ammunition commerce, or social networking.
7. **Cross-platform.** Deliver with .NET MAUI Blazor Hybrid, not a website packaged to look like a mobile app.
8. **Maintainable architecture.** Clean boundaries and tests, but avoid unnecessary abstractions.

## 4. Scope

### MVP (first pilot)

**Account**
- Sign up/sign in and sign out using a proven identity solution.
- View basic account details and delete account/data.

**Start or log a range visit**
- Select an existing range by name or add a custom range name.
- Start a session with the device's local date/time and timezone; record authoritative server receipt times separately.
- Allow an explicitly labeled manually entered/past session date and time.
- Optionally request location permission for convenience; it is never required for use.
- Enter a nonnegative integer number of rounds fired. Allow zero/unknown for a session that has not finished.
- Optional notes, limited in length.
- Save the visit as a draft or complete it.

**Evidence**
- Take or select one or more target photos.
- Take or select one or more receipt photos, with optional PDF attachment if feasible.
- Categorize attachments as `Target`, `Receipt`, or `Other`.
- Preview, remove, and re-upload attachments before completing a visit.
- Store the original uploaded file privately, plus a separate smaller display thumbnail when supported.
- Display upload state and retry errors clearly.

**Records**
- Show a newest-first timeline of visits with range name, date/time, round count, evidence count, and status.
- Open a visit for details and attached evidence.
- Edit self-reported fields, preserving audit information for meaningful changes.
- Filter by date range and range if inexpensive to implement.
- Generate/export a PDF history with date, time, range, round count, notes, evidence references or thumbnails, and a clear self-reported/unverified disclaimer.

**Offline behavior**
- A user may draft a visit and queue attachment uploads while connectivity is unavailable.
- Sync when connectivity returns; never silently claim an upload succeeded before server confirmation.
- If secure offline attachment handling is impractical for the initial vertical slice, document the limitation and complete it before pilot release.

**Operational basics**
- Structured logging and server-side error handling.
- No secrets in source code.
- Tests for essential business rules and API authorization.
- Configurable development and production settings.

### Phase 2 (after the pilot proves demand)

- Range-specific QR code for quicker range selection and optional time-stamped arrival event.
- **Explicit staff verification:** authorized range staff confirm attendance via an authenticated workflow. Do not treat scanning a public QR code as verification.
- Web dashboard for participating ranges, without exposing customers' private records by default.
- More polished PDF evidence packets and instructor-signed qualification documents.
- CCW permit-renewal reminders and document vault.
- In-app purchases/subscriptions and limited free/premium tiers.
- Range referral links or promotional codes.

### Out of scope for MVP

- Government or law-enforcement integrations.
- Automatic claims of legal compliance or official certification.
- Automatic proof of rounds fired from a receipt or photo.
- AI target scoring or firearm performance advice.
- Firearm serial numbers, home addresses, or permit-number collection.
- Complex range-management systems, POS, scheduling, billing, or CRM.
- Community/social feeds and public user profiles.

## 5. Proposed technical stack

Use the project's supported **.NET 10** toolchain unless the repository already establishes a compatible, newer supported baseline. Verify installed workloads and package compatibility before choosing package versions.

| Layer | Technology | Notes |
|---|---|---|
| Mobile | .NET MAUI Blazor Hybrid | Android and iOS; reusable Razor UI |
| API | ASP.NET Core Web API | JSON HTTP endpoints; OpenAPI in development |
| Domain | C# class library | Entities and invariants, no UI dependencies |
| Application | C# class library | Use cases, interfaces, validation |
| Persistence | EF Core + MySQL | Familiar stack; migrations required |
| Media storage | Private S3-compatible object storage | Local dev may use MinIO; production provider configurable |
| Local drafts | SQLite/app-private files | Guard locally retained evidence; reconcile sync failures |
| Authentication | Established OIDC/OAuth provider or managed identity | Native authorization-code + PKCE flow; no custom password/refresh-token design |
| Tests | xUnit or existing standard | Domain, application, and relevant API integration tests |
| Range dashboard (later) | Blazor web app | Share DTOs/services and useful components |

### Suggested solution structure

```text
RangePass.sln
├── src/
│   ├── RangePass.Mobile/          # .NET MAUI Blazor Hybrid
│   ├── RangePass.Api/             # ASP.NET Core API
│   ├── RangePass.Domain/          # Domain entities and enums
│   ├── RangePass.Application/     # Use cases, service contracts
│   ├── RangePass.Infrastructure/  # EF Core, object storage, adapters
│   └── RangePass.Contracts/       # Request/response DTOs
├── tests/
│   ├── RangePass.Domain.Tests/
│   ├── RangePass.Application.Tests/
│   └── RangePass.Api.Tests/
├── infra/                          # Local database/object storage setup
├── docs/
│   ├── architecture.md
│   ├── privacy-and-evidence.md
│   └── roadmap.md
└── README.md
```

Add a shared Razor component library only if there is meaningful UI reuse. Avoid creating additional projects simply for theoretical future needs. Do not copy proprietary code, client data, or employer-owned work from other projects.

## 6. Core domain model

Start with these concepts; refine names to suit idiomatic C# and EF Core.

### User
- `Id`
- `IdentityProviderSubjectId` (or managed identity mapping)
- `Email` if needed for account and notices
- `CreatedAtUtc`, `DeletedAtUtc?`

### RangeLocation
- `Id`
- `Name`
- `City`, `State`, `Country` (optional for custom ranges)
- `IsPartnerRange`
- `CreatedAtUtc`

### RangeSession
- `Id` (UUID/ULID)
- `UserId`
- `RangeLocationId?`
- `CustomRangeName?` when not in directory
- `StartedAtUtc?`
- `EndedAtUtc?`
- `VisitLocalDateTime` and `VisitTimeZoneId` for display/history
- `RoundsFired?` nonnegative integer
- `Notes?`
- `Status`: `Draft`, `Completed`
- `EntryMethod`: `SelfReported`, future `RangeQrCheckIn`
- `CreatedAtUtc`, `UpdatedAtUtc`, `CompletedAtUtc?`
- `CreatedOffline` (optional sync metadata)

### EvidenceAttachment
- `Id`
- `SessionId`, `UploadedByUserId`
- `Category`: `Target`, `Receipt`, `Other`
- `OriginalFileName` (sanitized display-only value)
- `ContentType`, `LengthBytes`
- `StorageObjectKey` (private, opaque)
- `ThumbnailObjectKey?`
- `Sha256` of original stored bytes, computed server-side
- `CapturedAtUtc?` only if reliably supplied; may be unverified
- `UploadedAtUtc` authoritative server timestamp
- `UploadStatus`: `Pending`, `Available`, `Rejected`

### VerificationRecord (future)
- `Id`, `SessionId`, `RangeLocationId`, `VerifiedByStaffUserId`
- `VerificationType`: `AttendanceOnly` initially
- `VerifiedAtUtc`
- `RevokedAtUtc?`, `Reason?`
- Never imply this validates rounds fired or training performance unless a separate workflow explicitly supports it.

### AuditEvent
- `Id`, `ActorId?`, `SessionId?`, `Action`, `OccurredAtUtc`, `DetailsJson?`
- Record events such as completion, material edit, evidence upload, verification, and deletion.
- Do not retain unnecessary sensitive data in logs.

**Ownership invariant:** Every session belongs to exactly one user. All session and evidence access must be authorized by ownership, not just by knowing an ID.

## 7. API outline

Version endpoints under `/api/v1`. Names may vary if documented consistently.

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/me` | Current user profile |
| DELETE | `/me` | Request account/data deletion |
| GET | `/ranges?query=...` | Search ranges |
| POST | `/ranges/custom` | Optionally add an unverified/custom range |
| GET | `/sessions` | Paginated personal visit history |
| POST | `/sessions` | Start/create session |
| GET | `/sessions/{id}` | Session detail, owner only |
| PATCH | `/sessions/{id}` | Update draft/self-reported fields |
| POST | `/sessions/{id}/complete` | Mark completed |
| POST | `/sessions/{id}/attachments` | Request upload or upload through API |
| GET | `/sessions/{id}/attachments/{attachmentId}` | Authorized media retrieval |
| DELETE | `/sessions/{id}/attachments/{attachmentId}` | Remove own attachment |
| GET | `/exports/training-history?from=...&to=...` | Generate personal PDF export |

For MVP, either server-proxied multipart uploads or short-lived direct object-storage upload URLs are acceptable. Choose the simplest secure implementation for the pilot, with strict type/size limits and server validation. Do **not** expose public bucket access or trust client-provided object keys.

## 8. Data integrity, privacy, and security

Treat these as requirements, not future polish.

**Evidence handling**
- Preserve original bytes in private storage, compute a server-side hash, and keep a server upload timestamp.
- An uploaded image's EXIF timestamp or location may be missing or user-controlled; never describe it as verified proof.
- Generate display thumbnails separately; avoid exposing unnecessary EXIF data in exports or previews.
- Validate signatures/content types, restrict size and count, and defend against malicious uploads.
- Example pilot limits: 10 MB per image, eight attachments per visit, configurable. Tune after observing real usage.

**Authentication and authorization**
- Use trusted OIDC/OAuth native flows with PKCE and secure platform token storage.
- Apply TLS in transit; encrypt data at rest using infrastructure/platform capabilities.
- Enforce ownership on every API request. Never use user IDs supplied by the client as authorization evidence.
- Rate-limit sensitive endpoints and create audit logs without leaking tokens or personal data.

**Privacy**
- Do not require gun serial numbers, permit numbers, exact home locations, or persistent background GPS.
- Request camera/photo/location permission only when needed, explaining why.
- Make location optional and allow manual entry.
- Do not grant a partner range access to all users or all visits merely because the range is in the directory.
- Provide account deletion and export. Define documented retention/deletion behavior for evidence and backups.
- Support App Store/Play Store privacy disclosures and a published privacy policy before release.

**Financial/product integrity**
- Build paywall/subscription integration after pilot validation; do not implement homemade credit-card handling.
- If mobile digital features are sold in-app, assess platform in-app purchase rules and applicable fees before launch.
- Users should retain access to previously collected personal records even if their paid plan lapses; decide a fair export/read-only policy before shipping billing.

## 9. Mobile screens and UX

1. **Welcome / Sign in:** Clear app purpose and privacy statement.
2. **Home:** Primary `Start Range Visit` action, most recent visit, total visits and rounds (self-reported label).
3. **New Visit:** Range, timestamp, round count, notes, `Add Target Photo`, `Add Receipt`, `Save Draft`, `Complete Visit`.
4. **Camera/Attachment Preview:** Native camera/photo picker, attachment type selector, upload progress.
5. **History:** Date-grouped list; tap for details.
6. **Visit Detail:** Editable user-reported data, evidence gallery, time fields, upload status, evidence/verification labels.
7. **Export:** Date range, document preview/share/save PDF.
8. **Settings:** Account, privacy, sync state, export/delete data.

Use a restrained, accessible UI. Check-in and evidence capture must be practical with one hand at a range counter. Always show whether a record is saved locally, synchronized, or awaiting upload.

## 10. Offline and synchronization rules

- Assign client-generated UUIDs to offline drafts to prevent duplicate records on retry.
- Persist draft metadata in SQLite; keep queued evidence in private app storage, protected by the device's normal app sandbox and appropriate platform security controls.
- Use an idempotency key when submitting queued visits and attachments.
- Never overwrite newer server-side changes silently; show a conflict or deterministic merge rule.
- A local draft is **not** server-backed evidence. Record the actual server upload time when it synchronizes.
- Avoid making offline media support block the first API vertical slice, but deliver it before pilot if the range has unreliable connectivity.

## 11. Reporting and disclaimers

The PDF training history should include:

- User-selected report period and generated timestamp.
- User-supplied profile name if provided, not a mandatory legal identity assertion.
- Summary of visits and self-reported rounds.
- Visit-by-visit entries: date/time/timezone, range, reported rounds, optional notes.
- Attachment category and filename, server upload date, and optionally compact thumbnails or an evidence appendix.
- Separate labels for `Self-reported`, `User-provided evidence`, and future `Attendance verified by range`.

**Required document footer:**

> This report summarizes user-entered records and attached materials. Unless separately indicated, visits, dates, and rounds fired have not been independently verified. RangePass is not a government certification or a guarantee of compliance with any licensing requirement.

Do not create misleading seals, official-looking California state credentials, or claims of legal acceptance.

## 12. Engineering delivery plan

### Phase 0 — Inspect and plan
- Inspect the existing repository (if any). Preserve existing conventions and code.
- Verify .NET SDK, MAUI workloads, Android tooling, and feasibility of iOS builds on macOS.
- Decide and document identity, database, and media-storage adapters.
- Create a short `README.md`, this document in `docs/`, and development setup instructions.

### Phase 1 — Working vertical slice
- Scaffold the solution/projects if they do not exist.
- Build database mappings, initial migration, application services, and a minimal API for ranges/sessions.
- Implement authentication or, only in a clearly isolated local development environment, a safe mock identity adapter for UI prototyping. **No mock identity in production.**
- Build MAUI Blazor screens for `New Visit`, `History`, and `Visit Detail`.
- Create, retrieve, edit, and complete a session end to end.
- Add unit tests for ownership, round-count validation, and session state changes.

### Phase 2 — Evidence workflow
- Integrate camera/photo picker; upload target and receipt images.
- Authorize file access, validate uploads, store originals privately, create previews, track upload state.
- Test malformed files, oversized files, unauthorized reads, and retries.

### Phase 3 — Pilot completeness
- Add PDF export, offline drafts/sync, user deletion/export, privacy notices, and meaningful operational logging.
- Run a pilot with one range, with actual users who opt in.
- Test onboarding, second-visit retention, storage costs, and willingness to pay.

### Phase 4 — Commercialization (only after validation)
- Add subscription entitlements and compliant platform purchase flows.
- Add range referral tracking and optional range-staff attendance verification.
- Add range web dashboard if enough partners need it.

## 13. Definition of done for the MVP

A pilot user can:

- [ ] Register and sign in on Android and iOS (or verify iOS is ready for Mac build and test, with limitations documented).
- [ ] Start a visit at a known or custom range.
- [ ] Record date/time, number of rounds, and optional notes.
- [ ] Take/select and securely upload at least one target photo and one receipt photo.
- [ ] View previous sessions and attachments after restarting the app.
- [ ] Distinguish a local draft from a server-saved visit.
- [ ] Export a PDF of their personal visit history.
- [ ] See accurate language distinguishing self-report from verification.
- [ ] Delete their account and personal evidence with documented retention limits.

The system also must:

- [ ] Prevent one user from accessing another user's sessions or media.
- [ ] Avoid exposing media through public object URLs.
- [ ] Build and run tests with documented commands.
- [ ] Be deployable using environment-based configuration and no embedded credentials.
- [ ] Offer usable error and retry states for offline or failed uploads.

## 14. Instructions to Codex — start here

**You are the senior .NET engineer implementing RangePass.** Read this entire handoff before making changes.

1. Inspect the working directory and existing repository. Do not overwrite unrelated work.
2. Identify the installed SDK/MAUI workloads and report blockers rather than inventing successful builds.
3. Use **.NET MAUI Blazor Hybrid** for the mobile client and ASP.NET Core Web API for the server. Use C# and EF Core. Prefer the existing project's supported versions and conventions.
4. Begin with **Phase 0 and Phase 1 only**. Do not attempt all phases in one pass.
5. Produce a genuinely working vertical slice: a user can create a range visit, record a date/time and rounds fired, and view the saved session. If identity setup is a blocker, isolate a development-only authentication stub, document the security limitation, and do not deploy it.
6. Write compilable code, tests, and migrations. Avoid pseudocode or placeholder methods advertised as completed functionality.
7. Keep business logic out of Razor components and HTTP controllers. Validate on the server.
8. Add setup and run instructions, including how to launch the API and Android client. Do not assert that iOS builds were tested unless actually run on compatible macOS hardware.
9. Run available build and test commands. Fix failures or identify exact environmental blockers.
10. End with: files changed, functionality working, tests/build results, known limitations, and the next task for Phase 2.

**Product priority:** Reliable check-in and evidence capture before any speculative California CCW compliance features, advanced analytics, or monetization work.
