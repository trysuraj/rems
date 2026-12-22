# Real Estate Management System (REMS)

A working, modular real-estate platform built with **ASP.NET Core Web API (.NET 10)** and a
standalone **Blazor WebAssembly** client. The product name, theme, roles, permissions and
per-user module access are configuration, not code.

The repository currently implements the full suite of eighteen business modules — **Properties**,
**CRM**, **Customers**, **Sales / Revenue Operations**, **Accounting**, **Procurement**,
**Inventory**, **Investment**, **Budgeting**, **Assets**, **People / HR**, **Documents**,
**Messaging**, **Marketing**, **Workspace**, **Help Desk**, **Reports** and **Settings** — plus
the **Administration** core (users, roles, permissions, branding, audit).

The full business requirements document is in [`docs/BRD.md`](docs/BRD.md).

---

## 1. Quick start

### Prerequisites

- .NET SDK 10.0 (the solution targets `net10.0`)
- SQL Server LocalDB (`MSSQLLocalDB`) for local development
- A browser

### Run the API

```powershell
cd src/Rems.Api
dotnet run --launch-profile http
```

- API: <http://localhost:5221>
- OpenAPI / Scalar: <http://localhost:5221/scalar/v1>
- Health: <http://localhost:5221/health>

On first start the API applies EF Core migrations and seeds the module catalogue, permissions,
roles, branding, demo users and demo estate, CRM, customer, sales, accounting, procurement,
inventory, investment, budgeting, asset, people, document, messaging, marketing, workspace,
help desk, reports and settings data. The seeder is idempotent and removes obsolete permission
codes it previously seeded.

### Run the client

```powershell
cd src/Rems.Web
dotnet run --launch-profile http
```

- Client: <http://localhost:5183>

The client reads `wwwroot/appsettings.json`:

```json
{ "ApiBaseUrl": "http://localhost:5221" }
```

### Demo accounts

Demo accounts use the password **`Admin#12345`** unless the table states otherwise.

| Account | Role | Modules |
|---|---|---|
| `admin@rems.local` | System Administrator | all |
| `sales@rems.local` | Sales Representative | `properties`, `crm`, `sales` (Customers explicitly denied) |
| `estate@rems.local` | Estate Manager | `properties`, `workspace` |
| `auditor@rems.local` | Auditor | `core` (read-only) |
| `fund@rems.local` | Fund Manager | `investment` |
| `budget@rems.local` | Budget Manager | `budgeting` |
| `assets@rems.local` | Asset Manager | `assets` |
| `hr@rems.local` | HR Manager | `hr` |
| `documents@rems.local` | Document Controller | `documents` |
| `messaging@rems.local` | Messaging Officer | `messaging` |
| `marketing@rems.local` | Marketing Officer | `marketing` |
| `workspace@rems.local` | Workspace Manager | `workspace` |
| `helpdesk@rems.local` | Help Desk Manager | `helpdesk` |
| `reports@rems.local` | Reports Analyst | `reports` |
| `settings@rems.local` | Settings Administrator | `settings` |
| `care@rems.local` | Sales Representative (module-scoped) | `customers` only — password **`Care#12345`** |

Sign in as `sales@rems.local` to see the revenue desk: Properties, CRM and Sales appear, while
Customers is denied and `/api/v1/core/users` returns **403**. Sign in as `admin@rems.local` to
manage access, branding and the audit trail.

`care@rems.local` demonstrates the explicit allow-list: although its role carries a broader
bundle, the user has one direct module grant (`customers`), so Properties and CRM disappear from
navigation and their APIs return **403**. It can read and update customers and log interactions,
but the API returns masked identification/BVN values and rejects KYC verification unless
`customers.sensitive.read` or `customers.kyc.verify` is granted directly.

`fund@rems.local` is the fund desk: only Investment appears in navigation, and CRM, Inventory and
the other module APIs return **403**.

`budget@rems.local` is the planning desk: only Budgeting appears in navigation, so the budget
manager can prepare plans and monitor variance without access to the ledger or operations.

`assets@rems.local` is the facilities desk: only Assets appears in navigation, so the asset
manager can run the register and maintenance schedule while ledger and sales APIs return **403**.

`hr@rems.local` is the people desk: only People / HR appears in navigation, so the HR manager can
maintain employee records, decide leave, review timesheets and prepare monthly payroll while
ledger, procurement and sales APIs return **403**.

`documents@rems.local` is the document control desk: only Documents appears in navigation, so the
document controller can register documents, upload versions, run review decisions, archive records
and download files while ledger, HR and other module APIs return **403**.

`messaging@rems.local` is the communications desk: only Messaging appears in navigation, so the
messaging officer can maintain templates, compose outbox messages and record delivery outcomes
while documents, HR and other module APIs return **403**.

`marketing@rems.local` is the marketing desk: only Marketing appears in navigation, so the
marketing officer can manage audiences, plan and run campaigns, capture results and monitor
attribution while messaging, documents and other module APIs return **403**. The marketing home
dashboard is role-rich: four stat cards in one row, channel, spend and audience charts, recent
and top campaigns, latest activity and the app module list.

`workspace@rems.local` is the delivery desk: only Workspace appears in navigation, so the
workspace manager can run projects, tasks, snags and site diaries and watch the workspace
dashboard while marketing, messaging and other module APIs return **403**. Its home dashboard is
also role-rich, and `estate@rems.local` sees the same Workspace tools alongside Properties.

`helpdesk@rems.local` (Neema Kessy, Help Desk Manager) is the service desk: only Help Desk appears
in navigation, so the manager can log and run tickets through their lifecycle, maintain the
knowledge base and record customer satisfaction while marketing, messaging and other module APIs
return **403**.

`reports@rems.local` (Rehama Mwangi, Reports Analyst) is the reporting desk: only Reports appears
in navigation, so the analyst can maintain the KPI library, preview and export saved views,
schedule exports and inspect run history while help desk, workspace and other module APIs return
**403**.

`settings@rems.local` (Neema Mrema, Settings Administrator) is the configuration desk: only
Settings appears in navigation, so the administrator can maintain lookup sets and options, number
sequences, custom field definitions and locale settings while reports, CRM and help desk APIs
return **403**. The home dashboard priority is Marketing, then Workspace, then Help Desk, then
Reports, then Settings; everyone else keeps the generic platform dashboard.

The seeder also creates six demo customers (individuals and a company), KYC documents,
interactions, a linked reservation and a converted CRM lead so the 360° view has real data. It
also seeds five marketing audiences and ten campaigns across completed, active, scheduled, draft
and cancelled states, six workspace projects, fourteen tasks, twelve snags and eight site diaries
across active, planned, on-hold, completed and cancelled work, twelve support tickets, eight
knowledge articles and four customer satisfaction responses for the help desk, ten KPIs, six
saved views, four schedules and nine captured runs for reports, and eight lookup sets, eight
number sequences, eight custom fields and six locales for settings.

---

## 2. Solution layout

