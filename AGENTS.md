# AGENTS.md

Guidance for AI coding agents (Claude Code, Codex, Cursor, Copilot, Gemini, …) working in this repository. This is the single source of truth; `CLAUDE.md` only imports this file.

## Repository state

Project skeleton is in place (`backend/`, `frontend/`, CI); no business code yet. Commands (run from repo root):

```bash
dotnet tool restore                                    # once after clone: installs dotnet-ef (dotnet-tools.json)
docker compose up -d                                   # PostgreSQL 18 on localhost:5432 (db/user/pass: fbus)
dotnet ef migrations add AddSomething --project backend/FBus.Api --output-dir Infrastructure/Migrations   # after schema change; Dev auto-applies migrations on API start
dotnet run --project backend/FBus.Api                  # API http://localhost:5080, Swagger /swagger
dotnet test backend                                    # all tests (Testcontainers tests need Docker running)
dotnet test backend --filter "FullyQualifiedName~Bookings"   # a subset / single test
dotnet format backend                                  # fix formatting (CI runs --verify-no-changes)
cd frontend && npm install && npm run dev              # http://localhost:5173, /api proxied to :5080
npm run lint && npm run typecheck && npm run format:check && npm run build && npm run test:e2e   # same as CI (once: npx playwright install chromium)
npm run gen:api                                        # regenerate src/api/schema.d.ts (API must be running)
```

CI (`.github/workflows/ci.yml`) runs jobs `backend` and `frontend`; both must pass for auto-merge.

**Local Auth / Google Client ID setup:** copy `backend/FBus.Api/.env.example` → `backend/FBus.Api/.env` and set `Google:ClientId=<web-oauth-client-id>` (plus `Seed:AdminEmails`, `Seed:CoordinatorEmails`); copy `frontend/.env.example` → `frontend/.env` and set `VITE_GOOGLE_CLIENT_ID=<same-client-id>`. Do not use or commit a Google Client Secret. Development includes a default `Jwt:SigningKey` in `appsettings.Development.json` and enables `POST /api/v1/auth/dev-login` (disabled outside Development); Production requires `Jwt:SigningKey` (>= 32 chars).

**Finding files:** read `docs/TREE.md` (auto-generated tree of every tracked file) first to locate the file to change, instead of searching the repo. After adding, removing or renaming files: `git add -A && node scripts/tree.mjs`, then commit `docs/TREE.md` — CI fails if it is stale. Never edit `docs/TREE.md` by hand; on a merge conflict in it, just rerun the script.

Stack is decided: ASP.NET Core (.NET 10 LTS) Web API organized by feature folders, each split into Controller → Service → Repository (`docs/CONVENTIONS.md` §2) + EF Core + PostgreSQL 18, React + TypeScript + Vite + Tailwind CSS v4 + shadcn/ui (components in `src/shared/components/ui`; also feature folders: Page/Component → Hook → Service → `src/api/client`, `docs/CONVENTIONS.md` §3), xUnit + Testcontainers. Before writing code read:

- `docs/07-TECH-STACK.md` — stack, and the **mandatory** techniques for last-seat concurrency, the `BR-09` partial unique index, switch-trip, time handling (`TimeProvider`), background workers.
- `docs/CONVENTIONS.md` — repo layout, naming, error handling (`AppException` + `ErrorCodes`, only codes from `05-API-SPEC.md` §1.2), testing rules, git/PR rules.
- `docs/WORKFLOW.md` — issue → branch → Draft PR → Ready → auto-merge on green CI (no human review), and one-time GitHub setup.

Work items are GitHub issues created by `/fbus-plan`; branch as `feat/<issue#>-short-desc`, Conventional Commits, PR body `Closes #<n>` + related `BR-xx`. Open PRs as **Draft** until done — marking Ready auto-merges as soon as CI is green, so tests for every acceptance criterion and error code in the issue must be in the PR.

### Working on an issue ("làm issue #N") — keep context small

The spec files are large (~2,000 words each); read only what the issue needs:

1. `gh issue view N --comments` — acceptance criteria, `BR-xx`, endpoints, error codes, dependencies. A dependency still open ⇒ stop and tell the user.
2. Look up **only** the pieces the issue names: grep `BR-xx` in `docs/02-BUSINESS-RULES.md`, the endpoint in `docs/05-API-SPEC.md`, the table/enum in `docs/04-DATA-DICTIONARY.md` — read those sections, not whole files.
3. Layer rules: `docs/CONVENTIONS.md` §2 (backend) or §3 (frontend); concurrency/time/`BR-09` work also `docs/07-TECH-STACK.md` §2.
4. Locate files via `docs/TREE.md`; copy the pattern of the nearest existing feature.
5. `git checkout main && git pull && git checkout -b feat/N-short-desc`; write tests for every criterion and error code; run the CI commands above.
6. `git add -A && node scripts/tree.mjs`, commit, push, open a **Draft** PR whose body has `Closes #N` (only when the PR completes every acceptance criterion; partial or docs-only ⇒ `Related #N`). Pushing commits alone never changes the issue — the PR body keyword is what links and later closes it. Tell the user it is ready to be marked Ready — do not mark it yourself unless asked.