```
rems/
├─ Rems.sln
├─ Directory.Build.props          # net10.0, nullable, warnings as errors off, implicit usings
├─ Directory.Packages.props       # central package versions (no monetised packages)
├─ src/
│  ├─ Rems.SharedKernel/          # Entity, AggregateRoot, Result, PagedResult, messaging contracts,
│  │                              # domain events, ICurrentUser, IClock, exceptions
│  ├─ Rems.Core/                  # module & permission catalogues, identity/access entities,
│  │                              # AppProfile, AuditEntry, OutboxMessage, dispatcher + pipeline,
│  │                              # auth/me/users/roles/settings/audit/dashboard features
│  ├─ Rems.Infrastructure/        # RemsDbContext, configurations, migrations, audit interceptor,
│  │                              # access service, JWT tokens, Dapper connection factory, seeder,
│  │                              # reservation expiry worker
│  ├─ Rems.Modules.Properties/    # developments, phases, blocks, plots, reservations
│  ├─ Rems.Modules.Crm/           # leads, activities, opportunities
│  ├─ Rems.Modules.Customers/     # customer master, KYC documents, interactions, 360 view
│  ├─ Rems.Modules.Sales/         # quotes, contracts, payment plans, targets, discounts
│  ├─ Rems.Modules.Accounting/    # chart of accounts, journals, invoices, receipts, trial balance
│  ├─ Rems.Modules.Procurement/   # vendors, purchase orders, goods receipts, spend reports
│  ├─ Rems.Modules.Inventory/     # stores, stock items, movements, transfers, counts
│  ├─ Rems.Modules.Investment/    # investors, vehicles, commitments, capital calls, distributions
│  ├─ Rems.Modules.Budgeting/     # budgets by GL account, approvals, actuals and variance
│  ├─ Rems.Modules.Assets/        # fixed-asset register, depreciation, maintenance and disposal
│  ├─ Rems.Modules.Hr/            # departments, employees, leave, timesheets, payroll preparation
│  ├─ Rems.Modules.Documents/     # document library, file versions, review workflow, retention watch
│  ├─ Rems.Modules.Messaging/     # message templates, outbox composition, delivery tracking, dashboard
│  ├─ Rems.Modules.Marketing/     # audiences, campaigns, lifecycle workflow, attribution, dashboard
│  ├─ Rems.Modules.Workspace/     # projects, tasks, snags, site diaries, lifecycle workflow, dashboard
│  ├─ Rems.Modules.HelpDesk/      # tickets, SLA tracking, knowledge base, CSAT, help desk dashboard
│  ├─ Rems.Modules.Reports/       # KPI library, saved views, datasets, scheduled exports, run history, dashboard
│  ├─ Rems.Modules.Settings/      # lookup sets, number sequences, custom fields, locales, settings dashboard
│  ├─ Rems.Api/                   # minimal API host, JWT, CORS, OpenAPI/Scalar, exception mapping
│  └─ Rems.Web/                   # Blazor WASM UI, design system, pages, API client
└─ tests/
   ├─ Rems.UnitTests/             # domain invariants and catalogue consistency
   └─ Rems.ArchitectureTests/     # dependency direction, no repositories, handler boundaries
```

### Dependency direction

```
SharedKernel  ←  Core  ←  Modules (Properties, CRM, Customers, Sales, Accounting, Procurement, Inventory, Investment, Budgeting, Assets, HR, Documents, Messaging, Marketing, Workspace, Help Desk, Reports, Settings)
                     ↑
                Infrastructure
                     ↑
                    Api  ←  Web (HTTP only)
```

Modules depend on `IApplicationDbContext` and `IClock` from Core — never on the concrete
`RemsDbContext`, Infrastructure, the API, or each other. There is **no repository layer**:
handlers query and persist through `IApplicationDbContext`; Dapper is available for read models.

---

## 3. Architecture

### Vertical slices + in-house dispatcher

Each feature is a folder with its command/query record, validator, handler and DTOs. The
dispatcher (`ISender`) resolves handlers from DI and runs a pipeline:

1. **Logging** — request name and timing
2. **Authorization** — `ISecuredRequest` module + permission gates
3. **Validation** — FluentValidation
4. **Performance** — slow-request warning

No MediatR, AutoMapper, MassTransit, Hangfire or other monetised dependency is used. Mapping is
manual and explicit.

### Data access

- EF Core for writes and transactional reads
- One `RemsDbContext` in phase 1, with entities isolated by schema:
  `core`, `audit`, `prop`, `crm`, `crx`, `sor`, `acc`, `prc`, `inv`, `ivs`, `bud`
- Soft delete, `RowVersion` concurrency tokens, `CreatedAt/By`, `ModifiedAt/By`
- `AuditSaveChangesInterceptor` writes an immutable audit row for every change, including a
  SHA-256 hash chain (`PrevHash` → `RowHash`)
- Domain events are collected into an outbox table for future asynchronous processing
- `ReservationExpiryWorker` expires holds and releases plots

### Validation layers

1. **UI** — required fields and friendly messages before calling the API
2. **Application** — FluentValidation on every command/query
3. **Domain** — aggregate methods enforce invariants (for example, a plot cannot be sold
   unless it is reserved)

Errors are returned as RFC 7807 problem details; domain error codes are preserved.

### Authentication and access

- JWT bearer tokens (HS256) with configurable issuer, audience, key and expiry
- Password hashing with `PasswordHasher<AppUser>`
- Access is computed from role bundles + direct user permissions + direct module grants;
  explicit **deny wins**
- A per-user module assignment is an **allow-list**: selecting only Customers for a Sales
  Representative hides Properties and CRM from that user, and their APIs return **403**
- `RequireExplicitModuleAssignment` (default `true`) means a user sees nothing until granted
- Every module endpoint carries `.RequireModule("…")` and `.RequirePermission("…")`
- The client hides unassigned modules from navigation and the dashboard module list

### Configuration, not code

`AppProfile` stores the product name (default **Real Estate Management System**), short name,
tagline, primary/accent colours, support email, locale, time zone, fiscal-year start and the
module-assignment policy. The client applies the colours at runtime through CSS variables.

---

## 4. What is implemented

### Administration (`core`, `/admin`)

- Login, current user, navigation, branding
- Users: list/search/paginate, create, manage roles, direct permissions and module grants
- Roles: catalogue, permissions per role, create role
- Permissions and modules catalogues
- Branding & settings editor
- Audit trail with filters, pagination and hash-chain verification
- Dashboard metrics and charts

### Properties (`/properties`)

- Developments (code, location, status, map coordinates)
- Plot inventory (type, area, price, status, facing, GeoJSON geometry, centroid)
- Reservations with deposits, hold windows, extensions and expiry
- Status history on every plot transition
- Create development, create plot, reserve plot, cancel reservation

### CRM (`/crm`)

- Leads with source, score, budget, interest and marketing consent
- Stage changes with lost reasons
- Activities (call, email, meeting, site visit, task, note) with due dates
- Lead history expansion and conversion to customer
- Pipeline summary

### Customers (`/customers`, schema `crx`)

- Customer master for individuals and companies: contacts, address, nationality,
  occupation/employer, preferred channel and language, tags and notes
- Lifecycle status (`Prospect`, `Onboarding`, `Active`, `Suspended`, `Closed`, `Blacklisted`)
  with a reason on every change, plus risk rating, credit limit and currency
- KYC documents (national ID, passport, driving licence, voter ID, business licence, TIN,
  proof of address, bank statement, other) with issue/expiry dates, verification and rejection
- Interaction log across call, email, meeting, SMS, WhatsApp, portal and walk-in channels,
  with direction, outcome, duration and follow-up date
- 360° customer view: profile, KYC, interactions, linked CRM leads and property reservations
  (Dapper read model spanning `crm.Leads` and `prop.Reservations`)
- Idempotent CRM lead → customer conversion through the `ICustomerProvisioner` core contract,
  so CRM never references the Customers assembly
- Customer numbers are generated as `CUS-######`; the list supports search, type/status/KYC/risk
  filters and pagination
- Identification number and BVN are encrypted at rest with AES-256-GCM and masked in API
  responses unless the caller has `customers.sensitive.read`; `TaxId` is masked in audit
  payloads but not encrypted

### Sales / Revenue Operations (`/sales`, schema `sor`)

- Dashboard with contracted value, collected, outstanding, average contract, overdue exposure,
  bookings by month, contracts by status, target attainment, rep leaderboard and top developments
- Quotes with priced lines (plot, unit, service, fee, discount), validity, tax, terms, rep and a
  `Draft → Sent → Accepted → Converted` lifecycle; accepted quotes convert to draft contracts
- Contracts for plot sale, unit sale, off-plan, resale and lease-to-own, with lines, deposit,
  discount, tax and special conditions; `Draft → PendingApproval → Active → Suspended →
  Completed/Cancelled`
- One live contract per plot, enforced in the handler and supported by a filtered unique index;
  activation marks the plot sold and cancellation returns it to market through
  `ISalesInventoryCoordinator`
- Payment plans with deposit, 1–240 instalments, monthly/quarterly/bi-annual/annual frequency,
  escalation, grace period, live preview and a deterministic schedule whose final instalment
  absorbs rounding
- Instalment payments with amount, reference, method and recorder; balance and status are derived
  (`Pending`, `Due`, `PartPaid`, `Paid`, `Overdue`, `Waived`, `Cancelled`), and a payment can never
  exceed the outstanding balance
- Deposit recording with short-payment and duplicate-payment protection
- Sales targets by period and scope (`Rep`, `Team`, `Branch`, `Development`) with attainment
- Discount requests (percentage or amount) with a mandatory reason, approval/rejection and a full
  decision trail
- Cross-module lookups for customers, developments, plots and users via Dapper, so Sales never
  references another module's assembly
- Tabbed UI: Overview, Quotes, Contracts, Targets and Approvals, with create/detail modals,
  quote conversion, contract transitions, payment-plan preview, deposit/payment capture and
  discount decisions

### Accounting (`/accounting`, schema `acc`)

- Chart of accounts with type, parent, postable/header and active flags; codes are stable and
  balances are derived from posted journal lines
- Double-entry journals with a draft → posted lifecycle, debit/credit balance enforcement,
  manual and system sources, reversal-safe numbering and trial balance reporting
- Sales invoices with priced lines, tax, payment terms and a stored `Draft`/`Issued`/`Void`
  lifecycle; display status (`Paid`, `PartPaid`, `Overdue`, `Issued`) is derived from amounts
  and dates
- Issuing an invoice posts receivables, revenue and VAT automatically; voiding reverses the
  posting and is blocked once money has been collected
- Receipts against outstanding balances, with method, reference and notes; each receipt posts
  cash or bank against receivables and reduces the invoice balance
- Dashboard with receivables, overdue exposure, cash collected this month, invoiced this month,
  revenue by month and receivables aging, each chart toggling between bar and line
- Tabbed UI: Overview, Invoices, Receipts, Journals, Chart of accounts and Trial balance, with
  create/detail modals, receipt capture, voiding, posting and account maintenance

### Procurement (`/procurement`, schema `prc`)

- Vendor master with number (`VEN-0001`), category (contractor, materials, professional,
  logistics, utilities, other) and status (`Active`, `OnHold`, `Inactive`), plus contacts,
  tax ID and address; vendors with open orders are protected from deactivation
- Purchase orders (`PO-{year}-0001`) with priced lines (works, materials, services, equipment,
  fees, other), tax, expected date and a stored `Draft`/`Issued`/`Cancelled` lifecycle; issuing
  stamps the order and freezes the draft
- Display status derived from lifecycle and receipts: `Draft`, `Issued`, `PartiallyReceived`,
  `Received`, `Overdue`, `Cancelled`
- Goods receipts (`GRN-{year}-0001`) that receive against order lines, never exceed the ordered
  quantity and roll the parent order into partially or fully received
- Dashboard with committed spend, received value, spend this month, open orders, pending
  deliveries and active vendors, plus spend-by-month and spend-by-category charts (each toggling
  between bar and line), top vendors and recent orders
- Tabbed UI: Overview, Vendors, Purchase orders and Goods receipts, with create/edit/detail
  modals, issuing, cancellation with a reason and receipt posting
- Cross-module lookups are self-contained; Procurement never references another module assembly

### Inventory (`/inventory`, schema `inv`)

- Store master (`STR-0001`) with kind (`Main`, `Site`, `Transit`, `Other`) and status
  (`Active`, `Inactive`), location and notes; inactive stores can still be inspected but cannot
  receive new stock activity through the UI
- Item master (`ITM-0001`) with category (`Materials`, `Equipment`, `Consumables`, `Tools`,
  `Other`), unit (`Each`, `Bag`, `Tonne`, `Kilogram`, `Litre`, `Metre`, `Box`, `Roll`), reorder
  level, unit cost, status and notes; on-hand quantity and stock value are derived per item and
  per store, with a low-stock flag at or below the reorder level
- Stock movement ledger (`MOV-YYYY-0001`) with receipt, issue, transfer-in, transfer-out and
  adjustment types; quantities are signed so receipts and transfers-in add stock while issues and
  transfers-out reduce it, and issues that would overdraw a store are rejected
- Stock transfers (`TRF-YYYY-0001`) between two different stores with multiple lines and a
  `Draft` → `Completed`/`Cancelled` lifecycle; completing a transfer posts a paired outbound and
  inbound movement for every line and validates availability first
- Stock counts (`CNT-YYYY-0001`) that snapshot system quantities when created, capture counted
  quantities, and post one adjustment movement per non-zero variance on completion; `Draft` →
  `Completed`/`Cancelled`
- Dashboard with stock value, low-stock count, movements this month and active stores, plus stock
  value by category and movements by month (each chart toggling between bar and line), a
  low-stock list and recent movements
- Tabbed UI: Overview, Items, Stores, Movements, Transfers and Counts, with search and filters,
  create/edit/detail modals, movement posting, transfer completion/cancellation and count
  completion/cancellation

### Investment (`/investment`, schema `ivs`)

- Investor master (`IVR-0001`) with type (`Individual`, `Corporate`, `Institutional`, `Trust`),
  status (`Active`, `Inactive`), contact details, country and notes; committed capital and the
  commitment count are derived per investor
- Investment vehicles (`IVS-YYYY-0001`) with asset class, target amount, currency, open/close
  dates and a `Draft → Open → Closed → Completed` lifecycle plus cancellation; committed capital,
  remaining target, capital called and distributed are derived
- Commitments (`CMT-YYYY-0001`) that can only be recorded against an `Open` vehicle, can never
  exceed the remaining target, and move through `Active → Withdrawn/Completed`; withdrawal is
  blocked once a commitment has been called
- Capital calls (`CAL-YYYY-0001`) with a due date, purpose, pro-rata allocations against every
  active commitment (the final line absorbs rounding), and a `Draft → Issued → Settled`
  lifecycle with cancellation allowed before settlement
- Distributions (`DST-YYYY-0001`) of type income, capital or exit, allocated pro-rata by
  commitment, for `Open` or `Closed` vehicles, with a `Draft → Approved → Paid` lifecycle and
  cancellation allowed before payment
- Dashboard with committed capital, capital called, distributions paid and active investors, plus
  committed capital by vehicle and capital calls by month (each chart toggling between bar and
  line), recent calls and recent distributions
- Tabbed UI: Overview, Investors, Investments, Commitments, Capital calls and Distributions, with
  search and filters, create/edit/detail modals, commitment withdrawal and call/distribution
  lifecycle actions
- Permissions are split per sub-area: `investment.investors.*`, `investment.investments.*`,
  `investment.commitments.*`, `investment.calls.*`, `investment.distributions.*`,
  `investment.reports.read` and `investment.dashboard.read`

### Budgeting (`/budgeting`, schema `bud`)

- Fiscal-year budgets (`BUD-YYYY-0001`) with a scope (`Company`, `Development`, `Department`,
  `Project`), scope name, currency, notes and a `Draft → Approved → Active → Closed` lifecycle;
  cancellation is allowed from Draft, Approved and Active
- Budget lines link one general-ledger account to a planned amount and a type (`Revenue`,
  `Expense`, `Capital`); the account is unique per budget, amounts must be positive, and lines can
  only be added, edited or removed while the budget is Draft
- Approval requires at least one line; actuals are read from posted Accounting journals through
  Dapper (revenue is credit less debit, spend is debit less credit), so Budgeting never references
  the Accounting assembly
- Variance compares actual with plan: revenue is favourable at or above plan, expense and capital
  are favourable at or below plan; the dashboard lists the largest unfavourable active lines
- Dashboard with planned revenue, planned spend, actual spend and net variance, plus planned
  amount by type and actual spend by month (each chart toggling between bar and line), recent
  budgets and lines needing attention
- Tabbed UI: Overview, Budgets and Variance, with search and year/status/scope filters, budget
  create/edit, line add/edit/remove, account lookup and approve/activate/close/cancel actions
- Permissions are split per sub-area: `budgeting.budgets.*` (read, create, update, approve,
  activate, close, cancel), `budgeting.reports.read` and `budgeting.dashboard.read`