Project skills (for the team lead) live in `.agents/skills/<name>/SKILL.md` — agents without skill support can read and follow those files directly (`.claude/skills/` only holds stubs pointing there). `/fbus-plan <phase>` (split a phase into issues and assign, after approval) and `/fbus-status` (progress report; also syncs Status on GitHub Project https://github.com/users/BangSonChau/projects/6 — IDs in `docs/WORKFLOW.md` §3). Team roster: `docs/TEAM.md`.

## What FBus_J7 is

A seat-booking system for FPT University (HCMC) shuttle buses: fixed point-to-point routes between campus (`FPTU_HCM`) and pickup stops (`VINHOMES`, `KTX_DHQG`, `DH_GTVT`), no mid-route stops, no payment. Specs are written in **Vietnamese**; identifiers, enums, and error codes are English.

Three roles: `STUDENT` (search/book/waitlist/switch/cancel), `COORDINATOR` (roster, attendance at the stop, complete trip), `ADMIN` (stops, open/edit/cancel trips, view violations, unban).

## Spec documents (`docs/`) — read in this order, they cross-reference by ID

| File | Contents | IDs used |
|---|---|---|
| `01-TOPIC.md` | Problem, goals, scope, end-to-end flow | — |
| `02-BUSINESS-RULES.md` | All rules, grouped | `BR-01`…`BR-27` |
| `03-USER-STORIES-AND-USE-CASES.md` | Stories + RBAC matrix + detailed use cases | `US-01`…`US-15`, `UC-01`…`UC-05` |
| `04-DATA-DICTIONARY.md` | Tables (`users`, `stops`, `trips`, `bookings`, `no_show_violations`, `notifications`) and state machines (`TripStatus`, `BookingStatus`, `NotificationType`) | — |
| `05-API-SPEC.md` | REST contract, base `/api/v1`, standard `{success,data,message}` / `{success:false,error:{code,message,details}}` envelope, business error-code table | error codes |
| `06-PLAN.md` | 3-phase delivery plan, traceability matrix (feature → US → BR → endpoint), background jobs, system-wide DoD | — |
| `08-MAIN-FEATURES.md` | Main features catalog grouped by actor (`STUDENT`, `COORDINATOR`, `ADMIN`, `SYSTEM`), mapped to US/BR/API/Phase | `F-01`…`F-19` |
| `07-TECH-STACK.md`, `CONVENTIONS.md`, `WORKFLOW.md`, `TEAM.md` | How the team builds it (see above) | — |

When implementing or changing behavior, trace it through the matrix in `06-PLAN.md` §2 and keep code, error codes, and BR references consistent with the docs. If a change contradicts a spec, update the spec in the same change or flag it.

## Core invariants (the hard parts)

These are the cross-cutting rules most likely to be broken; they span multiple docs:

- **Last-seat concurrency (`BR-07`)**: concurrent bookings on the last seat must yield exactly one `CONFIRMED`; the rest become `WAITLISTED` (ordered by `queueSeq`) or `409 TRIP_FULL`. Requires a transaction/lock, not a read-then-write.
- **One active ticket per `(service_date, slot_key, direction)` (`BR-09`)** → `409 SLOT_CONFLICT`. Switch-trip (`BR-10`/`BR-11`) must be atomic: if the target is full (`409 TARGET_TRIP_FULL`) the original ticket is kept.
- **Time windows relative to departure `T`**: students can only book up to 30 days (1 month) in advance (`BR-06`); trip roster locks at `T-12h` (`OPEN` → `LOCKED`), closing booking, switch-trip, and disabling cancellation (`422`); cancelling a `CONFIRMED` ticket before `T-12h` auto-promotes the first eligible `WAITLISTED` student straight to `CONFIRMED` with a `WAITLIST_PROMOTED` notification reminding them to cancel before `T-12h` if plans change.
- **Counts**: `available_seats >= 0` and `boarded_count <= confirmed_count <= capacity` at all times.
- **No-show penalty (`BR-20`–`BR-22`)**: 3 violations in 30 days → 7-day booking ban (`403 BOOKING_BANNED`); only `ADMIN` can unban.

Two background jobs are required (`06-PLAN.md` §3): `TripLockWorker` (1m, locks trips at `T-12h` and expires remaining `WAITLISTED`), `PickupReminderWorker` (5m, `T-45m` reminder, idempotent via `reminder_sent_at`).

## `open-sdlc-skills/`

A vendored copy of FootprintAI's open-sdlc-skills (Apache 2.0): role-based Claude Code skills (product, architect, engineer, QA, reviewer, release, …) as markdown files, with shared conventions in `_shared/` (labels, verification, estimates, changelog fragments). It is reference/tooling, not part of the FBus application — don't edit it as part of feature work. The team chose **not** to adopt its full process (no Containarium, no merge steward, no release verification); `/fbus-plan` and `/fbus-status` replace it. See its `README.md` for install steps and how the roles chain.