### Assets (`/assets`, schema `ast`)

- Fixed-asset register (`AST-YYYY-0001`) with category (`Land`, `Buildings`, `Plant`, `Vehicles`,
  `Equipment`, `Furniture`, `ItEquipment`, `Other`), location, custodian, serial number, purchase
  date, cost, currency, useful life, salvage value and an `In service → Under maintenance →
  Disposed` state
- Straight-line depreciation is derived, not stored: the monthly charge is the depreciable base
  spread across the useful life, accumulated depreciation is capped at that base, and disposal
  writes off the remaining book value so a disposed asset reports zero net book value
- Maintenance jobs of type preventive, corrective or inspection with a `Scheduled → In progress →
  Completed` lifecycle and cancellation from either open state; starting a job moves the asset to
  `Under maintenance` and completing or cancelling the last open job returns it to `In service`
- Disposal records proceeds and a reason, is blocked while maintenance is open, and leaves the
  asset on the register with its historic cost
- Dashboard with total cost, net book value, accumulated depreciation and open maintenance, plus
  cost by category and maintenance spend by month (each chart toggling between bar and line),
  recent additions and upcoming maintenance
- Tabbed UI: Overview, Register and Maintenance, with search and category/status filters, asset
  create/edit, maintenance schedule/edit/start/complete/cancel and a disposal dialog
- Permissions are split per sub-area: `assets.assets.*` (read, create, update, dispose),
  `assets.maintenance.*` (read, create, update, start, complete, cancel) and
  `assets.dashboard.read`

### People / HR (`/people`, schema `hr`)

- Departments (`FIN`, `OPS`, …) and employee records (`EMP-####`) with job title, department,
  employment type (`Permanent`, `Contract`, `PartTime`, `Intern`, `Consultant`), hire date, base
  salary, housing and transport allowances, currency, annual leave entitlement and notes
- Employee lifecycle `Active ⇄ Suspended → Exited`; an exited employee keeps their history but
  can no longer be edited, receive leave or log timesheets
- Leave requests in Monday-to-Friday working days with an `Annual`, `Sick`, `Maternity`,
  `Paternity`, `Unpaid`, `Compassionate` or `Study` type and a `Pending → Approved / Rejected /
  Cancelled` lifecycle; approval or rejection records the decision time and note, and the audit
  trail records who decided
- Timesheets per period with regular and overtime hours and a `Draft → Submitted → Approved /
  Rejected` lifecycle; only a draft can be edited and only a submitted sheet can be decided
- Monthly payroll is derived, not stored: gross is base salary plus allowances, the unpaid
  deduction is gross ÷ working days in the month × unpaid working days in the month, and net
  payable is gross less that deduction
- Dashboard with headcount, monthly payroll, employees on leave today and open timesheets, plus
  headcount by department and leave days by month (each chart toggling between bar, line and, for
  the mix chart, donut), recent leave and timesheets awaiting review
- Tabbed UI: Overview, Employees, Leave, Timesheets and Payroll, with search, department/status/
  month filters, employee create/edit, a 360° employee detail, leave request and decision dialogs,
  timesheet log/submit/decide actions and a payroll month view
- Permissions are split per sub-area: `hr.employees.*` (read, create, update, suspend, resume,
  exit), `hr.departments.*` (read, create, update), `hr.leave.*` (read, create, approve, cancel),
  `hr.timesheets.*` (read, create, update, submit, approve), `hr.payroll.read` and
  `hr.dashboard.read`

### Documents (`/documents`, schema `documents`)

- Controlled document library (`DOC-YYYY-####`) with title, category (`Contract`, `Policy`,
  `Drawing`, `Permit`, `Report`, `Correspondence`, `Template`, `Other`), description, owner,
  linked-to reference, classification (`Internal`, `Restricted`, `Confidential`), retention
  review date, tags and notes
- File revisions are child `DocumentVersion` records: every upload stores the real file bytes in
  the database (`varbinary(max)`, 2 MB maximum), together with file name, content type, size, a
  SHA-256 checksum, notes, uploader and timestamp; uploads use multipart form data, downloads
  stream the stored bytes back as an attachment
- Lifecycle `Draft → InReview → Approved → Archived`; rejection requires a note and returns the
  document to Draft, editing is draft-only, submission requires at least one uploaded version,
  archiving is only allowed from Approved, and a new version on an approved or in-review document
  returns it to Draft while archived documents reject new versions
- Dashboard with total documents, in review, approved and retention due (within 90 days), a
  donut/bar/line split by category, versions uploaded by month as a bar/line chart, recent
  documents and a retention watch list
- Tabbed UI: Overview, Library and Archive, with search and category/status/classification
  filters, create/edit, a detail modal with the version history, file upload and download,
  submit/approve/reject/archive actions
- Permissions are split per sub-area: `documents.documents.*` (read, create, update, submit,
  approve, reject, archive, download), `documents.versions.*` (read, create) and
  `documents.dashboard.read`

### Messaging (`/messaging`, schema `messaging`)

- Reusable message templates (`Code` uppercase letters/digits/`-`/`_`, unique, at most 40
  characters) with name, channel (`Email`, `Sms`, `WhatsApp`), subject (required for email),
  body, description and an active flag; duplicate codes are rejected and inactive templates cannot
  be used to compose
- Placeholder rendering for `{{name}}`, `{{recipient}}` and `{{reference}}` (case-insensitive)
  against the recipient name and related-to reference when a message is saved from a template
- Outbox messages (`MSG-YYYY-####`) with recipient name and address (email format, or a phone
  number of 7–15 digits with optional `+`, spaces, dashes and parentheses for SMS and WhatsApp),
  optional template, related-to reference, scheduled date and channel
- Delivery lifecycle `Queued → Sent / Failed`, with failed messages retried back to `Queued` and
  queued or failed messages cancelled; only queued messages can be edited, and every transition
  appends an immutable `MessageDeliveryEvent` to the message history
- Selecting a template on the compose form fills subject and body with placeholders rendered;
  leaving subject or body blank falls back to the template content at save time
- Dashboard with total messages, queued, failed and templates (plus active count), a
  donut/bar/line split by channel, messages by month as a bar/line chart, recent messages and an
  open queue listing failed then queued messages by scheduled date
- Tabbed UI: Overview, Templates and Outbox, with single-line search and channel/status filters,
  template create/edit/detail/activate, message compose/edit/detail, inline failure and
  cancellation reasons and the delivery history table
- Permissions are split per sub-area: `messaging.templates.*` (read, create, update, activate),
  `messaging.messages.*` (read, create, update, send, fail, retry, cancel) and
  `messaging.dashboard.read`

### Marketing (`/marketing`, schema `marketing`)

- Audiences (`AUD-####`) with segment (`Customers`, `Leads`, `Investors`, `Owners`, `Mixed`),
  description (at most 400 characters), estimated size and an active flag; new audiences are
  active, and inactive audiences cannot be attached to campaigns
- Campaigns (`CMP-YYYY-####`) with name, channel (`Email`, `Sms`, `WhatsApp`, `Social`, `Event`,
  `Referral`), objective (`Awareness`, `LeadGeneration`, `Nurture`, `Retention`, `Launch`),
  optional linked active audience, owner, start and end dates (end on or after start), budget,
  description and notes; duplicate codes/numbers are rejected and numbers are never reused
- Lifecycle `Draft → Scheduled → Active → Completed`, with cancellation from draft, scheduled or
  active; scheduling is draft-only, starting is allowed from draft or scheduled, completing
  requires active, and completed or cancelled campaigns are terminal. Schedule, start, complete
  and cancel timestamps are recorded; cancellation accepts an optional reason of at most 300
  characters (blank defaults to "Cancelled by user."). Only draft or scheduled campaigns can be
  edited
- Results capture on active or completed campaigns only: leads generated, conversions (at most
  leads), attributed revenue and actual spend; campaigns start with zero spend, leads, conversions
  and revenue
- Dashboard with total, active and completed campaigns, total and active audiences, total budget,
  total spend, leads, conversions and attributed revenue, a donut/bar/line split by channel,
  monthly campaign spend for the current year as a bar/line chart, recent campaigns (last five by
  update time) and top campaigns by attributed revenue
- Tabbed UI: Overview, Campaigns and Audiences, with single-line search and channel/status or
  segment/active filters, campaign create/edit/detail with schedule/start/complete/cancel actions
  and inline results and cancellation forms, audience create/edit/detail with activate/deactivate
- Permissions are split per sub-area: `marketing.audiences.*` (read, create, update, activate),
  `marketing.campaigns.*` (read, create, update, schedule, start, complete, cancel, results) and
  `marketing.dashboard.read`

### Workspace (`/workspace`, schema `workspace`)

- Projects (`PRJ-YYYY-####`) with name, site, optional manager, start and target end dates (target
  on or after start), budget, description and notes (at most 600 each); new projects start
  Planned, and cancelled projects reject new tasks, snags and diaries
- Project lifecycle `Planned → Active → Completed`, with Active ⇄ On hold via Hold/Resume and
  cancellation from Planned, Active or On hold with an optional reason of at most 300 characters;
  Completed and Cancelled are terminal and locked from editing
- Tasks (`TSK-YYYY-####`) against a project with title, description, assignee, priority (`Low`,
  `Medium`, `High`, `Critical`) and due date; lifecycle `Todo → InProgress → Done`, with
  `InProgress ⇄ Blocked` requiring a blocked reason of at most 300 characters and Done reopening
  to InProgress; completed tasks are locked from editing
- Snags (`SNG-YYYY-####`) with location, raised-by, assignee, severity, raised and due dates (due
  on or after raised); lifecycle `Open → InProgress → Resolved → Closed`, resolution requires
  notes of at most 600 characters, Resolved or Closed can be reopened to Open (clearing
  resolution and closure data), and Resolved or Closed snags are locked from editing
- Site diaries (`SD-YYYY-####`) with entry date, weather (`Sunny`, `Cloudy`, `Rainy`, `Windy`),
  workforce count, work done, issues and author; entries can be created, edited and soft-deleted
- Dashboard with project, task, snag and diary totals derived live, project budget totals,
  donut/bar/line projects by status, tasks by status (line-first), open snags by severity donut,
  site diaries by month as a bar/line chart, recent projects (five) and priority open snags
  (critical/high first, five)
- Tabbed UI: Overview, Projects, Tasks, Snags and Site diaries, with single-line search and
  status/project/priority/severity/weather filters, five-column tables with a View action,
  lifecycle modals with required blocked reason and resolution notes, and overview cards with
  one-click tab switching
- Permissions are split per sub-area: `workspace.projects.*` (read, create, update, activate,
  hold, resume, complete, cancel), `workspace.tasks.*` (read, create, update, start, block,
  complete, reopen), `workspace.snags.*` (read, create, update, start, resolve, close, reopen),
  `workspace.diaries.*` (read, create, update, delete) and `workspace.dashboard.read`

### Help Desk (`/helpdesk`, schema `helpdesk`)

- Support tickets (`TKT-YYYY-####`) with subject, description, category, priority (`Low`,
  `Medium`, `High`, `Critical`), channel (`Email`, `Phone`, `Portal`, `WalkIn`), requester name
  and email, and optional assignee; new tickets start New with response and resolution deadlines
  derived from the SLA policy (2h/4h/8h/24h response and 8h/24h/48h/72h resolution for
  Critical/High/Medium/Low) and stored on the ticket
- Ticket lifecycle `New → InProgress → Pending → InProgress → Resolved → Closed`, with Pending
  requiring a reason of at most 300 characters, Resolve requiring a resolution summary of at most
  1000 characters, Close allowed from Resolved, Reopen from Resolved or Closed back to InProgress
  and Cancel from New, InProgress or Pending with an optional reason; Closed and Cancelled tickets
  are locked from editing, and changing priority on an open ticket recalculates the response
  deadline only when no first response exists and always recalculates the resolution deadline
- SLA state is derived per ticket: Cancelled is Closed; Resolved or Closed is Met when resolved on
  or before the resolution deadline, otherwise Breached; open tickets are Breached when the
  response deadline has passed without a first response or the resolution deadline has passed,
  otherwise On track
- Knowledge articles (`KB-YYYY-####`) with title, category, author, summary, content and tags;
  new articles start Draft; Draft can be published, Published can be archived, Archived can be
  republished to Published, and archived articles must be republished before editing
- Customer satisfaction (CSAT) responses recorded once per resolved or closed ticket with a
  rating from 1 to 5, optional comment of at most 600 characters and optional submitted-by of at
  most 120 characters; responses are immutable and duplicates are rejected with a 409 conflict
- Help desk dashboard with live totals for tickets by status and priority, monthly ticket volume,
  open SLA breaches and compliance rate, knowledge article counts by status, CSAT average and
  satisfaction rate (rating 4 or 5) and CSAT by rating; charts use donut/bar/line with toggles;
  mini tables show recent tickets and priority open tickets
- Tabbed UI: Overview, Tickets, Knowledge base and CSAT, with single-line search and
  status/priority/channel or rating filters, five-column tables with a View action, ticket and
  article lifecycle modals with inline pending/resolve/cancel panels and an archived-article edit
  lock, ticket detail with CSAT summary and record-feedback shortcut, CSAT detail with ticket
  navigation, and an eligible-ticket CSAT form that surfaces duplicate and state errors
- Permissions are split per sub-area: `helpdesk.tickets.*` (read, create, update, start, pend,
  resume, resolve, close, reopen, cancel), `helpdesk.knowledge.*` (read, create, update, publish,
  archive), `helpdesk.csat.*` (read, record) and `helpdesk.dashboard.read`
- Seeded demo data covers all ticket statuses (twelve tickets, six open including one open
  response breach, two resolved and three closed with four SLA met and one breached, one
  cancelled), eight knowledge articles (four Published, two Draft, two Archived) and four CSAT
  responses; closed ticket `TKT-2026-0011` is left without feedback so CSAT recording can be
  demonstrated

### Reports (`/reports`, schema `reports`)

- KPI library (`KPI-YYYY-####`): each KPI tracks one of sixteen catalogue metrics (contracted
  sales value, collections outstanding, overdue collections, open pipeline value, plots sold,
  available plots, active customers, open tickets, SLA compliance rate, CSAT average, open snags,
  active projects, attributed campaign revenue, asset register cost, leads won, active headcount)
  with a name (at most 120), category (`Sales`, `Finance`, `Operations`, `Customer`, `Marketing`,
  `People`), direction (`HigherIsBetter`, `LowerIsBetter`), optional target of zero or more and a
  description (at most 400); health is evaluated live as `On track`, `Off track` or `No target`
- KPI lifecycle `Active ⇄ Archived`; archive records the timestamp and locks editing
  (`reports.kpi.locked`, "Archived KPIs must be reactivated before editing."), reactivate clears it
- Saved views (`RPT-YYYY-####`): a named reusable view over one of six whitelisted datasets
  (`sales-contracts`, `collections-ageing`, `helpdesk-sla`, `workspace-delivery`,
  `marketing-performance`, `asset-register`) with description (at most 400), owner (at most 120)
  and a shared flag; lifecycle `Active ⇄ Archived`, archived views are locked from editing and
  must be restored first
- Live evaluation runs parameterised, read-only SQL through Dapper (`ISqlConnectionFactory`)
  against the owning module tables; callers pass catalogue metric or dataset codes, never SQL,
  and Reports references no other module assembly
- Saved view result returns live columns and rows; the UI previews the first 25 rows; CSV and
  Excel exports are built in-house (`System.IO.Compression`, no spreadsheet package) and
  download as `RPT-YYYY-####-dataset-yyyyMMdd.csv` / `.xlsx` via an exposed
  `Content-Disposition` header
- Schedules (`EXP-YYYY-####`): dataset export with format (`Csv`, `Excel`), frequency (`Daily`,
  `Weekly`, `Monthly`) and recipients (one or more valid email addresses separated by commas or
  semicolons, at most 400 characters, normalised to comma-space); lifecycle `Active ⇄ Paused`,
  with `NextRunAt` computed from now plus the frequency on creation and resume, cleared on pause
  and recomputed on edit only when an active schedule changes frequency
- Running a schedule evaluates the dataset row count, captures an immutable `ReportRun` snapshot
  (schedule number and name, dataset, format, frequency, recipients, row count, run time and
  triggered-by), updates `LastRunAt` and returns the run; capture and history are complete, while
  email delivery dispatch is deferred
- Run history lists immutable snapshots newest first with search and schedule filter and a
  read-only detail modal
- Dashboard: live totals for KPIs (total, active, archived, on track, off track, no target),
  saved views (total, active, archived, shared), schedules (total, active, paused) and runs
  (total, this month), a donut/bar/line split of KPIs by category, KPI health, schedules by
  frequency and runs by month (line-first), priority KPIs (five active KPIs, off-track first,
  then no target, then name) and recent runs (five)
- Tabbed UI: Overview, KPI library, Saved views, Schedules and Run history, with single-line
  search and category/status, dataset/status, frequency/status or schedule filters, five-column
  tables with a View action and no horizontal scroll, detail modals with lifecycle actions,
  result preview, CSV/Excel download, run-now and View runs shortcuts, and browser/server
  validation on create and edit forms
- Permissions are split per sub-area: `reports.kpis.*` (read, create, update, archive,
  reactivate), `reports.views.*` (read, create, update, archive, restore, export),
  `reports.schedules.*` (read, create, update, pause, resume, run), `reports.runs.read` and
  `reports.dashboard.read`
- Seeded demo data: ten KPIs (eight active with five on track and three off track; two
  archived), six saved views (four active and two archived; four shared), four schedules (three
  active and one paused) and nine captured runs (seven in December 2026 and two in November 2026)

### Settings (`/settings`, schema `settings`)

- Lookup sets: immutable upper-case code (2–40 letters, digits, dashes or underscores), name (at
  most 100), description (at most 300) and a module from the module catalogue; each set owns
  ordered options with an immutable code (unique per set), label (at most 120), non-negative sort
  order and active flag; options are ordered by sort order, then label, then code
- Lookup lifecycle `Active ⇄ Archived`; archive stores the timestamp and locks the set and its
  options from editing (`settings.lookup.locked`, "Archived lookup sets must be restored before
  editing."); restore clears it
- Number sequences: immutable upper-case code (letters, digits and underscores), name,
  description, module, pattern, next number (1–999,999,999) and reset policy (`Never`, `Yearly`,
  `Monthly`); patterns are normalised upper-case and allow literals with `-`, `_`, `/`, each of
  `{YYYY}`, `{YY}`, `{MM}` at most once and exactly one number token such as `{####}` (2–6 `#`);
  invalid patterns fail with `settings.sequence.pattern`; the preview substitutes the current
  year and month and the zero-padded next number
- Sequence lifecycle `Active ⇄ Archived`; archived sequences are locked from editing
  (`settings.sequence.locked`)
- Custom fields: entity type (`Lead`, `Customer`, `Property`, `Contract`, `Ticket`, `Project`,
  `Employee`, `Asset`), immutable field code (unique per entity), label (at most 120), data type
  (`Text`, `Number`, `Date`, `Boolean`, `Select`), description, required flag and sort order
  (0–9,999); entity, code and data type are fixed at creation
- Field type rules: `Text` maximum length defaults to 200 and ranges 1–2,000, other types reject
  it; `Select` requires 2–20 unique options (at most 60 characters, no pipe or line breaks);
  defaults are validated per type (`yyyy-MM-dd` dates, invariant decimals, `true`/`false`
  normalised lower case, select defaults matching an option and text defaults within the maximum
  length)
- Field lifecycle `Active ⇄ Archived`; archived fields are locked from editing
  (`settings.field.locked`)
- Locales: BCP-47 style code normalised to canonical casing (`en-us` → `en-US`), name and native
  name (at most 80), date format (five catalogue formats), currency (AED, EUR, GBP, KES, TZS, USD,
  ZAR), time zone (ten catalogue zones), decimal separator (`.` or `,`), thousand separator (`,`,
  `.`, space or none, different from the decimal separator) and direction (`Ltr`/`Rtl`)
- Exactly one active locale is the default: the first locale becomes default automatically,
  Make default moves the flag, update cannot clear it (`settings.locale.default_required`) and
  the default cannot be archived (`settings.locale.cannot_archive`); archived locales cannot be
  made default (`settings.locale.cannot_default`) and are locked from editing
  (`settings.locale.locked`)
- Dashboard: live totals for lookup sets and options, sequences, custom fields (including
  required) and locales (including RTL and the default), with donut/bar/line charts for active
  lookup sets by module, custom fields by data type, sequences by reset policy and locales by
  direction, plus featured lookup set and sequence tables and latest activity
- Tabbed UI: Overview, Lookups, Sequences, Custom fields and Localisation, with four stat cards in
  one row, single-line search and module/status, module/policy/status, entity/type/status or
  direction/status filters, five-column paged tables with a View action and no horizontal scroll,
  create/edit/detail modals with inline lookup option add/edit, Make default, archive and
  restore, and browser/server validation
- Permissions are split per sub-area: `settings.lookups.*`, `settings.sequences.*` and
  `settings.fields.*` (each read, create, update, archive, restore), `settings.locales.*` (read,
  create, update, archive, restore, default) and `settings.dashboard.read`
- Seeded demo data: eight lookup sets (seven active, one archived) with 34 options (33 active,
  one inactive), eight number sequences (seven active, one archived), eight custom fields across
  all five data types (seven active, one archived, one required) and six locales (five active,
  one archived, one RTL, `en-GB` default)

### Role-aware home dashboard

The `/` home dashboard is tailored to role accounts instead of showing a sparse generic page:

- Accounts with the Marketing module and `marketing.dashboard.read` get the marketing view: four
  stat cards in one row (active campaigns, leads generated, attributed revenue, marketing
  budget), campaigns by channel, spend by month and audience health charts (donut/bar/line with
  toggles), recent and top campaigns tables, latest activity and a module access list
- Accounts without Marketing that have Workspace and `workspace.dashboard.read` get the workspace
  view: four stat cards in one row (active projects, open tasks, open snags, site diaries), four
  charts, recent projects and priority snags tables, and latest activity
- Accounts without Marketing or Workspace that have Help Desk and `helpdesk.dashboard.read` get
  the help desk view: four stat cards in one row (open tickets, open SLA breaches, published
  articles, CSAT score), status, priority, monthly volume and CSAT rating charts, recent and
  priority ticket tables, and latest activity
- Accounts without Marketing, Workspace or Help Desk that have Reports and
  `reports.dashboard.read` get the reports view: four stat cards in one row (active KPIs, saved
  views, active schedules, runs this month), KPI category, KPI health, schedule frequency and
  runs-by-month charts (the last line-first), priority KPI and recent run tables, and latest
  activity
- Accounts without Marketing, Workspace, Help Desk or Reports that have Settings and
  `settings.dashboard.read` get the settings view: four stat cards in one row (active lookup
  sets, number sequences, custom fields, active locales), lookup sets by module, custom fields by
  data type, sequences by reset policy and locales by direction charts, featured lookup set and
  sequence tables, and latest activity
- Every other account keeps the existing generic dashboard; stat cards always sit four per row

### Module catalogue

`core`, `properties`, `crm`, `customers`, `sales`, `accounting`, `procurement`, `inventory`,
`investment`, `budgeting`, `assets`, `hr`, `documents`, `messaging`, `marketing`, `workspace`,
`helpdesk`, `reports`, `settings` — 19 modules in total. All eighteen business modules plus the
core are implemented; each module is visible only when granted.

---

## 5. API surface (implemented)

| Area | Endpoint |
|---|---|
| Auth | `POST /api/v1/auth/login`, `GET /api/v1/auth/branding` |
| Me | `GET /api/v1/core/me`, `GET /api/v1/core/me/navigation` |
| Dashboard | `GET /api/v1/core/dashboard` |
| Users | `GET/POST /api/v1/core/users`, `GET/PUT /api/v1/core/users/{id}/access` |
| Roles | `GET/POST /api/v1/core/roles`, `GET /api/v1/core/permissions`, `GET /api/v1/core/modules` |
| Branding & settings (core) | `GET/PUT /api/v1/core/settings/profile` |
| Audit | `GET /api/v1/core/audit`, `GET /api/v1/core/audit/verify` |
| Properties | `/api/v1/properties/developments`, `/plots`, `/reservations` |
| CRM | `/api/v1/crm/leads`, `/leads/{id}/activities`, `/leads/{id}/status`, `/leads/{id}/convert`, `/opportunities` |
| Customers | `/api/v1/customers`, `/{id}`, `/{id}/360`, `/{id}/kyc`, `/{id}/kyc/{documentId}/verify`, `/{id}/kyc/{documentId}/reject`, `/{id}/interactions`, `/{id}/status`, `/summary` |
| Sales | `/api/v1/sales/dashboard`, `/quotes`, `/quotes/{id}`, `/quotes/{id}/send`, `/accept`, `/reject`, `/convert`, `/contracts`, `/contracts/{id}`, `/submit`, `/activate`, `/suspend`, `/resume`, `/cancel`, `/complete`, `/contracts/{id}/payment-plan`, `/payments`, `/deposit`, `/targets`, `/discounts`, `/lookups/customers`, `/lookups/developments`, `/lookups/plots`, `/lookups/users` |
| Accounting | `/api/v1/accounting/dashboard`, `/accounts`, `/accounts/options`, `/journals`, `/journals/{id}`, `/journals/{id}/post`, `/invoices`, `/invoices/{id}`, `/invoices/{id}/issue`, `/invoices/{id}/void`, `/invoices/{id}/receipts`, `/receipts`, `/reports/trial-balance`, `/lookups/customers` |
| Procurement | `/api/v1/procurement/dashboard`, `/vendors`, `/vendors/options`, `/vendors/{id}`, `/purchase-orders`, `/purchase-orders/{id}`, `/purchase-orders/{id}/issue`, `/purchase-orders/{id}/cancel`, `/purchase-orders/{id}/receipts`, `/receipts`, `/receipts/{id}` |
| Inventory | `/api/v1/inventory/dashboard`, `/items`, `/items/options`, `/items/{id}`, `/stores`, `/stores/options`, `/stores/{id}`, `/movements`, `/transfers`, `/transfers/{id}`, `/transfers/{id}/complete`, `/transfers/{id}/cancel`, `/counts`, `/counts/{id}`, `/counts/{id}/complete`, `/counts/{id}/cancel` |
| Investment | `/api/v1/investment/dashboard`, `/investors`, `/investors/options`, `/investors/{id}`, `/investments`, `/investments/options`, `/investments/{id}`, `/commitments`, `/commitments/{id}`, `/commitments/{id}/withdraw`, `/calls`, `/calls/{id}`, `/calls/{id}/issue`, `/calls/{id}/settle`, `/calls/{id}/cancel`, `/distributions`, `/distributions/{id}`, `/distributions/{id}/approve`, `/distributions/{id}/pay`, `/distributions/{id}/cancel` |
| Budgeting | `/api/v1/budgeting/dashboard`, `/accounts/options`, `/budgets`, `/budgets/{id}`, `/budgets/{id}/lines`, `/budgets/{id}/lines/{lineId}`, `/budgets/{id}/approve`, `/budgets/{id}/activate`, `/budgets/{id}/close`, `/budgets/{id}/cancel` |
| Assets | `/api/v1/assets/dashboard`, `/assets`, `/assets/{id}`, `/assets/{id}/dispose`, `/maintenance`, `/assets/{id}/maintenance`, `/assets/{id}/maintenance/{recordId}`, `/assets/{id}/maintenance/{recordId}/start`, `/complete`, `/cancel` |
| People / HR | `/api/v1/hr/dashboard`, `/departments`, `/departments/options`, `/departments/{id}`, `/employees`, `/employees/{id}`, `/employees/{id}/status`, `/employees/{id}/exit`, `/leave`, `/employees/{id}/leave`, `/leave/{id}/approve`, `/leave/{id}/reject`, `/leave/{id}/cancel`, `/timesheets`, `/employees/{id}/timesheets`, `/timesheets/{id}`, `/timesheets/{id}/submit`, `/timesheets/{id}/approve`, `/timesheets/{id}/reject`, `/payroll` |
| Documents | `/api/v1/documents/dashboard`, `/documents`, `/documents/{id}`, `/documents/{id}/submit`, `/approve`, `/reject`, `/archive`, `/documents/{id}/versions`, `/documents/{id}/versions/{versionId}/download` |
| Messaging | `/api/v1/messaging/dashboard`, `/templates`, `/templates/options`, `/templates/{id}`, `/templates/{id}/status`, `/messages`, `/messages/{id}`, `/messages/{id}/send`, `/messages/{id}/fail`, `/messages/{id}/retry`, `/messages/{id}/cancel` |
| Marketing | `/api/v1/marketing/dashboard`, `/audiences`, `/audiences/options`, `/audiences/{id}`, `/audiences/{id}/status`, `/campaigns`, `/campaigns/{id}`, `/campaigns/{id}/schedule`, `/campaigns/{id}/start`, `/campaigns/{id}/complete`, `/campaigns/{id}/cancel`, `/campaigns/{id}/results` |
| Workspace | `/api/v1/workspace/dashboard`, `/projects`, `/projects/options`, `/projects/{id}`, `/projects/{id}/activate`, `/hold`, `/resume`, `/complete`, `/cancel`, `/tasks`, `/tasks/{id}`, `/tasks/{id}/start`, `/block`, `/unblock`, `/complete`, `/reopen`, `/snags`, `/snags/{id}`, `/snags/{id}/start`, `/resolve`, `/close`, `/reopen`, `/diaries`, `/diaries/{id}` |
| Help Desk | `/api/v1/helpdesk/dashboard`, `/tickets`, `/tickets/{id}`, `/tickets/{id}/start`, `/pend`, `/resume`, `/resolve`, `/close`, `/reopen`, `/cancel`, `/knowledge`, `/knowledge/{id}`, `/knowledge/{id}/publish`, `/archive`, `/csat`, `/csat/eligible-tickets` |
| Reports | `/api/v1/reports/dashboard`, `/kpis/catalog`, `/kpis`, `/kpis/{id}`, `/kpis/{id}/archive`, `/reactivate`, `/datasets`, `/views`, `/views/{id}`, `/views/{id}/archive`, `/restore`, `/result`, `/export?format=csv|excel`, `/schedules`, `/schedules/{id}`, `/schedules/{id}/pause`, `/resume`, `/run`, `/runs`, `/runs/{id}` |
| Settings | `/api/v1/settings/dashboard`, `/catalog`, `/lookups`, `/lookups/{id}`, `/lookups/{id}/archive`, `/restore`, `/lookups/{id}/options`, `/lookups/{id}/options/{optionId}`, `/sequences`, `/sequences/{id}`, `/sequences/{id}/archive`, `/restore`, `/fields`, `/fields/{id}`, `/fields/{id}/archive`, `/restore`, `/locales`, `/locales/{id}`, `/locales/{id}/archive`, `/restore`, `/default` |

All list endpoints are paginated (`page`, `pageSize`, `search`, module-specific filters).

---

## 6. Build and test

```powershell
dotnet build Rems.sln

dotnet test tests/Rems.UnitTests/Rems.UnitTests.csproj
dotnet test tests/Rems.ArchitectureTests/Rems.ArchitectureTests.csproj
```

The unit tests cover plot lifecycle invariants, reservation rules, development creation,
catalogue consistency, customer aggregate/KYC/interaction rules, idempotent lead conversion,
AES-256-GCM secret protection, sales quote/contract/payment-plan/target/discount invariants,
accounting journal balance/posting rules, invoice totals/payment/void/terms invariants,
procurement vendor/order/receipt invariants (issue, over-receipt and cancellation guards),
inventory store/item/movement/transfer/count invariants (signed movements, paired transfer legs,
count variance and lifecycle guards), investment investor/vehicle/commitment/call/distribution
invariants (open-vehicle and remaining-target guards, pro-rata allocation with rounding, lifecycle
guards), budgeting header/line and lifecycle invariants (duplicate-account and positive-amount
guards, approval requires a line, draft-only editing), assets register/maintenance invariants
(straight-line depreciation caps, disposal write-off and open-maintenance guard, job lifecycle),
people department/employee/leave/timesheet invariants (profile validation, suspend/resume/exit
guards, Monday-to-Friday leave days and overlap clipping, approval/rejection/cancellation
guards, draft-only editing, submit-before-decision, payroll proration and capping),
document aggregate/lifecycle and version invariants (field validation, draft-only editing,
submit-before-decision, rejection notes, archive guards, version numbering, checksum, 2 MB cap,
new versions returning approved documents to draft), messaging template/message invariants
(template code and channel validation, email subject rules, channel-appropriate recipient addresses,
queued-only editing, send/fail/retry/cancel transition guards, failure and cancellation reasons,
placeholder rendering and template channel matching), marketing audience and campaign invariants
(audience code and field validation, campaign number/field/date/budget validation,
draft-or-scheduled-only editing, schedule/start/complete/cancel lifecycle guards, cancellation
reasons and results capture guards), workspace project/task/snag/diary invariants (generated
number format and field validation, date and budget guards, project activate/hold/resume/complete/
cancel guards, task start/block/unblock/complete/reopen guards, snag start/resolve/close/reopen
guards with required resolution notes, diary validation and workflow), help desk ticket, SLA,
knowledge article and CSAT invariants (generated numbers, ticket field and requester validation,
start/pend/resume/resolve/close/reopen/cancel guards, pending reason and resolution summary,
priority change recalculating SLA deadlines only on open tickets, derived SLA states including
met/breached/on-track/cancelled, article publish/archive/republish and archived edit lock, CSAT
rating/comment/submitted-by validation, one response per ticket and resolved/closed-only rule),
reports KPI, saved view, schedule and run invariants (number format, field limits, category,
metric, dataset, direction, target, recipient email and format validation, derived KPI health by
target direction, active/archived lifecycle and edit locks on archived KPIs and views, schedule
next-run computation on create, resume and frequency change, pause clearing the next run,
immutable run snapshot capture and row-count/triggered-by limits), settings lookup set/option,
number sequence, custom field and locale invariants (code and field validation, pattern tokens
and preview padding, typed defaults and select options, BCP-47 normalisation and separator/
catalogue validation, single default flag and archive locks, lifecycle guards),
and EF Core aggregate-child tracking (new status-history, reservation-extension, KYC, instalment,
purchase-order-line, receipt-line and message-delivery-event rows are inserted, never updated). The architecture tests enforce:

- SharedKernel has no platform dependencies
- Core does not reference Infrastructure, the API or modules
- Modules do not reference each other, Infrastructure or the API
- No `*Repository` types exist
- Handlers never take a concrete `DbContext`
- Every module exposes an endpoint registration entry point

### Migrations

```powershell
cd src/Rems.Api
dotnet ef migrations add <Name> --project ../Rems.Infrastructure --startup-project .
dotnet ef database update --project ../Rems.Infrastructure --startup-project .
```

The API also migrates automatically on startup.

---

## 7. Configuration reference

`src/Rems.Api/appsettings.json`:

```jsonc
{
  "ConnectionStrings": {
    "Default": "Server=(localdb)\\MSSQLLocalDB;Database=RemsDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  },
  "Jwt": {
    "Issuer": "rems",
    "Audience": "rems-web",
    "SigningKey": "<development key — replace in production>",
    "ExpiryMinutes": 480
  },
  "Cors": {
    "AllowedOrigins": ["http://localhost:5183", "https://localhost:7134"]
  }
}
```

Change the JWT signing key and connection string before any non-development deployment. The
current key is committed only so the demo runs out of the box.

---

## 8. Deliberate scope

- **Multitenancy is out of scope** for this phase; the data model is single-organisation.
- One shared `RemsDbContext` is used; module schemas keep boundaries enforceable and a split
  into per-module contexts remains possible without changing handlers.
- Binding configured lookup sets, number sequences, custom fields and locale settings into other
  modules' transactional forms, document numbering and shell formatting is deliberately deferred;
  the Settings module owns the lookup, sequence, custom field and locale catalogues and their
  dashboard.
- Automated instalment invoicing from sales contracts, revenue-recognition schedules, the
  configurable approval engine, contract amendments, cancellations/refunds, document
  generation/e-signature, bank reconciliation, title transfer, handover and commissions are
  deliberately deferred; the sales desk, contracts, collection schedule, receivables ledger and
  trial balance are complete.
- Customer statements, dunning, promise-to-pay, disputes and the customer self-service portal
  are deliberately deferred; the customer master, KYC, interactions and 360° view are complete.
- Procurement RFQs, supplier invoices and three-way matching, purchase requisitions and approval
  routing are deliberately deferred; the vendor master, purchase orders, goods receipts and
  committed-spend reporting are complete.
- Barcode/QR scanning, automatic reorder suggestions, purchase-requisition raising from reorder
  levels, bin/lot tracking and serial-number tracking are deliberately deferred; the store and
  item masters, movement ledger, transfers, counts and stock reporting are complete.
- Fund performance/IRR, NAV and valuation schedules, investor statements and portal access,
  commitment transfers, secondary sales, waterfall/distribution policies and currency
  multi-fund consolidation are deliberately deferred; the investor and vehicle masters,
  commitments, pro-rata capital calls, distributions and fund dashboard are complete.
- Statutory payroll filing, payslips, tax and statutory deductions, benefit administration,
  recruitment/appraisal workflows and roster/shift scheduling are deliberately deferred; the
  department and employee masters, leave and timesheet decisions and monthly payroll preparation
  are complete.
- E-signature, document approval routing beyond a single review decision, retention destruction
  and external sharing links are deliberately deferred; document registration, versioned file
  storage, review decisions, archiving and retention watch are complete.
- Live email/SMS/WhatsApp gateway dispatch, delivery receipts/webhooks, bulk campaigns, inbox
  threading and attachment handling are deliberately deferred; template management, outbox
  composition, manual delivery outcome tracking and the message dashboard are complete.
- Marketing automation journeys, lead scoring, consent management, ad-platform and social
  publishing integrations, multi-touch attribution modelling and A/B testing are deliberately
  deferred; audience management, campaign planning and lifecycle tracking, results capture and the
  marketing dashboard are complete.
- Project milestones, dependencies, Gantt scheduling, resource levelling and time tracking,
  snag photos/attachments, RFIs, submittals, variations and contractor billing are deliberately
  deferred; the project register, task board, snag lifecycle, site diaries and workspace
  dashboard are complete.
- Ticket attachments, email/portal ingestion, canned responses, agent routing and teams, SLA
  business calendars and escalation alerts, knowledge review/approval workflow and article
  feedback analytics, and automated CSAT survey dispatch are deliberately deferred; the ticket
  lifecycle with SLA tracking, knowledge base, manual CSAT capture and help desk dashboard are
  complete.
- Board pack assembly, email delivery of scheduled exports, a custom query builder and
  additional ageing/variance datasets are deliberately deferred; the live KPI library, saved
  views with CSV/Excel export, scheduled export capture and run history are complete.
- No git history is included; the repository is a plain working tree.

---

## 9. Design system

The client uses a custom CSS design system (`wwwroot/css/app.css`) with no Bootstrap or UI
component library:

- White sidebar and card surfaces, teal brand, amber accent
- Runtime `--brand` / `--accent` variables driven by the app profile
- Cards, stat tiles, tables, chips, tabs, modals, toasts, bar charts, paginated lists
- Responsive shell with a collapsible sidebar
- Split-screen login with live branding

Product name, colours and tagline are editable at **Administration → Branding & settings** and
take effect across the shell immediately.
