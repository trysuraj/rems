# Business Requirements Document (BRD)

## Real Estate Management System (REMS)

| Document control | |
|---|---|
| **Document ID** | REMS-BRD-001 |
| **Title** | Business Requirements Document — Real Estate Management System |
| **Version** | 2.3 |
| **Status** | Baseline |
| **Date** | 21 December 2026 |
| **Product owner** | Product & Platform Office |
| **Audience** | Executive sponsor, product owner, engineering, QA, operations, audit, implementation partners |
| **Classification** | Internal |
| **Related documents** | `README.md`; `carrotsuite/docs/01-product-vision.md`; `carrotsuite/docs/05-core-platform.md`; `carrotsuite/docs/07-sales-revenue-operations.md`; `carrotsuite/docs/08-audit-and-compliance.md`; `carrotsuite/docs/09-security.md`; `carrotsuite/docs/11-approval-workflow-engine.md`; module documents 01–19 |

### Revision history

| Version | Date | Author | Change |
|---|---|---|---|
| 0.1 | 27 Nov 2026 | Product Office | Initial problem, personas and module scope |
| 0.5 | 29 Nov 2026 | Product Office | Platform, Properties, CRM and Customers requirements |
| 0.9 | 30 Nov 2026 | Product Office | Sales / Revenue Operations requirements and access model |
| 1.0 | 1 Dec 2026 | Product Office | Baseline for the implemented platform and forward roadmap |
| 1.1 | 5 Dec 2026 | Product Office | Accounting and Procurement delivered; module counts and API surface updated |
| 1.2 | 8 Dec 2026 | Product Office | Inventory delivered; scope, module map, requirements, data model and API surface updated |
| 1.3 | 13 Dec 2026 | Product Office | Investment delivered; scope, module map, requirements, data model, seed and API surface updated |
| 1.4 | 15 Dec 2026 | Product Office | Budgeting delivered; scope, module map, requirements, data model, seed and API surface updated |
| 1.5 | 15 Dec 2026 | Product Office | Assets delivered; scope, module map, requirements, rules, data model, seed and API surface updated |
| 1.6 | 16 Dec 2026 | Product Office | People / HR delivered; scope, module map, requirements, rules, data model, seed and API surface updated |
| 1.7 | 17 Dec 2026 | Product Office | Documents delivered; scope, module map, requirements, rules, data model, seed and API surface updated |
| 1.8 | 17 Dec 2026 | Product Office | Messaging delivered; scope, module map, requirements, rules, data model, seed and API surface updated |
| 1.9 | 18 Dec 2026 | Product Office | Marketing delivered; scope, module map, requirements, rules, data model, seed and API surface updated |
| 2.0 | 18 Dec 2026 | Product Office | Workspace delivered; marketing and workspace role home dashboards enriched; scope, module map, requirements, rules, data model, seed and API surface updated |
| 2.1 | 20 Dec 2026 | Product Office | Help Desk delivered; SLA-tracked tickets, knowledge base, CSAT and help desk role home dashboard; scope, module map, requirements, rules, data model, seed and API surface updated |
| 2.2 | 21 Dec 2026 | Product Office | Reports delivered; KPI library, saved views with live preview and CSV/Excel export, scheduled exports, run history and reports role home dashboard; scope, module map, requirements, rules, data model, seed and API surface updated |
| 2.3 | 21 Dec 2026 | Product Office | Settings delivered; lookup sets, number sequences, custom fields, localisation and settings role home dashboard; scope, module map, requirements, rules, data model, permissions, seed and API surface updated |

### Approval

| Role | Name | Decision | Date |
|---|---|---|---|
| Executive sponsor | Managing Director | Pending sign-off | |
| Product owner | Head of Product | Baseline accepted | 1 Dec 2026 |
| Technical authority | Principal Engineer | Baseline accepted | 1 Dec 2026 |
| Business authority | Sales Director | Pending sign-off | |
| Compliance | Internal Auditor | Pending sign-off | |

---

## 1. Executive summary

The **Real Estate Management System (REMS)** is a modular operating platform for property
development companies. It replaces the spreadsheet, WhatsApp and shared-folder patchwork that
typically surrounds plot inventory, sales, customer onboarding and revenue collection with one
auditable system of record.

The platform is delivered as a **modular monolith**: one ASP.NET Core Web API, one Blazor
WebAssembly client and one SQL Server database, divided into independent business modules. Each
module owns its data, exposes its own API surface and is written as vertical slices. Modules are
switched on per user through a configurable access model, so a sales representative, an estate
manager and an auditor see different applications built from the same product.

**Phase 1 is implemented and operational.** It contains:

1. **Administration** — authentication, application branding, users, roles, direct permissions,
   per-user module allow-lists, audit evidence and the platform dashboard.
2. **Properties** — developments, phases, blocks, plots, reservations, plot status history and
   map-ready geometry.
3. **CRM** — leads, lead activities, stage changes, conversion and opportunities.
4. **Customers** — customer master, KYC documents, customer lifecycle, interaction history,
   360° view and encrypted sensitive identifiers.
5. **Sales / Revenue Operations** — quotations, contracts, payment plans, instalment schedules,
   deposit and payment recording, sales targets, discount approvals, sales dashboard and
   cross-module lookups.
6. **Accounting** — chart of accounts, double-entry journals, sales invoices and receivables,
   receipts, automatic ledger posting, aging, revenue reporting and trial balance.
7. **Procurement** — vendor master, purchase orders, goods receipts, committed-spend reporting
   and a supply-chain dashboard.
8. **Inventory** — store master, stock items, signed movement ledger, inter-store transfers,
   stock counts, low-stock reporting and an inventory dashboard.
9. **Investment** — investor and vehicle masters, commitments, pro-rata capital calls,
   distributions and a fund dashboard.
10. **Budgeting** — fiscal-year budgets by general-ledger account, approval and activation
    lifecycle, posted-actual variance and a planning dashboard.
11. **Assets** — fixed-asset register, straight-line depreciation, maintenance scheduling and
    disposal, with a facilities dashboard.
12. **People / HR** — department and employee records, employee lifecycle, leave requests,
    timesheets, monthly payroll preparation and a people dashboard.
13. **Documents** — controlled document library, versioned file storage, review workflow,
    archiving, retention watch and a documents dashboard.
14. **Messaging** — reusable message templates, outbox composition with placeholder rendering,
    delivery outcome tracking and a messaging dashboard.
15. **Marketing** — audience management, campaign planning and lifecycle tracking, results and
    attribution capture and a marketing dashboard.
16. **Workspace** — project register, task board, snag lifecycle and site diaries with a
    workspace dashboard.
17. **Help Desk** — SLA-tracked support tickets, knowledge base articles, customer
    satisfaction capture and a help desk dashboard.
18. **Reports** — live KPI library, saved views over whitelisted datasets with CSV/Excel export,
    scheduled exports, immutable run history and a reports dashboard.
19. **Settings** — lookup sets and ordered options, number sequences with pattern previews,
    custom field definitions with typed validation and options, locale settings with a single
    default and formatting catalogue, and a settings dashboard.

The business outcome is a single source of truth in which **every plot, quotation, contract,
instalment, stock movement, capital movement, asset and maintenance change, leave and timesheet
decision, document version and review decision, customer interaction, project, task, snag, site
diary, ticket and SLA decision, knowledge article and CSAT response, KPI, saved view, export
schedule and run, lookup set, sequence, custom field and locale change, and access change is
attributable, permissioned and audited**.

---

## 2. Business context and objectives

### 2.1 Problem statement

Property developers commonly operate with:

- Plot inventory and price lists held in spreadsheets that are copied, stale and contradictory.
- Generic accounting systems that understand invoices but not plots, reservations, off-plan
  schedules or handover.
- CRM tools that stop at "deal won", leaving contracts, collections and customer care
  unmanaged.
- Approvals performed by walking paper to a director, with no threshold, route or evidence.
- Contract, KYC and allocation documents scattered across shared folders and personal inboxes.
- No reliable answer to "which plots are available?", "what have we contracted?", "what is
  overdue?" or "who changed this record?".

The consequences are double-selling, missed instalments, disputed discounts and commissions,
slow approvals, failed audits and no executive visibility.

### 2.2 Business objectives

| ID | Objective | Measure of success |
|---|---|---|
| **BO-01** | Establish one authoritative record for property inventory and availability | Zero duplicate or ghost plot sales; availability reconciled daily |
| **BO-02** | Shorten the lead-to-contract cycle | Median cycle time reduced by at least 30% |
| **BO-03** | Make pricing and discount decisions controlled and evidenced | 100% of manual discounts carry a request, reason, decision and approver |
| **BO-04** | Make payment plans accurate and collection-ready | Schedule totals reconcile to contract value to the cent; no manual schedule spreadsheets |
| **BO-05** | Give every user only the modules and actions they need | 100% of module API calls enforced server-side; unassigned modules absent from navigation |
| **BO-06** | Produce audit-grade evidence for every material change | Every create/update/delete carries actor, time, IP, old/new values and hash-chain integrity |
| **BO-07** | Give management live revenue visibility | Dashboard contracted, collected, outstanding and target attainment available on login |
| **BO-08** | Make the product configurable, not bespoke | Product name, colours, roles, permissions and module assignment change without a rebuild |
| **BO-09** | Keep the platform commercially clean | No monetised runtime dependency; permissive licences only |
| **BO-10** | Provide a foundation that absorbs the remaining modules without redesign | New modules follow the same slice, schema, access and audit contracts |

### 2.3 Target users and segments

| Segment | Size | Primary trigger |
|---|---|---|
| Serviced-plot developer | 20–200 staff, 1–10 estates | Plot inventory chaos and missed collections |
| Mixed developer (plots + built units) | 50–500 staff | Needs sales, construction and handover in one system |
| Real-estate agency / channel network | 10–150 staff | Lead distribution, commission transparency and campaign ROI |
| Property management arm | 20–300 staff | Post-sale care, service charges and help desk |
| Fund / SPV with developments | 10–80 staff | Investor reporting and project-level performance |

### 2.4 Success metrics

| Metric | Target | Measurement |
|---|---|---|
| Instalment collection rate | +15 percentage points within 12 months | Collected ÷ due, by period |
| Duplicate plot sales | Zero | One live contract per plot; database-enforced |
| Time to approve a standard discount | < 1 business day | Request → decision timestamps |
| Customer 360 retrieval | < 3 seconds | Page/API timing |
| Contracted value visible on login | Real time | Sales dashboard |
| Audit reconstruction | 100% of changes traceable | Audit verify endpoint and manual review |
| Platform availability | 99.9% monthly | Operations monitoring |
| API latency | p95 < 300 ms reads, < 500 ms writes | Load and production telemetry |
| Unauthorised module access | Zero successful calls | 403 response audit and penetration test |

---

## 3. Scope

### 3.1 In scope — Phase 1 (implemented)

| Area | Capability |
|---|---|
| Platform | Login, JWT sessions, current-user profile, navigation, branding, dashboard |
| Administration | Users, roles, permissions, module allow-lists, audit trail, audit verification, settings |
| Properties | Developments, phases, blocks, plots, plot status history, reservations, expiry |
| CRM | Leads, lead lifecycle, activities, conversion to customer, opportunities |
| Customers | Customer master, lifecycle, KYC, interactions, 360° view, encrypted identifiers |
| Sales | Quotes, quote lines, quote lifecycle, contracts, contract lines, contract lifecycle, payment plans, instalments, deposits, payments, targets, discount requests, sales dashboard, lookups |
| Accounting | Chart of accounts, journals, sales invoices, receipts, automatic ledger posting, trial balance, receivables and revenue reporting |
| Procurement | Vendors, purchase orders, goods receipts, issue/cancel lifecycle, committed-spend reporting, procurement dashboard |
| Inventory | Stores, stock items, movement ledger, inter-store transfers, stock counts, low-stock reporting, inventory dashboard |
| Investment | Investors, investment vehicles, commitments, pro-rata capital calls, distributions, fund dashboard |
| Budgeting | Fiscal-year budgets, planning lines by GL account, approval and activation, posted-actual variance, planning dashboard |
| Assets | Fixed-asset register, straight-line depreciation, maintenance scheduling and lifecycle, disposal, facilities dashboard |
| People / HR | Departments, employee master and lifecycle, leave requests and decisions, timesheets and decisions, monthly payroll preparation, people dashboard |
| Documents | Controlled document library, versioned file storage, review workflow, archiving, retention watch, documents dashboard |
| Messaging | Reusable templates, placeholder rendering, outbox composition, queued/sent/failed/cancelled delivery lifecycle with event history, messaging dashboard |
| Marketing | Audiences, campaigns, campaign lifecycle and results capture, attribution, marketing dashboard |
| Workspace | Projects, tasks, snags, site diaries, lifecycle workflows, workspace dashboard |
| Help Desk | Support tickets, SLA tracking, ticket lifecycle workflow, knowledge base articles, customer satisfaction capture, help desk dashboard |
| Reports | Live KPI library, saved views over whitelisted datasets with live preview and CSV/Excel export, scheduled exports, immutable run history, reports dashboard |
| Settings | Lookup sets and ordered options, number sequences with pattern previews, custom field definitions with typed validation and options, locale settings with a single default and formatting catalogue, settings dashboard |
| Security | Server-side module and permission enforcement, deny precedence, sensitive-field masking |
| Audit | Hash-chained audit rows for every material change, with filters and verification |
| UX | Responsive Blazor client, custom design system, white sidebar and card surfaces, teal/amber brand |
| Quality | Unit tests for domain invariants; architecture tests for dependency direction and boundaries |

### 3.2 Deferred — Phase 2 and later

These are designed for, referenced in the data model or explicitly excluded from the current build.
They are documented as roadmap items, not delivered behaviour.

- Credit notes, revenue recognition schedules and accounting period close.
- Procurement RFQs, purchase requisitions, supplier invoices and three-way matching.
- A configurable, multi-step approval engine for contracts, amendments and cancellations.
- Contract amendments after activation.
- Cancellation refund calculation and approval workflow.
- Title transfer, handover coordination and allocation letters.
- Commission attribution, clawbacks and marketer payouts.
- Sales orders as a separate pre-contract object.
- Payment plan templates and custom (explicit-date) schedules.
- Late fees, waiver workflow and dunning.
- Customer statements and a customer self-service portal.
- Document generation, PDF templates, e-signature, approval routing beyond a single review
  decision, retention destruction and external sharing links.
- Live email/SMS/WhatsApp gateway dispatch, delivery receipts and webhooks, bulk campaigns,
  inbox threading and attachments.
- Marketing automation journeys, lead scoring, consent management, ad-platform and social
  publishing integrations, multi-touch attribution modelling and A/B testing.
- Project milestones, dependencies, Gantt scheduling, resource levelling and time tracking, snag
  photos and attachments, RFIs, submittals, variations, claims and contractor billing.
- Payment gateway and bank reconciliation.
- Multi-currency exchange-rate capture at activation.
- Barcode/QR scanning, automatic reorder suggestions, requisition raising from reorder levels,
  bin/lot tracking and serial-number tracking for inventory.
- Fund performance/IRR, NAV and valuation schedules, investor statements and portal access,
  commitment transfers, secondary sales, waterfall distribution policies and multi-fund
  consolidation for investment.
- Rolling forecasts, driver-based and zero-based budgeting, multi-year plans, budget-versus-
  commitment control, spreadsheet import/export, budget amendments with approval history and
  departmental approval routing for budgeting.
- Component and revaluation accounting, impairment review, depreciation posting to the general
  ledger, maintenance work orders with parts and labour, downtime tracking, asset transfers
  between custodians and locations, and barcode/QR tagging for assets.
- Statutory payroll filing, payslips and payment instructions, tax and statutory deductions,
  benefit administration, recruitment and appraisal workflows, training records, roster and shift
  scheduling, and employee self-service for people / HR.
- Ticket attachments, email and portal ingestion, canned responses, agent routing and teams, SLA
  business calendars and escalation alerts, knowledge review/approval workflow and article
  feedback analytics, and automated CSAT survey dispatch for help desk.
- Board pack assembly, email delivery of scheduled exports, a custom query builder and additional
  ageing/variance datasets.
- Binding configured lookup sets, number sequences, custom fields and locale settings into the
  transactional forms, document numbering and shell formatting of other modules.

### 3.3 Out of scope — all phases

- Multitenancy, tenant isolation and per-tenant databases. The product is single-organisation in
  this phase; one deployment serves one organisation.
- Full construction ERP (BoQ estimating, BIM, MRP).
- Statutory payroll filing for every jurisdiction; a single-jurisdiction payroll worksheet and
  attendance integration are Phase 3.
- Native iOS/Android applications. The responsive web client is the delivery channel.
- Blockchain title registry or AI underwriting.

### 3.4 Scope decisions

| Decision | Rationale |
|---|---|
| Modular monolith, not microservices | Lower operational cost, transactional consistency, simpler deployment; module schemas and contracts preserve a future split |
| One shared `RemsDbContext` | Cross-module transactions and one migration stream; schema isolation keeps boundaries visible |
| No repository layer | Reduces abstraction noise; handlers use `IApplicationDbContext` and Dapper read models directly |
| Manual mapping | Removes a monetised dependency and keeps DTO shape explicit |
| Per-user module assignment is an allow-list | Least privilege by default; explicit grants override role bundles |
| Sales reads other modules through Dapper/contracts | Avoids assembly references between modules and keeps read models fast |
| Accounting is a separate vertical-slice module | Keeps the ledger, receivables and journals isolated behind a narrow contract; contract-to-invoice automation can follow without coupling Sales to ledger internals |
| Procurement is a separate vertical-slice module | Owns vendors, orders and receipts behind a narrow contract; supplier invoicing and three-way matching can attach later without coupling Accounting to procurement internals |
| People / HR is a separate vertical-slice module | Owns the employee record, leave and time evidence and payroll preparation behind a narrow contract; statutory payroll and general-ledger posting can attach later without coupling the ledger to HR internals |
| Documents is a separate vertical-slice module | Owns the document library, stored file revisions and review evidence behind a narrow contract; e-signature, approval routing and retention destruction can attach later without coupling other modules to document internals |
| Messaging is a separate vertical-slice module | Owns reusable templates, the outbox and delivery event history behind a narrow contract; live gateway dispatch, webhooks and campaigns can attach later without coupling other modules to messaging internals |
| Marketing is a separate vertical-slice module | Owns audiences, campaigns, lifecycle evidence and attributed results behind a narrow contract; consent management, automation journeys and ad-platform integrations can attach later without coupling other modules to campaign internals |
| Workspace is a separate vertical-slice module | Owns projects, tasks, snags and site diaries behind a narrow contract; scheduling, cost integration, attachments, variations and contractor workflows can attach later without coupling other modules to delivery internals |
| Help Desk is a separate vertical-slice module | Owns tickets, SLA deadlines, knowledge articles and CSAT responses behind a narrow contract; ticket attachments, email/portal ingestion, routing, escalations, article review workflow and survey dispatch can attach later without coupling other modules to service-desk internals |
| Reports is a separate vertical-slice module | Owns KPI definitions, saved views, export schedules and run history behind a narrow contract; live metrics and datasets are evaluated through whitelisted, parameterised read-only SQL so reporting never references another module's assembly, and board packs, email dispatch and a query builder can attach later |
| Settings is a separate vertical-slice module | Owns lookup sets, number sequences, custom field definitions and locale settings behind a narrow contract; module scopes reference the module catalogue by code and binding this configuration into other modules' forms, numbering and formatting can attach later without coupling Settings to their internals |

---

## 4. Stakeholders and personas

### 4.1 Stakeholders

| Stakeholder | Interest | Responsibility |
|---|---|---|
| Executive sponsor / Managing Director | Revenue visibility, risk, adoption | Approves scope and budget; consumes dashboards |
| Sales Director | Targets, pricing, contract throughput | Owns sales process and discount policy |
| Sales Manager | Team pipeline, quotes, contracts | Day-to-day revenue operations |
| Sales Representative | Leads, quotes, contracts, customers | Creates and progresses deals |
| Estate Manager | Inventory, reservations, allocations | Maintains plot availability and status |
| Finance Controller / CFO | Contract value, collections, controls | Defines payment-plan and revenue policy |
| Customer Care Officer | Customer onboarding, KYC, interactions | Maintains customer master and care history |
| Internal / external Auditor | Evidence and access control | Reviews audit trail and permissions |
| System Administrator | Users, roles, modules, branding | Provisions access; owns configuration |
| IT Operations | Availability, backup, security | Runs the platform and responds to incidents |
| Implementation partner | Delivery and configuration | Maps the organisation's roles and data |
| Customer (indirect) | Accurate contract, schedule and service | Receives quotes, contracts and receipts |

### 4.2 Personas and jobs to be done

| Persona | Modules | Primary jobs |
|---|---|---|
| **Managing Director** | Core, Sales, Reports | See contracted value, collections, outstanding and target attainment; approve exceptions |
| **Sales Director** | Sales, Customers, Properties | Set targets, control discount policy, review performance |
| **Sales Manager** | Sales, CRM, Properties, Customers | Convert pipeline, approve discounts, keep contracts moving |
| **Sales Representative** | CRM, Properties, Customers, Sales | Qualify leads, quote, contract, onboard customers, record payments |
| **Estate Manager** | Properties, Workspace | Maintain developments and plots; reserve, release and track status; run projects, tasks, snags and site diaries |
| **Customer Care Officer** | Customers | Onboard, verify KYC, log interactions, resolve care issues |
| **Budget Manager** | Budgeting | Prepare fiscal-year budgets, submit for approval and monitor variance |
| **Asset Manager** | Assets | Maintain the fixed-asset register, track depreciation, schedule and close maintenance, and record disposals |
| **HR Manager** | People / HR | Maintain department and employee records, decide leave, review timesheets and prepare monthly payroll |
| **Document Controller** | Documents | Register controlled documents, upload versions, submit for review, record approval decisions, archive records and monitor retention |
| **Messaging Officer** | Messaging | Maintain reusable templates, compose outbox messages, record delivery outcomes and monitor the queue |
| **Marketing Officer** | Marketing | Maintain audiences, plan and run campaigns, record results and monitor attribution |
| **Workspace Manager** | Workspace | Run projects, tasks, snags and site diaries and monitor delivery performance |
| **Help Desk Manager** | Help Desk | Log and progress support tickets against SLA targets, maintain the knowledge base and capture customer satisfaction |
| **Reports Analyst** | Reports | Maintain the KPI library, save and run views over datasets, export CSV/Excel, schedule exports and review run history |
| **Settings Administrator** | Settings | Maintain lookup sets and options, number sequences, custom field definitions and locale settings |
| **Auditor** | Core (read) | Trace every change; verify hash chain; review access |
| **System Administrator** | Core | Create users, compose roles, assign modules, configure branding |

### 4.3 Access personas in the seeded build

| Account | Role | Effective scope |
|---|---|---|
| `admin@rems.local` | Platform Administrator | All modules and permissions |
| `sales@rems.local` | Sales Representative | CRM, Properties, Sales; Customers explicitly denied |
| `estate@rems.local` | Estate Manager | Properties, Workspace |
| `auditor@rems.local` | Auditor | Read-only catalogue plus audit |
| `fund@rems.local` | Fund Manager | Investment only |
| `budget@rems.local` | Budget Manager | Budgeting only |
| `assets@rems.local` | Asset Manager | Assets only |
| `hr@rems.local` | HR Manager | People / HR only |
| `documents@rems.local` | Document Controller | Documents only |
| `messaging@rems.local` | Messaging Officer | Messaging only |
| `marketing@rems.local` | Marketing Officer | Marketing only |
| `workspace@rems.local` | Workspace Manager | Workspace only |
| `helpdesk@rems.local` | Help Desk Manager | Help Desk only |
| `reports@rems.local` | Reports Analyst | Reports only |
| `settings@rems.local` | Settings Administrator | Settings only |
| `care@rems.local` | Sales Representative with explicit allow-list | Customers only; sensitive fields masked by default |

---

## 5. Solution overview

### 5.1 Product model

The product is a single application shell with nineteen catalogue modules. A user sees only the
modules assigned to them. The application name, short name, tagline, primary colour and accent
colour are stored as data and applied at runtime; the default display name is **Real Estate
Management System** and the default short name is **REMS**.

The **plot is the spine** of the data model. Reservations, quotations, contracts, payment plans
and (in later phases) invoices, documents and handovers all reference a development and,
where applicable, a plot. The **customer** is the commercial party, and the **contract** is the
financial agreement that binds the two.

### 5.2 Module map

| # | Module | Code | Schema | Route | Phase 1 status |
|---|---|---|---|---|---|
| 1 | Administration | `core` | `core`, `audit` | `/admin` | Implemented |
| 2 | Properties | `properties` | `prop` | `/properties` | Implemented |
| 3 | CRM | `crm` | `crm` | `/crm` | Implemented |
| 4 | Customers | `customers` | `crx` | `/customers` | Implemented |
| 5 | Sales / Revenue Operations | `sales` | `sor` | `/sales` | Implemented |
| 6 | Accounting | `accounting` | `acc` | `/accounting` | Implemented |
| 7 | Procurement | `procurement` | `prc` | `/procurement` | Implemented |
| 8 | Inventory | `inventory` | `inv` | `/inventory` | Implemented |
| 9 | Investment | `investment` | `ivs` | `/investment` | Implemented |
| 10 | Budgeting | `budgeting` | `bud` | `/budgeting` | Implemented |
| 11 | Assets | `assets` | `ast` | `/assets` | Implemented |
| 12 | People / HR | `hr` | `hr` | `/people` | Implemented |
| 13 | Documents | `documents` | `documents` | `/documents` | Implemented |
| 14 | Messaging | `messaging` | `messaging` | `/messaging` | Implemented |
| 15 | Marketing | `marketing` | `marketing` | `/marketing` | Implemented |
| 16 | Workspace | `workspace` | `workspace` | `/workspace` | Implemented |
| 17 | Help Desk | `helpdesk` | `helpdesk` | `/helpdesk` | Implemented |
| 18 | Reports | `reports` | `reports` | `/reports` | Implemented |
| 19 | Settings | `settings` | `settings` | `/settings` | Implemented |

### 5.3 Architecture summary

```
Blazor WebAssembly client
        │ HTTPS / JSON
        ▼
ASP.NET Core Web API (minimal APIs, JWT)
        │
        ├── Core (identity, access, audit, dispatcher, dashboard)
        ├── Modules (Properties, CRM, Customers, Sales, Accounting, Procurement, Inventory, Investment, Budgeting, Assets, HR, Documents, Messaging, Marketing, Workspace, Help Desk, Reports, Settings)
        ├── Infrastructure (EF Core, Dapper, migrations, seeding, interceptors)
        └── SQL Server (schemas: core, audit, prop, crm, crx, sor, acc, prc, inv, ivs, bud, ast, hr, documents, messaging, marketing, workspace, helpdesk, reports, settings)
```

- **Vertical slices**: each feature contains its command/query, validator, handler and DTOs.
- **In-house dispatcher**: logging → module/permission authorisation → FluentValidation →
  handler → performance warning. No MediatR.
- **EF Core for writes and transactional reads; Dapper for cross-module read models.**
- **Manual mapping**: no AutoMapper.
- **Outbox table** for domain events emitted inside transactions.
- **Audit interceptor** writes an append-only, hash-chained row for every change.
- **Architecture tests** enforce dependency direction, absence of repositories and module
  endpoint registration.

### 5.4 Deployment model

| Component | Phase 1 |
|---|---|
| API | ASP.NET Core, .NET 10, Kestrel; one process |
| Client | Blazor WebAssembly static assets |
| Database | SQL Server (LocalDB in development) |
| Authentication | JWT bearer, HS256, configurable issuer/audience/key/expiry |
| API documentation | OpenAPI + Scalar |
| Logging | Serilog structured logs |
| Hosting | Single organisation; reverse proxy/TLS at the edge for production |

### 5.5 Configuration model

| Setting | Storage | Effect |
|---|---|---|
| Product name, short name, tagline | `core.AppProfile` | Shell heading, login, browser title |
| Primary and accent colours | `core.AppProfile` | Runtime CSS variables |
| Support email, locale, time zone, fiscal-year start | `core.AppProfile` | Display and future date logic |
| Explicit module assignment required | `core.AppProfile` | Whether a user with no grants sees nothing |
| Roles and role bundles | `core.Roles`, `core.RolePermissions`, `core.RoleModules` | Baseline access |
| Direct user permissions and module grants | `core.UserPermissions`, `core.UserModules` | Additions and explicit allows/denies |
| JWT and database connection | API configuration | Environment-specific |

---

## 6. Functional requirements

### 6.0 Requirement conventions

- **Priority**: Must (release-blocking), Should (important), Could (desirable).
- **Status**: Implemented, Partial, Planned.
- Each requirement is testable and has a stable identifier.

### 6.1 Platform foundation (`core`)

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-CORE-001 | A user signs in with email and password and receives a JWT access token. | Must | Implemented |
| FR-CORE-002 | Invalid credentials return a generic failure without revealing whether the email exists. | Must | Implemented |
| FR-CORE-003 | The client restores the session from stored credentials and redirects unauthenticated users to sign-in. | Must | Implemented |
| FR-CORE-004 | The shell displays the configured product name, short name, tagline and brand colours. | Must | Implemented |
| FR-CORE-005 | The signed-in user can retrieve their profile, roles, permissions and effective modules. | Must | Implemented |
| FR-CORE-006 | Navigation is generated from the user's effective module list, not from the full catalogue. | Must | Implemented |
| FR-CORE-007 | The dashboard shows inventory, pipeline, sales and access summaries appropriate to the user's modules. | Should | Implemented |
| FR-CORE-008 | The application profile can be edited at runtime without a rebuild. | Must | Implemented |
| FR-CORE-009 | A System Administrator can list, search and paginate users. | Must | Implemented |
| FR-CORE-010 | A System Administrator can create a user with one or more roles and an explicit module allow-list. | Must | Implemented |
| FR-CORE-011 | A System Administrator can assign direct permissions and module grants/denies to an existing user. | Must | Implemented |
| FR-CORE-012 | Roles can be listed, inspected and created with permission and module bundles. | Must | Implemented |
| FR-CORE-013 | The permission and module catalogues are available to the client for administration. | Must | Implemented |
| FR-CORE-014 | The audit trail can be filtered, paginated and exported, and its hash chain verified. | Must | Implemented |
| FR-CORE-015 | A user can sign out and the client clears session state. | Must | Implemented |
| FR-CORE-016 | Health and readiness endpoints report service and database status. | Should | Implemented |
| FR-CORE-017 | Unhandled errors return RFC 7807 problem details without leaking internals. | Must | Implemented |

### 6.2 Access control

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-ACL-001 | Effective permissions are the union of role permissions and direct user permissions. | Must | Implemented |
| FR-ACL-002 | An explicit deny on a permission overrides any grant. | Must | Implemented |
| FR-ACL-003 | Effective modules are role modules unless the user has explicit module rows, in which case explicit allows and denies form an allow-list. | Must | Implemented |
| FR-ACL-004 | Every module endpoint requires both a module and a permission; a missing grant returns 403. | Must | Implemented |
| FR-ACL-005 | The client hides modules that the user cannot access. | Must | Implemented |
| FR-ACL-006 | A user can hold multiple roles and multiple direct permissions simultaneously. | Must | Implemented |
| FR-ACL-007 | Sensitive customer fields are masked unless the caller holds the sensitive-read permission. | Must | Implemented |
| FR-ACL-008 | Access changes are audited with actor, before/after values and timestamp. | Must | Implemented |
| FR-ACL-009 | The system supports explicit grant expiry (data model prepared; UI not yet exposed). | Could | Partial |
| FR-ACL-010 | A user with no module assignment and explicit assignment required sees an empty workspace. | Must | Implemented |

### 6.3 Properties (`properties`)

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-PRP-001 | Create and list developments with code, name, city, region, description and coordinates. | Must | Implemented |
| FR-PRP-002 | Maintain phases and blocks under a development. | Should | Implemented (data model) |
| FR-PRP-003 | Create and list plots with plot number, type, area, price, currency, facing and development. | Must | Implemented |
| FR-PRP-004 | Store plot geometry (GeoJSON) and centroid coordinates for mapping. | Should | Implemented |
| FR-PRP-005 | Plot status follows Available → Reserved → Sold/Allocated → Handed Over, with Blocked and Withdrawn branches. | Must | Implemented |
| FR-PRP-006 | Every plot status transition records from, to, actor, time and reason. | Must | Implemented |
| FR-PRP-007 | Reserve an available plot for a named customer with a deposit and a hold window. | Must | Implemented |
| FR-PRP-008 | Extend or cancel a reservation; expiry releases the plot automatically. | Must | Implemented |
| FR-PRP-009 | Update a plot's price with permission and audit. | Should | Implemented |
| FR-PRP-010 | Query plots by development, status and search text with pagination. | Must | Implemented |
| FR-PRP-011 | Prevent a plot being sold unless it is reserved or allocated. | Must | Implemented |

### 6.4 CRM (`crm`)

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-CRM-001 | Capture leads with name, contact, source, interest, budget range and marketing consent. | Must | Implemented |
| FR-CRM-002 | A lead requires at least one name and at least one contact channel. | Must | Implemented |
| FR-CRM-003 | Lead status follows New → Contacted → Qualified → Visit Scheduled → Negotiation → Won/Lost, with Merged. | Must | Implemented |
| FR-CRM-004 | Moving a lead to Lost requires a reason; terminal leads cannot change status without reopening. | Must | Implemented |
| FR-CRM-005 | Log activities of type call, email, meeting, site visit, task or note with subject, notes and due date. | Must | Implemented |
| FR-CRM-006 | Complete an activity and retain its completion timestamp. | Must | Implemented |
| FR-CRM-007 | Convert a lead to a customer idempotently; repeat conversion returns the same customer. | Must | Implemented |
| FR-CRM-008 | Maintain opportunities with stage, amount, currency, probability and expected close date. | Should | Implemented |
| FR-CRM-009 | View lead detail with its activity timeline. | Must | Implemented |
| FR-CRM-010 | Pipeline summaries appear on the dashboard. | Should | Implemented |

### 6.5 Customers (`customers`)

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-CRX-001 | Create individual, company, joint or trust customers with a generated customer number. | Must | Implemented |
| FR-CRX-002 | A customer requires at least one contact channel and a country. | Must | Implemented |
| FR-CRX-003 | Maintain contact, address, profile, compliance and preference details. | Must | Implemented |
| FR-CRX-004 | Customer lifecycle: Onboarding, Active, Suspended, Closed, Blacklisted; blacklisting requires a reason. | Must | Implemented |
| FR-CRX-005 | Record KYC documents by type with issue/expiry dates and evidence reference. | Must | Implemented |
| FR-CRX-006 | Verify or reject KYC documents; rejection requires a reason. | Must | Implemented |
| FR-CRX-007 | Derive the customer KYC status from document evidence. | Must | Implemented |
| FR-CRX-008 | Log interactions across call, email, meeting, SMS, WhatsApp, walk-in, portal and letter. | Must | Implemented |
| FR-CRX-009 | Provide a 360° view combining profile, KYC, interactions, CRM leads and property reservations. | Must | Implemented |
| FR-CRX-010 | Encrypt identification numbers and BVN at rest with AES-256-GCM. | Must | Implemented |
| FR-CRX-011 | Mask identification numbers, BVN and tax identifiers in responses and audit payloads unless authorised. | Must | Implemented |
| FR-CRX-012 | Search and filter customers by status, KYC status, risk and free text with pagination. | Must | Implemented |
| FR-CRX-013 | Show customer summary counts for the dashboard. | Should | Implemented |
| FR-CRX-014 | Support merging duplicate customers with an audit trail. | Could | Planned |

### 6.6 Sales / Revenue Operations (`sales`)

Sales owns the commercial agreement after CRM: the priced offer, the binding contract, the
collection schedule, the cash recorded against it, discount decisions and performance targets.
It reads inventory, customers and users across module boundaries without taking an assembly
dependency on them.

#### 6.6.1 Sales dashboard

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-SOR-001 | Show contracted value, collected amount, outstanding balance and average contract value. | Must | Implemented |
| FR-SOR-002 | Show contract counts by status and contracted value by month. | Must | Implemented |
| FR-SOR-003 | Show target attainment for the current period. | Must | Implemented |
| FR-SOR-004 | Show a sales-rep leaderboard ranked by contract count and value. | Should | Implemented |
| FR-SOR-005 | Show top developments by contract count and value. | Should | Implemented |
| FR-SOR-006 | Flag count and value of overdue instalments. | Must | Implemented |
| FR-SOR-007 | Dashboard data respects the caller's module access. | Must | Implemented |

#### 6.6.2 Quotations

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-SOR-010 | Create a quote for a customer or lead, a development and an optional plot. | Must | Implemented |
| FR-SOR-011 | Generate a quote number in the form `QUO-YYYY-####`. | Must | Implemented |
| FR-SOR-012 | Support line types Plot, Unit, Service, Fee and Discount with quantity, unit price, discount % and tax. | Must | Implemented |
| FR-SOR-013 | Calculate line totals and header subtotal, discount, tax and total consistently. | Must | Implemented |
| FR-SOR-014 | Default the plot line from the selected plot's current price when no lines are supplied. | Should | Implemented |
| FR-SOR-015 | Quote validity is 1–120 days; expiry is evaluated against the current date. | Must | Implemented |
| FR-SOR-016 | Quote lifecycle: Draft → Sent → Accepted / Rejected / Expired; accepted → Converted. | Must | Implemented |
| FR-SOR-017 | Only a draft quote is editable. | Must | Implemented |
| FR-SOR-018 | Sending requires at least one line and an unexpired quote. | Must | Implemented |
| FR-SOR-019 | Accepting requires a sent, unexpired quote. | Must | Implemented |
| FR-SOR-020 | Rejecting a draft or sent quote records a reason. | Must | Implemented |
| FR-SOR-021 | Convert an accepted quote into a draft contract, carrying customer, development, plot, lines, totals and rep. | Must | Implemented |
| FR-SOR-022 | List quotes by status and search text with pagination. | Must | Implemented |
| FR-SOR-023 | View quote detail with lines and party names. | Must | Implemented |
| FR-SOR-024 | Record the sales representative on every quote. | Should | Implemented |
| FR-SOR-025 | A quote cannot reference a plot from a different development. | Must | Implemented |
| FR-SOR-026 | A quote cannot have a negative total. | Must | Implemented |
| FR-SOR-027 | PDF generation and delivery tracking. | Should | Planned |

#### 6.6.3 Contracts

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-SOR-030 | Create a contract for a customer, development and optional plot, with type, value, discount, tax, deposit and terms. | Must | Implemented |
| FR-SOR-031 | Generate a contract number in the form `CTR-YYYY-####`. | Must | Implemented |
| FR-SOR-032 | Contract types: Plot Sale, Unit Sale, Off-Plan, Resale, Lease-to-Own. | Must | Implemented |
| FR-SOR-033 | Contract lifecycle: Draft → Pending Approval → Active → Completed, with Suspended and Cancelled branches. | Must | Implemented |
| FR-SOR-034 | A plot may have only one live contract (Draft, Pending Approval, Active or Suspended). | Must | Implemented |
| FR-SOR-035 | Only a draft contract is editable; edits after activation require an amendment (planned). | Must | Implemented (edits) / Planned (amendments) |
| FR-SOR-036 | Submission requires at least one line. | Must | Implemented |
| FR-SOR-037 | Activation requires at least one line and activates draft payment plans. | Must | Implemented |
| FR-SOR-038 | Activation marks the plot Sold and returns the plot to market if a live contract is cancelled. | Must | Implemented |
| FR-SOR-039 | Suspend an active contract with a reason; resume a suspended contract. | Must | Implemented |
| FR-SOR-040 | Cancel a contract with a reason and supersede active or draft payment plans. | Must | Implemented |
| FR-SOR-041 | Complete an active contract and complete its active payment plans. | Must | Implemented |
| FR-SOR-042 | Record a deposit at or above the contractual deposit; reject duplicate or short deposits. | Must | Implemented |
| FR-SOR-043 | List contracts by status and search text with pagination. | Must | Implemented |
| FR-SOR-044 | View contract detail with lines, payment plan, instalments and financial summary. | Must | Implemented |
| FR-SOR-045 | A contract cannot reference a plot from a different development. | Must | Implemented |
| FR-SOR-046 | Contract value must be positive; discount and tax cannot be negative; deposit cannot exceed value. | Must | Implemented |
| FR-SOR-047 | Contract generation from an approved template, e-signature and immutable signed copy. | Should | Planned |
| FR-SOR-048 | Contract amendment workflow preserving history. | Should | Planned |
| FR-SOR-049 | Title transfer and handover coordination. | Should | Planned |

#### 6.6.4 Payment plans and instalments

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-SOR-060 | Create a payment plan from a contract value, deposit, instalment count, frequency, start date, escalation and grace period. | Must | Implemented |
| FR-SOR-061 | Preview a schedule before saving it. | Must | Implemented |
| FR-SOR-062 | Frequencies: Monthly, Quarterly, Bi-Annual, Annual; custom schedules are rejected. | Must | Implemented |
| FR-SOR-063 | Instalment count is 1–240; deposit is at least zero and below contract value; first due date is not before the contract date. | Must | Implemented |
| FR-SOR-064 | Escalation is 0–100%; grace period is 0–30 days. | Must | Implemented |
| FR-SOR-065 | Schedule amounts sum exactly to the financed amount; the final instalment absorbs rounding. | Must | Implemented |
| FR-SOR-066 | Multiple plan versions may exist; the latest non-superseded plan is current. | Must | Implemented |
| FR-SOR-067 | Instalment status is derived: Pending, Due, Part Paid, Paid, Overdue, Waived, Cancelled. | Must | Implemented |
| FR-SOR-068 | Record a payment against an instalment with amount, reference, method and actor. | Must | Implemented |
| FR-SOR-069 | A payment cannot exceed the outstanding balance and cannot be recorded against a paid, waived or cancelled instalment. | Must | Implemented |
| FR-SOR-070 | Each payment is stored as an individual receipt line with timestamp and recorder. | Must | Implemented |
| FR-SOR-071 | Overdue is recalculated when the schedule is read and when a payment is recorded. | Should | Implemented |
| FR-SOR-072 | Waive an instalment with a note. | Should | Implemented (domain) |
| FR-SOR-073 | Late-fee application and waiver workflow. | Could | Planned |
| FR-SOR-074 | Invoice generation per instalment, idempotent and linked to accounting. | Must | Planned |
| FR-SOR-075 | Payment reminders and dunning. | Should | Planned |

#### 6.6.5 Sales targets

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-SOR-080 | Create a target for a period label, start and end date, scope, amount, units and currency. | Must | Implemented |
| FR-SOR-081 | Scopes: Rep, Team, Branch, Development. | Must | Implemented |
| FR-SOR-082 | Rep and Development scopes require a scope reference. | Must | Implemented |
| FR-SOR-083 | Target amounts and units cannot be negative; period end must be after start. | Must | Implemented |
| FR-SOR-084 | List, update and delete targets with pagination. | Must | Implemented |
| FR-SOR-085 | Show attainment against the target covering the current date. | Must | Implemented |
| FR-SOR-086 | Achievement basis is contracted value; a collected-value option is configurable in a later phase. | Should | Partial |

#### 6.6.6 Discount requests

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-SOR-090 | Request a percentage or amount discount against a quote or contract with a mandatory reason. | Must | Implemented |
| FR-SOR-091 | Percentage discounts cannot exceed 100%; amount discounts must be positive. | Must | Implemented |
| FR-SOR-092 | Request lifecycle: Pending → Approved / Rejected / Cancelled. | Must | Implemented |
| FR-SOR-093 | Only a pending request can be approved or rejected; the decision records actor, time and notes. | Must | Implemented |
| FR-SOR-094 | List requests by status with pagination. | Must | Implemented |
| FR-SOR-095 | Route requests by threshold and role (e.g. ≤5% Sales Manager, ≤10% Sales Director, >10% CFO). | Should | Planned |
| FR-SOR-096 | Apply an approved discount to the quote/contract total automatically. | Should | Partial (record only) |

#### 6.6.7 Cross-module lookups

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-SOR-100 | Search customers for quote/contract selection with a bounded limit. | Must | Implemented |
| FR-SOR-101 | List developments and plots for selection, filtered by development. | Must | Implemented |
| FR-SOR-102 | List users who can act as sales representatives. | Must | Implemented |
| FR-SOR-103 | Lookups require the `sales.lookups.read` permission and return only the fields needed by the UI. | Must | Implemented |

### 6.7 Accounting (`accounting`)

Accounting owns the ledger and receivables: a chart of accounts, double-entry journals, sales
invoices, receipts and trial balance. It reads customers across the module boundary through a
lookup and never references the Sales assembly.

#### 6.7.1 Chart of accounts and journals

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-ACC-001 | Maintain a chart of accounts with code, name, type, parent, postable flag and active flag. | Must | Implemented |
| FR-ACC-002 | Account codes are unique and stable; header accounts cannot receive postings. | Must | Implemented |
| FR-ACC-003 | Create balanced double-entry journals with at least two lines. | Must | Implemented |
| FR-ACC-004 | A journal posts only when total debits equal total credits. | Must | Implemented |
| FR-ACC-005 | Journal lifecycle is Draft → Posted; a posted journal cannot be edited. | Must | Implemented |
| FR-ACC-006 | Generate journal numbers automatically and keep them gap-free. | Must | Implemented |
| FR-ACC-007 | Trial balance is derived from posted journal lines and balances to zero. | Must | Implemented |

#### 6.7.2 Invoices and receipts

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-ACC-020 | Create a sales invoice with priced lines, tax, terms and due date. | Must | Implemented |
| FR-ACC-021 | Invoice lifecycle is Draft → Issued → Void; display status is derived from amounts and dates. | Must | Implemented |
| FR-ACC-022 | Issuing an invoice posts receivables, revenue and VAT to the ledger. | Must | Implemented |
| FR-ACC-023 | Voiding reverses the posting and is blocked once a payment is recorded. | Must | Implemented |
| FR-ACC-024 | Record receipts against an invoice with method, reference and notes. | Must | Implemented |
| FR-ACC-025 | A receipt cannot exceed the outstanding balance and posts cash/bank against receivables. | Must | Implemented |
| FR-ACC-026 | Dashboard shows receivables, overdue, cash and invoiced totals, revenue by month and aging, each chart toggling bar/line. | Should | Implemented |
| FR-ACC-027 | Credit notes, period close and multi-currency ledger. | Should | Planned |

### 6.8 Procurement (`procurement`)

Procurement owns the supplier relationship and the purchase-to-receipt flow: the vendor master,
purchase orders, goods receipts and committed-spend reporting. It is self-contained and reads no
other module's assembly.

#### 6.8.1 Vendors

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-PRC-001 | Maintain a vendor master with a generated `VEN-####` number, name, category and status. | Must | Implemented |
| FR-PRC-002 | Categories: Contractor, Materials, Professional, Logistics, Utilities, Other. | Must | Implemented |
| FR-PRC-003 | Status: Active, On Hold, Inactive; inactive vendors cannot receive new orders. | Must | Implemented |
| FR-PRC-004 | Store contact name, email, phone, tax ID, address and notes. | Should | Implemented |
| FR-PRC-005 | List vendors with search and category/status filters and pagination. | Must | Implemented |

#### 6.8.2 Purchase orders and receipts

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-PRC-020 | Create a purchase order for a vendor with dated, priced lines and tax. | Must | Implemented |
| FR-PRC-021 | Generate order numbers in the form `PO-YYYY-####`. | Must | Implemented |
| FR-PRC-022 | Order lifecycle is Draft → Issued → Cancelled; issuing stamps actor and time and freezes the draft. | Must | Implemented |
| FR-PRC-023 | The expected date cannot precede the order date; lines require a description and positive quantity. | Must | Implemented |
| FR-PRC-024 | Record a goods receipt (`GRN-YYYY-####`) against order lines. | Must | Implemented |
| FR-PRC-025 | A receipt cannot exceed the ordered quantity and cannot target a cancelled order. | Must | Implemented |
| FR-PRC-026 | Display status is derived: Draft, Issued, Partially Received, Received, Overdue, Cancelled. | Must | Implemented |
| FR-PRC-027 | Cancellation requires a reason and is blocked once goods have been received. | Must | Implemented |
| FR-PRC-028 | Dashboard shows committed spend, received value, month spend, open orders and active vendors, with bar/line charts. | Should | Implemented |
| FR-PRC-029 | RFQs, purchase requisitions, supplier invoices and three-way matching. | Should | Planned |

### 6.9 Inventory (`inventory`)

Inventory owns the physical stock position: the store and item masters, the signed movement
ledger, inter-store transfers, stock counts and low-stock reporting. It is self-contained and
reads no other module's assembly.

#### 6.9.1 Stores and items

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-INV-001 | Maintain a store master with a generated `STR-####` number, name, kind and status. | Must | Implemented |
| FR-INV-002 | Store kinds: Main, Site, Transit, Other; status: Active, Inactive. | Must | Implemented |
| FR-INV-003 | Store location and notes are optional; the store number is immutable after creation. | Should | Implemented |
| FR-INV-004 | Maintain an item master with a generated `ITM-####` code, name, category, unit, reorder level, unit cost and status. | Must | Implemented |
| FR-INV-005 | Categories: Materials, Equipment, Consumables, Tools, Other; units: Each, Bag, Tonne, Kilogram, Litre, Metre, Box, Roll. | Must | Implemented |
| FR-INV-006 | Reorder level and unit cost cannot be negative; list items with search and category/status/low-stock filters. | Must | Implemented |
| FR-INV-007 | Derive on-hand quantity and stock value per item across stores and per store across items. | Must | Implemented |
| FR-INV-008 | Flag an item as low stock when total on-hand is at or below its reorder level. | Must | Implemented |

#### 6.9.2 Movements, transfers and counts

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-INV-020 | Record stock movements (`MOV-YYYY-####`) of type Receipt, Issue, TransferIn, TransferOut or Adjustment. | Must | Implemented |
| FR-INV-021 | Movement quantities are signed: receipts and transfer-ins are positive, issues and transfer-outs are negative, adjustments keep their sign. | Must | Implemented |
| FR-INV-022 | Reject zero quantities, direction/type mismatches and issues or transfers that would overdraw the source store. | Must | Implemented |
| FR-INV-023 | Create a stock transfer (`TRF-YYYY-####`) between two different stores with one or more item lines. | Must | Implemented |
| FR-INV-024 | Transfer lifecycle is Draft → Completed/Cancelled; completing posts a paired outbound and inbound movement for every line. | Must | Implemented |
| FR-INV-025 | Create a stock count (`CNT-YYYY-####`) for a store, snapshotting system quantities when the count is created. | Must | Implemented |
| FR-INV-026 | Count lifecycle is Draft → Completed/Cancelled; completing posts one adjustment movement per non-zero variance. | Must | Implemented |
| FR-INV-027 | Counted quantities cannot be negative and at least one line is required. | Must | Implemented |
| FR-INV-028 | Dashboard shows stock value, low-stock count, movements this month, active stores, value by category, movements by month, low-stock items and recent movements, with bar/line charts. | Should | Implemented |
| FR-INV-029 | Barcode/QR scanning, automatic reorder suggestions, requisitions, bin/lot and serial tracking. | Should | Planned |

### 6.10 Investment (`investment`)

Investment owns the fund desk: investor and vehicle masters, commitments, capital calls,
distributions and the fund dashboard. It is self-contained and reads no other module's assembly.

#### 6.10.1 Investors and vehicles

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-IVS-001 | Maintain an investor master with a generated `IVR-####` number, name, type, status, email, phone, country and notes. | Must | Implemented |
| FR-IVS-002 | Investor types: Individual, Corporate, Institutional, Trust; status: Active, Inactive. | Must | Implemented |
| FR-IVS-003 | Derive each investor's commitment count and committed capital across vehicles. | Should | Implemented |
| FR-IVS-004 | Maintain an investment vehicle with a generated `IVS-YYYY-####` number, name, asset class, target amount, currency, dates and status. | Must | Implemented |
| FR-IVS-005 | Vehicle lifecycle: Draft → Open → Closed → Completed, with cancellation from a non-terminal state. | Must | Implemented |
| FR-IVS-006 | Derive committed capital, remaining target, capital called and distributions paid per vehicle. | Must | Implemented |
| FR-IVS-007 | Reject a target amount at or below zero; list investors and vehicles with search and type/status filters. | Must | Implemented |

#### 6.10.2 Commitments, calls and distributions

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-IVS-020 | Record a commitment (`CMT-YYYY-####`) from an active investor to an Open vehicle, with amount, committed date and notes. | Must | Implemented |
| FR-IVS-021 | A commitment can never exceed the vehicle's remaining target; the handler validates it at creation. | Must | Implemented |
| FR-IVS-022 | Commitment lifecycle: Active → Withdrawn/Completed; withdrawal is blocked once capital has been called. | Must | Implemented |
| FR-IVS-023 | Create a capital call (`CAL-YYYY-####`) against an Open vehicle with amount, due date and purpose. | Must | Implemented |
| FR-IVS-024 | Allocate a call pro-rata across active commitments, with the final line absorbing rounding; the sum of lines must equal the call amount. | Must | Implemented |
| FR-IVS-025 | Call lifecycle: Draft → Issued → Settled, with cancellation allowed before settlement. | Must | Implemented |
| FR-IVS-026 | Create a distribution (`DST-YYYY-####`) of type Income, Capital or Exit for an Open or Closed vehicle. | Must | Implemented |
| FR-IVS-027 | Allocate a distribution pro-rata across active commitments, rounding on the final line. | Must | Implemented |
| FR-IVS-028 | Distribution lifecycle: Draft → Approved → Paid, with cancellation allowed before payment. | Must | Implemented |
| FR-IVS-029 | Dashboard shows committed capital, capital called, distributions paid, active investors, committed capital by vehicle, calls by month, recent calls and recent distributions, with bar/line charts. | Should | Implemented |
| FR-IVS-030 | Fund performance/IRR, NAV and valuation schedules, investor statements, portal access, commitment transfers and waterfall policies. | Should | Planned |

### 6.11 Budgeting (`budgeting`)

Budgeting owns the planning desk: fiscal-year budgets by general-ledger account, approval and
activation, and variance against posted Accounting journals. Actuals are read through a Dapper
directory, so the module never references the Accounting assembly.

#### 6.11.1 Budgets and lines

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-BUD-001 | Maintain a budget with a generated `BUD-YYYY-####` number, name, fiscal year, scope, scope name, currency, notes and status. | Must | Implemented |
| FR-BUD-002 | Scopes: Company, Development, Department, Project; fiscal year must fall between 2000 and 2100. | Must | Implemented |
| FR-BUD-003 | Budget lifecycle: Draft → Approved → Active → Closed, with cancellation allowed from Draft, Approved or Active. | Must | Implemented |
| FR-BUD-004 | Add lines that link one general-ledger account to a planned amount and a type of Revenue, Expense or Capital. | Must | Implemented |
| FR-BUD-005 | Reject duplicate accounts within a budget and planned amounts at or below zero. | Must | Implemented |
| FR-BUD-006 | Lines and header can only be changed while the budget is Draft. | Must | Implemented |
| FR-BUD-007 | Approval requires at least one line. | Must | Implemented |
| FR-BUD-008 | List budgets with search and fiscal-year, status and scope filters; show planned spend, actual spend and variance per budget. | Must | Implemented |
| FR-BUD-009 | Provide postable general-ledger account options from Accounting for line entry. | Must | Implemented |

#### 6.11.2 Actuals and variance

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-BUD-020 | Derive actuals from posted Accounting journals: revenue is credit less debit; expense and capital are debit less credit. | Must | Implemented |
| FR-BUD-021 | Variance is actual less planned. Revenue is favourable at or above plan; expense and capital are favourable at or below plan. | Must | Implemented |
| FR-BUD-022 | Dashboard shows planned revenue, planned expense and capital, actual spend, planned and actual surplus, and net variance. | Should | Implemented |
| FR-BUD-023 | Charts show planned amount by type and actual spend by month, each toggling between bar and line. | Should | Implemented |
| FR-BUD-024 | Show recent budgets and the largest unfavourable active-budget lines. | Should | Implemented |
| FR-BUD-025 | Rolling forecasts, driver-based and zero-based budgeting, multi-year plans, commitment control, spreadsheet import/export and amendment history. | Should | Planned |

### 6.12 Assets (`assets`)

Assets owns the fixed-asset register: what the organisation owns, what it is worth after
straight-line depreciation, what maintenance is due and when an asset was retired. Depreciation
is derived from the register, never posted or stored as an editable balance.

#### 6.12.1 Register and depreciation

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-AST-001 | Maintain an asset with a generated `AST-YYYY-####` number (sequenced by purchase year), name, category, location, custodian, serial number, purchase date, cost, currency, useful life, salvage value, status and notes. | Must | Implemented |
| FR-AST-002 | Categories: Land, Buildings, Plant, Vehicles, Equipment, Furniture, ItEquipment, Other. | Must | Implemented |
| FR-AST-003 | Asset state: In service ⇄ Under maintenance → Disposed; a disposed asset can no longer be edited or receive maintenance. | Must | Implemented |
| FR-AST-004 | Reject non-positive cost, useful life outside 1–80 years, negative salvage and salvage at or above cost. | Must | Implemented |
| FR-AST-005 | Derive straight-line depreciation: monthly charge = (cost − salvage) ÷ (useful life × 12), with accumulated depreciation capped at the depreciable base. | Must | Implemented |
| FR-AST-006 | Derive accumulated depreciation and net book value at the current date; never store them as editable fields. | Must | Implemented |
| FR-AST-007 | List assets with search and category and status filters, showing cost, net book value, open maintenance and the next maintenance date. | Must | Implemented |
| FR-AST-008 | Show a detail view with depreciation figures, maintenance history and disposal evidence. | Should | Implemented |
| FR-AST-009 | Disposal records optional proceeds and a mandatory reason, writes off the remaining book value and is blocked while maintenance is open. | Must | Implemented |
| FR-AST-010 | Component accounting, revaluation, impairment review and depreciation posting to the general ledger. | Should | Planned |

#### 6.12.2 Maintenance

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-AST-020 | Schedule a maintenance job per asset with description, type (Preventive, Corrective, Inspection), scheduled date, vendor, estimated cost and notes. | Must | Implemented |
| FR-AST-021 | Job lifecycle: Scheduled → In progress → Completed, with cancellation allowed from Scheduled or In progress. | Must | Implemented |
| FR-AST-022 | Only a scheduled job can be edited or started; completion records the completion date, final cost, vendor and notes. | Must | Implemented |
| FR-AST-023 | Starting a job moves the asset to Under maintenance; completing or cancelling the last open job returns it to In service. | Must | Implemented |
| FR-AST-024 | List maintenance across assets with search and status filters, showing due date, cost, asset and status. | Must | Implemented |
| FR-AST-025 | Dashboard shows total cost, net book value, accumulated depreciation and open maintenance, cost by category, maintenance spend by month, recent additions and upcoming jobs. | Should | Implemented |
| FR-AST-026 | Work orders with parts and labour, downtime tracking, recurring schedules and meter-based servicing. | Could | Planned |

### 6.13 People / HR (`hr`)

People / HR owns the employment record: who works for the organisation, in which department, what
they are entitled to, when they are on leave, what time they have worked and what the current
month costs before statutory deductions. Payroll figures are derived from the employee record and
approved leave, never stored as editable balances.

#### 6.13.1 Departments and employees

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-HR-001 | Maintain departments with a unique upper-case code, name, description and active flag. | Must | Implemented |
| FR-HR-002 | Maintain an employee with a generated `EMP-####` number, first and last name, optional email, phone and notes, job title, department, employment type (Permanent, Contract, PartTime, Intern, Consultant), hire date, base salary, housing and transport allowances, currency and annual leave entitlement. | Must | Implemented |
| FR-HR-003 | Reject a missing name, job title, hire date or department, a non-positive base salary, negative allowances, leave entitlement outside 0–60 days and a duplicate email. | Must | Implemented |
| FR-HR-004 | Employee lifecycle: Active ⇄ Suspended → Exited. An exited employee keeps their history but can no longer be edited, suspended, resumed, given leave or given a timesheet. | Must | Implemented |
| FR-HR-005 | Exit records an exit date on or after the hire date and a mandatory reason. | Must | Implemented |
| FR-HR-006 | List employees with search and department and status filters, showing role, department, derived monthly gross, status and a detail action. | Must | Implemented |
| FR-HR-007 | Employee detail shows status, employment, hire date, contact details, salary components, derived monthly gross, leave entitlement, leave taken and leave remaining, plus leave and timesheet history. | Must | Implemented |
| FR-HR-008 | Recruitment, appraisal, training and benefit administration workflows. | Could | Planned |

#### 6.13.2 Leave

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-HR-020 | Request leave for an employee with a type (Annual, Sick, Maternity, Paternity, Unpaid, Compassionate, Study), start and end date, and a mandatory reason. | Must | Implemented |
| FR-HR-021 | Count leave in Monday-to-Friday working days, require at least one working day, and reject a start before the hire date. | Must | Implemented |
| FR-HR-022 | Leave lifecycle: Pending → Approved or Rejected; Pending or Approved → Cancelled; decisions record the decision time and an optional note, rejection requires a note, and the audit trail records who decided. | Must | Implemented |
| FR-HR-023 | Only approved annual leave counts towards leave taken and remaining for the leave year. | Must | Implemented |
| FR-HR-024 | List leave across employees with search and status filters, showing type, period, working days, status and the actions allowed by the user's permissions. | Must | Implemented |
| FR-HR-025 | Leave history is visible on the employee detail with a shortcut to request leave for that employee. | Should | Implemented |

#### 6.13.3 Timesheets

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-HR-040 | Log a timesheet for an employee with a period start and end, regular hours, overtime hours and optional notes. | Must | Implemented |
| FR-HR-041 | Reject a reversed period, a period before the hire date, regular hours outside 0–400, overtime outside 0–200 and a total of zero hours. | Must | Implemented |
| FR-HR-042 | Timesheet lifecycle: Draft → Submitted → Approved or Rejected. Only a draft can be edited; a rejected sheet is terminal. | Must | Implemented |
| FR-HR-043 | Submit records the submission time; approval or rejection requires the submitted state and rejection requires a note. | Must | Implemented |
| FR-HR-044 | List timesheets with search and status filters, showing period, regular and overtime hours, status and the actions allowed by the user's permissions. | Must | Implemented |

#### 6.13.4 Payroll preparation and dashboard

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-HR-060 | Derive monthly gross as base salary plus housing and transport allowances. | Must | Implemented |
| FR-HR-061 | Derive the unpaid deduction as gross ÷ working days in the month × unpaid working days in the month, using approved Unpaid leave that overlaps the month, capped at gross. | Must | Implemented |
| FR-HR-062 | Derive net payable as gross less the unpaid deduction; never store payroll totals. | Must | Implemented |
| FR-HR-063 | Show a payroll month (month and year selectors) with working days, headcount, gross, unpaid days, deductions and net payable, searchable by employee. | Must | Implemented |
| FR-HR-064 | Treat an employee as in payroll for a month when they have not exited or their exit date falls within that month. | Must | Implemented |
| FR-HR-065 | Dashboard shows headcount (active and suspended), monthly payroll, employees on leave today and open timesheets (draft and submitted), headcount by department, leave working days by month, recent leave and timesheets awaiting review. | Should | Implemented |
| FR-HR-066 | Statutory payroll filing, payslips, payment instructions, tax and statutory deductions, and general-ledger posting of payroll. | Should | Planned |
| FR-HR-067 | Roster, shift and attendance-device integration with overtime rules. | Could | Planned |

### 6.14 Documents (`documents`)

Documents owns the controlled document library: what documents exist, which revisions were
uploaded, who reviewed them and how long they must be kept. Files are stored in the database
with their metadata, and every review decision is recorded on the document.

#### 6.14.1 Library

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-DOC-001 | Register a controlled document with a generated `DOC-YYYY-####` number, title, category (Contract, Policy, Drawing, Permit, Report, Correspondence, Template, Other), description, owner, linked-to reference, confidentiality (Internal, Restricted, Confidential), retention review date, tags and notes. | Must | Implemented |
| FR-DOC-002 | Reject a missing title or owner, a title over 160 characters, an owner over 120, description or notes over 800, a linked reference over 160, tags over 300 and an invalid category or confidentiality. | Must | Implemented |
| FR-DOC-003 | Only a draft document can be edited; title, category, description, owner, linked reference, confidentiality, retention review date, tags and notes stay editable while draft. | Must | Implemented |
| FR-DOC-004 | List documents with search and category, status and confidentiality filters, showing document (title, number and owner), category with classification badge, status, version count and a view action. | Must | Implemented |
| FR-DOC-005 | Document detail shows status, classification, category, owner, linked reference, retention review date, version count, last update, latest decision note when present, and the version history. | Must | Implemented |
| FR-DOC-006 | Configurable approval routing beyond a single review decision and e-signature integration. | Could | Planned |

#### 6.14.2 Review workflow and archive

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-DOC-020 | Submit a draft document for review; submission requires at least one uploaded version and records the submitted time. | Must | Implemented |
| FR-DOC-021 | Approve an in-review document with an optional decision note; approval records the decision time and note. | Must | Implemented |
| FR-DOC-022 | Reject an in-review document with a mandatory reason of at most 300 characters; rejection returns the document to Draft, clears the submitted time and records the decision time and note. | Must | Implemented |
| FR-DOC-023 | Archive an approved document; an archived document cannot be edited, submitted, approved, rejected or archived again. | Must | Implemented |
| FR-DOC-024 | The detail modal offers only the actions allowed by the document's state and the user's permissions, and asks for confirmation before archiving. | Must | Implemented |
| FR-DOC-025 | The Archive tab lists archived documents with search and category filters, showing document, category, retention review date, version count and a view action. | Must | Implemented |

#### 6.14.3 Versions and files

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-DOC-040 | Upload a file revision using multipart form data with optional notes; store the real file bytes in the database together with file name, content type, size, a SHA-256 checksum, uploader and timestamp. | Must | Implemented |
| FR-DOC-041 | Number versions from the highest existing version plus one, reject an empty file or a file over 2 MB, and limit version notes to 300 characters. | Must | Implemented |
| FR-DOC-042 | Download a stored version as an attachment with its original file name and content type. | Must | Implemented |
| FR-DOC-043 | Block new versions on archived documents; adding a version to an approved or in-review document returns it to Draft and clears the previous submission and decision data. | Must | Implemented |
| FR-DOC-044 | Version history lists version number, file name, uploader, notes, size, upload date and a download action, newest first. | Must | Implemented |
| FR-DOC-045 | Configurable storage size cap, virus scanning and external object storage. | Could | Planned |

#### 6.14.4 Dashboard and access

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-DOC-060 | Dashboard shows total documents with total versions, in review, approved and retention due, where retention due counts non-archived documents whose retention review date falls within 90 days of today (including past dates). | Must | Implemented |
| FR-DOC-061 | Dashboard shows documents by category as a donut/bar/line chart and versions uploaded by month as a bar/line chart. | Should | Implemented |
| FR-DOC-062 | Dashboard shows recent documents and a retention watch list of up to five documents ordered by retention review date. | Should | Implemented |
| FR-DOC-063 | The UI has Overview, Library and Archive tabs; stat cards sit on one row, dashboard cards use two per row, the filter toolbar stays on one line and tables fit without horizontal scrolling. | Should | Implemented |
| FR-DOC-064 | Permissions are split per sub-area: `documents.documents.*` (read, create, update, submit, approve, reject, archive, download), `documents.versions.*` (read, create) and `documents.dashboard.read`. | Must | Implemented |
| FR-DOC-065 | E-signature, approval routing beyond a single review decision, retention destruction and external sharing links. | Could | Planned |

### 6.15 Messaging (`messaging`)

Messaging owns reusable message templates, the outbox and the delivery history. It composes and
tracks email, SMS and WhatsApp messages; live gateway dispatch is deferred, so delivery outcomes
are recorded by authorised users.

#### 6.15.1 Templates

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-MSG-001 | Create a reusable template with a unique code of at most 40 characters (upper-case letters, digits, `-` and `_`, stored upper case), a name of at most 120 characters, channel (Email, Sms or WhatsApp), subject (required for email, at most 160), body (at most 4000), description (at most 400) and an active flag; new templates are active. | Must | Implemented |
| FR-MSG-002 | Reject a duplicate template code and invalid code, name, channel, subject, body or description values; the code is immutable after creation. | Must | Implemented |
| FR-MSG-003 | Activate and deactivate a template from its detail modal; an inactive template cannot be used to compose a message. | Must | Implemented |
| FR-MSG-004 | List templates with search and channel and active filters showing template (name and code), channel, subject, status and a view action; the detail modal shows metadata and the full body and offers edit and activate/deactivate. | Must | Implemented |
| FR-MSG-005 | The template options lookup returns active templates with code, name, channel, subject and body for the compose form. | Must | Implemented |
| FR-MSG-006 | Template versioning, locale variants and per-channel approval of template content. | Could | Planned |

#### 6.15.2 Outbox and delivery tracking

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-MSG-020 | Compose a message with a generated `MSG-YYYY-####` number, channel, recipient name (at most 120), recipient address (at most 200), optional template, subject (required for email, at most 160), body (at most 4000), related-to reference (at most 160) and optional scheduled date; new messages start Queued. | Must | Implemented |
| FR-MSG-021 | Validate the recipient address for the channel: email format for Email, and 7–15 digits allowing a leading `+`, spaces, dashes and parentheses for Sms and WhatsApp. | Must | Implemented |
| FR-MSG-022 | Selecting a template on the compose form fills subject and body; on save the template must exist, be active and match the message channel. A blank subject or body falls back to the template value, and `{{name}}`, `{{recipient}}` and `{{reference}}` placeholders are rendered case-insensitively against the recipient name and related-to reference on the final subject and body. | Must | Implemented |
| FR-MSG-023 | Only a Queued message can be edited. | Must | Implemented |
| FR-MSG-024 | Mark a Queued message as sent or failed; marking failed requires a reason of at most 300 characters. Retry moves a Failed message back to Queued and clears the failure data; cancel is allowed from Queued or Failed with an optional reason of at most 300 characters. | Must | Implemented |
| FR-MSG-025 | Every status transition appends an immutable delivery event with status, note and timestamp; the message detail lists the events newest first. | Must | Implemented |
| FR-MSG-026 | List messages with search and channel and status filters showing message (recipient name, number and address), channel, status, last update and a view action; the detail modal shows status, delivery metadata, reasons, body and delivery history and offers only the actions allowed by the status and permissions. | Must | Implemented |
| FR-MSG-027 | Live gateway dispatch, delivery receipts/webhooks, bulk sends, inbox threading and attachments. | Could | Planned |

#### 6.15.3 Dashboard and access

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-MSG-040 | Dashboard shows total messages, queued, failed and templates (with total and active counts), a donut/bar/line split by channel, messages by month as a bar/line chart, recent messages and an open queue of queued and failed messages (failed first, then scheduled date, then creation). | Must | Implemented |
| FR-MSG-041 | The UI has Overview, Templates and Outbox tabs; stat cards sit on one row, dashboard cards use two per row, the filter toolbars stay on one line and tables fit without horizontal scrolling. | Should | Implemented |
| FR-MSG-042 | Permissions are split per sub-area: `messaging.templates.*` (read, create, update, activate), `messaging.messages.*` (read, create, update, send, fail, retry, cancel) and `messaging.dashboard.read`. | Must | Implemented |

### 6.16 Marketing (`marketing`)

Marketing owns audiences, campaigns, lifecycle evidence and attributed results. It plans and
tracks campaigns across channels and measures their output; live ad-platform publishing,
automation journeys and consent management are deferred.

#### 6.16.1 Audiences

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-MKT-001 | Create a marketing audience with a generated `AUD-####` code (next number after the highest existing code), name (at most 120 characters), segment (Customers, Leads, Investors, Owners or Mixed), description (at most 400) and estimated size (zero or more); new audiences are active. | Must | Implemented |
| FR-MKT-002 | Reject invalid code, name, segment, description or size values; an inactive audience cannot be attached to a campaign, and a missing audience reference is rejected. | Must | Implemented |
| FR-MKT-003 | Update an audience's name, segment, description and estimated size, and activate or deactivate it from its detail modal; list audiences with search and segment and active filters; the options lookup returns active audiences ordered by name. | Must | Implemented |
| FR-MKT-004 | Segments per contact, dynamic audience rules and consent capture per audience member. | Could | Planned |

#### 6.16.2 Campaigns and lifecycle

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-MKT-010 | Create a campaign with a generated `CMP-YYYY-####` number (next number for the year after the highest existing), name (at most 140), channel (Email, Sms, WhatsApp, Social, Event or Referral), objective (Awareness, LeadGeneration, Nurture, Retention or Launch), optional active audience, owner (at most 120), start and end dates (end on or after start), budget (zero or more), description and notes (at most 600 each); new campaigns start Draft with zero spend, leads, conversions and revenue. | Must | Implemented |
| FR-MKT-011 | Edit a campaign only while it is Draft or Scheduled; move it through Draft → Scheduled → Active → Completed. Scheduling is draft-only, starting is allowed from Draft or Scheduled, completing requires Active, and cancelling is allowed from Draft, Scheduled or Active with an optional reason of at most 300 characters (blank defaults to "Cancelled by user."); Completed and Cancelled are terminal. | Must | Implemented |
| FR-MKT-012 | Record schedule, start, complete and cancel timestamps, and surface them with the audience, dates, money, results and cancellation reason in campaign detail. | Must | Implemented |
| FR-MKT-013 | Record results only on Active or Completed campaigns: leads generated (zero or more), conversions (zero or more and not exceeding leads), attributed revenue (zero or more) and actual spend (zero or more). | Must | Implemented |
| FR-MKT-014 | List campaigns with search across number, name, owner, description and notes, plus channel and status filters, showing campaign, channel, status, attributed revenue and a view action; detail actions reflect the status and permissions. | Must | Implemented |
| FR-MKT-015 | Campaign templates, multi-channel scheduling/automation, A/B testing and external ad-platform publishing. | Could | Planned |

#### 6.16.3 Dashboard and access

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-MKT-040 | Dashboard shows total, active and completed campaigns, total and active audiences, total budget, total spend, leads generated, conversions and attributed revenue, a donut/bar/line split of campaigns by channel, campaign spend by month for the current year as a bar/line chart, recent campaigns (five most recently updated) and top campaigns by attributed revenue (five, positive revenue only). | Must | Implemented |
| FR-MKT-041 | The UI has Overview, Campaigns and Audiences tabs; stat cards sit on one row, dashboard cards use two per row, the filter toolbars stay on one line and tables fit without horizontal scrolling. | Should | Implemented |
| FR-MKT-042 | Permissions are split per sub-area: `marketing.audiences.*` (read, create, update, activate), `marketing.campaigns.*` (read, create, update, schedule, start, complete, cancel, results) and `marketing.dashboard.read`. | Must | Implemented |

### 6.17 Workspace (`workspace`)

Workspace owns delivery projects, their tasks, snags and site diaries. It gives estate managers
and project teams one register of work in flight; scheduling, cost integration, attachments,
variations and contractor workflows are deferred.

#### 6.17.1 Projects

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-WSP-001 | Create a project with a generated `PRJ-YYYY-####` number (next number for the year after the highest existing number with that year prefix), name (at most 140), site (at most 160), optional manager (at most 120), start and target end dates (target on or after start), budget (zero or more), description and notes (at most 600 each); new projects start Planned and numbers are unique. | Must | Implemented |
| FR-WSP-002 | Edit a project only while it is Planned, Active or On hold; Completed and Cancelled projects are locked. Move projects through Planned → Active → Completed, with Active ⇄ On hold via Hold and Resume, and cancel from Planned, Active or On hold with an optional reason of at most 300 characters. Record started, completed and cancelled times and the cancellation reason; only Active projects can be held or completed and only On hold projects resumed. | Must | Implemented |
| FR-WSP-003 | Project detail shows status, manager, dates, budget, task and snag counts, lifecycle timestamps, description, notes and cancellation reason; footer actions reflect status and permissions. List projects with search across number, name, site and manager plus a status filter, showing project (name, number and site), manager, budget, status and a view action. | Must | Implemented |
| FR-WSP-004 | Project milestones, dependencies, Gantt scheduling, resource levelling, budget and cost integration, variations and claims. | Could | Planned |

#### 6.17.2 Tasks and snags

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-WSP-010 | Create a task with a generated `TSK-YYYY-####` number against an existing project that is not Cancelled; title (at most 160), description (at most 600), optional assignee (at most 120), priority (Low, Medium, High or Critical) and due date are validated; new tasks start Todo, numbers are unique and cancelled projects reject new work. | Must | Implemented |
| FR-WSP-011 | Move tasks through Todo → InProgress → Done; block an InProgress task with a required reason of at most 300 characters, unblock a Blocked task back to InProgress clearing the reason, complete only an InProgress task, and reopen a Done task to InProgress clearing the completed time. Completed tasks are locked from editing; started and completed times are recorded. | Must | Implemented |
| FR-WSP-012 | List tasks with search across number, title, assignee and description plus project, status and priority filters, showing task (title, number and project), assignee, due date, status and a view action; detail actions reflect status and permissions. | Must | Implemented |
| FR-WSP-013 | Create a snag with a generated `SNG-YYYY-####` number against an existing project that is not Cancelled; title (at most 160), description (at most 600), required location (at most 120), raised by and assignee (at most 120 each), severity (Low, Medium, High or Critical), raised date and due date (due on or after raised) are validated; new snags start Open, numbers are unique and cancelled projects reject new work. | Must | Implemented |
| FR-WSP-014 | Move snags through Open → InProgress → Resolved → Closed: start requires Open, resolve requires InProgress and mandatory resolution notes of at most 600 characters, close requires Resolved, and reopen from Resolved or Closed returns to Open clearing resolution notes and times. Only Open or InProgress snags can be edited; resolved and closed snags are locked and resolution and closure times are recorded. List snags with search across number, title, location and assignee plus project, severity and status filters, showing snag (title, number and location), severity, due date, status and a view action. | Must | Implemented |
| FR-WSP-015 | Snag photos and attachments, RFIs, submittals, defect rectification billing and a contractor portal. | Could | Planned |

#### 6.17.3 Site diaries

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-WSP-020 | Create a site diary with a generated `SD-YYYY-####` number against an existing project that is not Cancelled; required entry date, weather (Sunny, Cloudy, Rainy or Windy), workforce count (zero or more), required work done (at most 1000), optional issues (at most 600) and optional author (at most 120) are validated; numbers are unique and cancelled projects reject new work. | Must | Implemented |
| FR-WSP-021 | Edit diary fields, soft-delete a diary, and list diaries with search across number, work done, issues and author plus project and weather filters, showing diary entry (work done, number and project), date, weather, workforce count and a view action; detail shows date, weather, workforce, author, work done and issues. | Must | Implemented |

#### 6.17.4 Dashboard, home dashboard and access

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-WSP-030 | The workspace dashboard derives live totals: projects (total, planned, active, on hold, completed), total and active budget, tasks (total, open, blocked, completed), snags (total, open, resolved, critical) and diaries (total, this month); charts show projects by status as donut/bar/line, tasks by status (line-first) as bar/line, open snags by severity as donut/bar/line and site diaries by month for the current calendar year as bar/line; tables show recent projects (five most recently updated) and priority open snags (five open or in-progress, most severe first, then due date, then number). | Must | Implemented |
| FR-WSP-031 | The UI has Overview, Projects, Tasks, Snags and Site diaries tabs; four stat cards sit on one row, dashboard cards use two per row, filter toolbars stay on one line and five-column tables fit without horizontal scrolling; lifecycle and form modals validate in the browser and reflect permissions. | Should | Implemented |
| FR-WSP-032 | Permissions are split per sub-area: `workspace.projects.*` (read, create, update, activate, hold, resume, complete, cancel), `workspace.tasks.*` (read, create, update, start, block, complete, reopen), `workspace.snags.*` (read, create, update, start, resolve, close, reopen), `workspace.diaries.*` (read, create, update, delete) and `workspace.dashboard.read`. | Must | Implemented |
| FR-WSP-033 | The home dashboard is role-aware: a user with Marketing and `marketing.dashboard.read` gets the marketing-rich home view (four stat cards, channel, spend and audience charts, recent/top campaigns, latest activity); otherwise a user with Workspace and `workspace.dashboard.read` gets the workspace-rich home view (four stat cards, four charts, recent projects, priority snags, latest activity); all other users keep the generic dashboard. Stat cards always sit four per row. | Must | Implemented |

### 6.18 Help Desk (`helpdesk`)

Help Desk owns support tickets, their response and resolution SLA deadlines, knowledge base
articles and customer satisfaction responses. It gives help desk managers one service desk for
logging requests, progressing them through an SLA-aware lifecycle, publishing guidance and
capturing feedback; ticket attachments, email and portal ingestion, canned responses, agent
routing, SLA business calendars and escalations, article review workflow and automated survey
dispatch are deferred.

#### 6.18.1 Tickets and lifecycle

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-HLP-001 | Create a ticket with a generated `TKT-YYYY-####` number (next number for the year after the highest existing), subject (at most 240), required description (at most 4000), category (at most 80), priority (Low, Medium, High or Critical), channel (Email, Phone, Portal or WalkIn), requester name (at most 120), requester email (valid, at most 160) and optional assignee (at most 120); new tickets start New with response and resolution deadlines derived from the priority SLA policy and stored on the ticket; numbers are unique. | Must | Implemented |
| FR-HLP-002 | Edit open tickets (New, In Progress or Pending): subject, description, category, priority, channel, requester name and email and assignee; Closed and Cancelled tickets are locked from editing. | Must | Implemented |
| FR-HLP-003 | Move tickets through New → In Progress → Pending → In Progress → Resolved → Closed: Start requires New, Pend requires In Progress with a required reason of at most 300 characters, Resume requires Pending, Resolve requires In Progress with a required resolution summary of at most 1000 characters, Close requires Resolved, Reopen requires Resolved or Closed and returns the ticket to In Progress, and Cancel is allowed from New, In Progress or Pending with an optional reason of at most 300 characters. Record the first response, pending, resolved, closed and cancelled times and the pending, resolution and cancellation reasons; Closed and Cancelled are terminal. | Must | Implemented |
| FR-HLP-004 | Ticket priority changes on an open ticket recalculate the stored response deadline only when no first response has been recorded, and always recalculate the resolution deadline from the ticket creation time; Resolved, Closed and Cancelled tickets are not recalculated. The first response time is set when a ticket is started or resolved/resumed as first activity where none exists. | Must | Implemented |
| FR-HLP-005 | Derive each ticket's SLA state: Cancelled is Closed; Resolved or Closed is Met when the resolution time is on or before the resolution deadline, otherwise Breached; open tickets are Breached when the response deadline has passed without a first response or the resolution deadline has passed, otherwise On track. | Must | Implemented |
| FR-HLP-006 | Ticket detail shows status, priority, SLA state, channel, category, requester, assignee, first response, response and resolution deadlines, lifecycle timestamps, description and the pending, resolution or cancellation reason, plus any CSAT response; footer actions reflect status and permissions. List tickets with search across number, subject, description, requester name, requester email and assignee plus status, priority and channel filters, showing ticket (subject, number, requester and category), priority, SLA state, status and a view action. | Must | Implemented |

#### 6.18.2 Knowledge base

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-HLP-010 | Create a knowledge article with a generated `KB-YYYY-####` number (next number for the year after the highest existing), title (at most 200), category (at most 80), author (at most 120), optional summary (at most 600), required content (at most 8000) and optional tags (at most 240); new articles start Draft and numbers are unique. | Must | Implemented |
| FR-HLP-011 | Edit Draft and Published articles' fields; Archived articles are locked from editing and return `helpdesk.article.locked` ("Archived articles must be republished before editing."). Move articles through Draft → Published → Archived and Archived or Draft → Published via Publish/republish; Archive is allowed only from Published; record published and archived times. | Must | Implemented |
| FR-HLP-012 | Article detail shows status, category, author, summary, content, tags, published and archived times; footer actions reflect status and permissions. List articles with search across number, title, category, content, summary and tags plus a status filter, showing article (title, number and category), category, status, updated date and a view action. | Must | Implemented |

#### 6.18.3 Customer satisfaction (CSAT)

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-HLP-020 | Record at most one CSAT response per ticket with a rating from 1 to 5, an optional comment of at most 600 characters and an optional submitted-by name of at most 120 characters; responses are immutable once recorded and duplicates are rejected with a conflict ("Feedback has already been recorded for this ticket.") backed by a unique database index. | Must | Implemented |
| FR-HLP-021 | CSAT can be recorded only for Resolved or Closed tickets; other statuses are rejected with `helpdesk.csat.ticket_state` ("Feedback can only be recorded for resolved or closed tickets."). Eligible tickets are resolved or closed tickets without an existing response; the CSAT list supports search across ticket number, subject, comment and submitted-by plus a rating filter, showing ticket, rating, comment, submitted-by and a view action. | Must | Implemented |

#### 6.18.4 Dashboard, home dashboard and access

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-HLP-030 | The help desk dashboard derives live totals: tickets (total, open, new, in progress, pending, resolved, closed, cancelled, critical open), open SLA breaches, SLA met and breached tickets, SLA compliance rate, articles (total, published, draft, archived), CSAT responses, average score, satisfied responses and satisfaction rate; charts show tickets by status, tickets by priority (line-first), tickets created by month for the current calendar year and CSAT by rating, each as donut/bar/line or bar/line with toggles; tables show recent tickets (five most recently updated) and priority tickets (five open tickets by priority descending then resolution due date ascending). | Must | Implemented |
| FR-HLP-031 | The UI has Overview, Tickets, Knowledge base and CSAT tabs; four stat cards sit on one row, dashboard cards use two per row, filter toolbars stay on one line and five-column tables fit without horizontal scrolling; lifecycle and form modals validate in the browser, show inline pending/resolve/cancel panels and reflect permissions. | Should | Implemented |
| FR-HLP-032 | Permissions are split per sub-area: `helpdesk.tickets.*` (read, create, update, start, pend, resume, resolve, close, reopen, cancel), `helpdesk.knowledge.*` (read, create, update, publish, archive), `helpdesk.csat.*` (read, record) and `helpdesk.dashboard.read`. | Must | Implemented |
| FR-HLP-033 | The role-aware home dashboard prioritises a user with Help Desk and `helpdesk.dashboard.read` when they do not have the marketing or workspace rich views: the help desk home view shows four stat cards in one row (open tickets, open SLA breaches, published articles, CSAT score), four charts (ticket status, priority, monthly volume, CSAT rating), recent and priority ticket tables and latest activity; all home views keep stat cards four per row. | Must | Implemented |

### 6.19 Audit and compliance

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-AUD-001 | Every create, update and delete writes an immutable audit row. | Must | Implemented |
| FR-AUD-002 | Audit rows capture actor, email, timestamp, entity, entity id, module, action, IP and user agent. | Must | Implemented |
| FR-AUD-003 | Audit rows capture old values, new values and changed columns, with sensitive fields masked. | Must | Implemented |
| FR-AUD-004 | Audit rows are hash-chained (`PrevHash` → `RowHash`) using SHA-256. | Must | Implemented |
| FR-AUD-005 | An authorised user can verify the chain and identify the first broken row. | Must | Implemented |
| FR-AUD-006 | The audit list supports filters, search and pagination. | Must | Implemented |
| FR-AUD-007 | Audit evidence is exportable for external review. | Should | Implemented (endpoint) |
| FR-AUD-008 | Domain events are written to an outbox in the same transaction as the change. | Should | Implemented |
| FR-AUD-009 | Audit retention and legal hold policies are configurable. | Could | Planned |

### 6.20 Reporting and analytics

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-RPT-001 | Executive dashboard shows inventory, pipeline, contracted, collected and outstanding values. | Must | Implemented |
| FR-RPT-002 | Sales dashboard shows monthly bookings, status mix, target attainment and leaderboards. | Must | Implemented |
| FR-RPT-003 | Customer dashboard shows total, active, KYC-pending and high-risk customers. | Should | Implemented |
| FR-RPT-004 | Lists support search, filters, sorting and pagination everywhere. | Must | Implemented |
| FR-RPT-005 | Standard export to CSV/Excel for lists and audit. | Should | Implemented (saved views CSV/Excel and audit endpoint) |
| FR-RPT-006 | Saved report views, scheduling and a KPI library. | Could | Implemented (Reports module, FR-RPT-100 to FR-RPT-134) |
| FR-RPT-007 | Collections ageing, cancellation analysis, discount analysis, price realisation and backlog reports. | Should | Partial (collections ageing dataset; other reports planned) |

#### 6.20.1 Reports module (`reports`)

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-RPT-100 | A KPI definition (`KPI-YYYY-####`, next number for the year after the highest existing) stores a name (at most 120), category (Sales, Finance, Operations, Customer, Marketing or People), direction (HigherIsBetter or LowerIsBetter), optional target of zero or more, description (at most 400) and a catalogue metric; new KPIs start Active and health is derived live: On track when the current value meets the target in the configured direction, Off track when it does not, and No target when the target or current value is unavailable. | Must | Implemented |
| FR-RPT-101 | KPI lifecycle is Active ⇄ Archived; Archive is allowed only from Active and records the archived time, Reactivate is allowed only from Archived and clears it; archived KPIs are locked from editing with `reports.kpi.locked` ("Archived KPIs must be reactivated before editing."). | Must | Implemented |
| FR-RPT-102 | The metric catalogue exposes sixteen live metrics across sales, properties, CRM, customers, help desk, workspace, marketing, assets and people; values are evaluated on demand through Dapper using parameterised, read-only SQL against the owning module's tables, and callers pass only a catalogue metric code. | Must | Implemented |
| FR-RPT-110 | A saved view (`RPT-YYYY-####`, next number for the year after the highest existing) stores a name (at most 120), description (at most 400), owner (at most 120), shared flag and one of six whitelisted datasets (`sales-contracts`, `collections-ageing`, `helpdesk-sla`, `workspace-delivery`, `marketing-performance`, `asset-register`); new views start Active. | Must | Implemented |
| FR-RPT-111 | Saved view lifecycle is Active ⇄ Archived; Archive is allowed only from Active, Restore is allowed only from Archived; archived views are locked from editing with `reports.view.locked` ("Archived saved views must be restored before editing."). | Must | Implemented |
| FR-RPT-112 | A saved view result returns live column metadata and rows for its dataset; the UI previews the first 25 rows; export produces CSV (`text/csv`) or Excel (`.xlsx`, Office Open XML built in-house) named `RPT-YYYY-####-dataset-yyyyMMdd.csv` / `.xlsx` from the server `Content-Disposition` header. | Must | Implemented |
| FR-RPT-120 | A schedule (`EXP-YYYY-####`, next number for the year after the highest existing) stores a name (at most 120), dataset, format (Csv or Excel), frequency (Daily, Weekly or Monthly) and one or more valid recipient email addresses separated by commas or semicolons (at most 400 characters; normalised to comma-space); new schedules start Active with `NextRunAt` set to now plus one day, week or month by frequency. | Must | Implemented |
| FR-RPT-121 | Schedule lifecycle is Active ⇄ Paused; Pause is allowed only from Active and clears `NextRunAt`; Resume is allowed only from Paused and recomputes `NextRunAt` from now; editing an Active schedule recomputes `NextRunAt` only when the frequency changes. | Must | Implemented |
| FR-RPT-122 | Run now evaluates the schedule dataset row count, captures an immutable `ReportRun` snapshot (schedule id, number, name, dataset, format, frequency, recipients, row count, run time and triggered-by), updates `LastRunAt` (and `NextRunAt` when an Active schedule has none) and returns the run; no email is dispatched. | Must | Implemented |
| FR-RPT-123 | Run history lists immutable runs newest first (run time, schedule number, created time descending) with search and schedule filter and a read-only detail; no edit or delete path exists. | Must | Implemented |
| FR-RPT-130 | The reports dashboard derives live totals: KPIs (total, active, archived, on track, off track, no target), saved views (total, active, archived, shared), schedules (total, active, paused) and runs (total, this month); charts show KPIs by category, KPI health, schedules by frequency and runs by month for the current calendar year; tables show five priority KPIs (active, off track then no target then on track, then name) and five recent runs. | Must | Implemented |
| FR-RPT-131 | The UI has Overview, KPI library, Saved views, Schedules and Run history tabs; four stat cards sit on one row, dashboard cards use two per row, filter toolbars stay on one line and five-column tables fit without horizontal scrolling; detail modals support lifecycle actions, live result preview, CSV/Excel download, run-now and view-runs shortcuts, and forms validate in the browser and on the server. | Should | Implemented |
| FR-RPT-132 | Permissions are split per sub-area: `reports.kpis.*` (read, create, update, archive, reactivate), `reports.views.*` (read, create, update, archive, restore, export), `reports.schedules.*` (read, create, update, pause, resume, run), `reports.runs.read` and `reports.dashboard.read`. | Must | Implemented |
| FR-RPT-133 | The role-aware home dashboard prioritises a user with Reports and `reports.dashboard.read` when they do not have the marketing, workspace or help desk rich views: the reports home view shows four stat cards in one row (active KPIs, saved views, active schedules, runs this month), four charts (KPI category, KPI health, schedule frequency and line-first runs by month), priority KPI and recent run tables and latest activity. | Must | Implemented |
| FR-RPT-134 | Seeded demo data covers ten KPIs (eight active with five on track and three off track; two archived), six saved views (four active and two archived; four shared), four schedules (three active and one paused) and nine runs (seven in December 2026 and two in November 2026) for the `reports@rems.local` Reports Analyst account. | Should | Implemented |

### 6.21 Settings (`settings`)

Settings owns the platform's configuration catalogues: reusable lookup lists, document number
patterns, custom field definitions per entity type and supported locales. Each catalogue is a
separate aggregate behind its own permission family, and every change is audited.

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-SET-100 | A lookup set stores an uppercase code of 2–40 characters matching `^[A-Z][A-Z0-9_-]*$` (unique and immutable), a name of at most 100 characters, an optional description of at most 300 characters and a module code from the module catalogue; new lookup sets start Active. | Must | Implemented |
| FR-SET-101 | A lookup set owns ordered options with an uppercase code of 2–40 characters (letters, digits, dashes or underscores; unique within the set and immutable), a label of at most 120 characters, a non-negative sort order and an active flag; options are ordered by sort order, then label, then code and can only be added or edited while the set is Active. | Must | Implemented |
| FR-SET-102 | Lookup set lifecycle is Active ⇄ Archived; Archive is allowed only from Active and records the archived time; Restore is allowed only from Archived and clears it; archived sets are locked from editing sets or options with `settings.lookup.locked` ("Archived lookup sets must be restored before editing."). | Must | Implemented |
| FR-SET-110 | A number sequence stores an uppercase code of 2–40 characters matching `^[A-Z][A-Z0-9_]*$` (unique and immutable), a name of at most 100 characters, an optional description of at most 300 characters, a module code from the module catalogue, a number pattern, a next number between 1 and 999,999,999 and a reset policy of Never, Yearly or Monthly; new sequences start Active. | Must | Implemented |
| FR-SET-111 | Number patterns are normalised to upper case, 3–40 characters, start with a letter or digit, use only letters, digits, `-`, `_`, `/`, braces and `#`, allow each of the tokens `{YYYY}`, `{YY}` and `{MM}` at most once and exactly one number token of 2–6 `#` characters; invalid patterns fail with `settings.sequence.pattern`; the preview substitutes the current year and month and the zero-padded next number. | Must | Implemented |
| FR-SET-112 | Number sequence lifecycle is Active ⇄ Archived; Archive is allowed only from Active, Restore only from Archived; archived sequences are locked from editing with `settings.sequence.locked` ("Archived number sequences must be restored before editing."). | Must | Implemented |
| FR-SET-120 | A custom field stores an entity type from the fixed catalogue (Lead, Customer, Property, Contract, Ticket, Project, Employee, Asset), an uppercase field code of 2–40 characters matching `^[A-Z][A-Z0-9_]*$` (unique per entity type and immutable), a label of at most 120 characters, a data type (Text, Number, Date, Boolean or Select), an optional description of at most 300 characters, a required flag, a sort order between 0 and 9,999, optional type settings and an optional default value; new custom fields start Active. Entity type, field code and data type are fixed after creation. | Must | Implemented |
| FR-SET-121 | Custom field type rules: Text fields store a maximum length defaulting to 200 and ranging from 1 to 2,000 and other types reject a maximum length; Select fields require 2–20 unique options of at most 60 characters without pipe characters or line breaks; the default must be no longer than the text maximum for Text, a valid invariant decimal for Number, `yyyy-MM-dd` for Date, `true` or `false` (normalised lower case) for Boolean and one of the configured options for Select. | Must | Implemented |
| FR-SET-122 | Custom field lifecycle is Active ⇄ Archived; Archive is allowed only from Active, Restore only from Archived; archived fields are locked from editing with `settings.field.locked` ("Archived custom fields must be restored before editing."). | Must | Implemented |
| FR-SET-130 | A locale stores a BCP-47 style code normalised to its canonical casing such as `en-GB` or `sw-TZ` (unique and immutable), a name and native name of at most 80 characters each, a date format from the catalogue (`dd/MM/yyyy`, `MM/dd/yyyy`, `yyyy-MM-dd`, `dd MMM yyyy`, `dd.MM.yyyy`), a currency from the catalogue (AED, EUR, GBP, KES, TZS, USD, ZAR), a time zone from the catalogue (UTC, Africa/Dar_es_Salaam, Africa/Nairobi, Africa/Kampala, Africa/Johannesburg, Europe/London, Europe/Paris, Europe/Lisbon, America/New_York, Asia/Dubai), a decimal separator of `.` or `,`, a thousand separator of `,`, `.`, space or none that differs from the decimal separator, and a direction of Ltr or Rtl; new locales start Active. | Must | Implemented |
| FR-SET-131 | Exactly one active locale is the default: the first locale created becomes default automatically, Make default clears the previous default and promotes the target, the default flag cannot be cleared through update (`settings.locale.default_required`), the default locale cannot be archived (`settings.locale.cannot_archive`) and an archived locale cannot be made default (`settings.locale.cannot_default`). | Must | Implemented |
| FR-SET-132 | Locale lifecycle is Active ⇄ Archived; Archive is allowed only from Active, Restore only from Archived; archived locales are locked from editing with `settings.locale.locked` ("Archived locales must be restored before editing."). | Must | Implemented |
| FR-SET-140 | The settings dashboard derives live totals: lookup sets (total, active, archived), lookup options (total, active, inactive), sequences (total, active, archived), custom fields (total, active, archived, required) and locales (total, active, archived, RTL, default code and name); charts show active lookup sets by module, active custom fields by data type, active sequences by reset policy and active locales by direction; tables show five featured active lookup sets (most options first, then code) and five featured active sequences (module name, then name, then code) with their next preview; activity rows summarise lookup, sequence, field and locale state. | Must | Implemented |
| FR-SET-141 | The `/settings` page has Overview, Lookups, Sequences, Custom fields and Localisation tabs; four stat cards sit on one row with non-wrapping values, overview cards use two per row, filter toolbars stay on one line and five-column tables with a View action fit without horizontal scrolling and paginate; detail modals support create, edit, archive and restore, inline lookup option add/edit, and locale Make default; archived records hide Edit and Archive and show Restore; forms validate in the browser and on the server. | Should | Implemented |
| FR-SET-142 | Permissions are split per sub-area: `settings.lookups.*`, `settings.sequences.*` and `settings.fields.*` (each read, create, update, archive, restore), `settings.locales.*` (read, create, update, archive, restore, default) and `settings.dashboard.read`; the static form catalogue endpoint requires only the Settings module. | Must | Implemented |
| FR-SET-143 | The role-aware home dashboard prioritises a user with Settings and `settings.dashboard.read` when they do not have the marketing, workspace, help desk or reports rich views: the settings home view shows four stat cards in one row (active lookup sets, number sequences, custom fields, active locales), four charts (lookup sets by module, custom fields by data type, sequences by reset policy and locales by direction), featured lookup set and sequence tables and latest activity. | Must | Implemented |
| FR-SET-144 | Seeded demo data covers eight lookup sets (seven active and one archived) with 34 options (33 active and one inactive), eight number sequences (seven active and one archived), eight custom fields across all five data types with one required and one archived, and six locales (five active and one archived, one RTL and `en-GB` as the single default) for the `settings@rems.local` Settings Administrator account. | Should | Implemented |

### 6.22 User experience requirements

| ID | Requirement | Priority | Status |
|---|---|---|---|
| FR-UX-001 | The shell is responsive from phone to 4K desktop with a collapsible sidebar. | Must | Implemented |
| FR-UX-002 | The visual language is consistent across modules: cards, tables, tabs, chips, modals and toasts. | Must | Implemented |
| FR-UX-003 | The sidebar is a white surface matching the cards, with a light divider and dark text. | Must | Implemented |
| FR-UX-004 | Brand colour and accent are applied at runtime from configuration. | Must | Implemented |
| FR-UX-005 | Lists show empty, loading and error states with a retry path. | Must | Implemented |
| FR-UX-006 | Destructive and financial actions require explicit confirmation or a reason. | Must | Implemented |
| FR-UX-007 | Forms validate in the browser before calling the API and surface field-level errors. | Must | Implemented |
| FR-UX-008 | The UI is keyboard navigable and form controls have labels. | Should | Partial |
| FR-UX-009 | The UI meets WCAG 2.1 AA contrast and focus requirements. | Should | Partial |
| FR-UX-010 | Users can work comfortably on a phone for quote preview, contract status and payment recording. | Should | Implemented (responsive) |

---

## 7. Business rules

### 7.1 Global rules

1. A record is never hard-deleted through the application; soft delete and audit apply.
2. Money is stored as decimal with an explicit currency; totals are rounded to two decimal
   places using away-from-zero rounding.
3. All timestamps are stored in UTC and rendered in the configured time zone.
4. Every list is paginated; unbounded queries are not exposed.
5. A caller must pass both the module gate and the permission gate.
6. Explicit deny wins over any grant, whether role-derived or direct.
7. A user's explicit module rows replace role module bundles as an allow-list.
8. Records carry created/modified timestamps and actor identifiers, plus a row version for
   optimistic concurrency.
9. Every state transition that matters to the business is validated in the domain, not only in
   the UI.
10. Errors use stable domain codes and RFC 7807 problem details.

### 7.2 Properties rules

1. A plot must belong to a development; a reservation must reference an existing plot.
2. Only Available or Blocked plots can be reserved.
3. Only Reserved plots can be released; only Reserved or Allocated plots can be sold.
4. A Handed Over or Withdrawn plot cannot return to market.
5. Every status change appends a history row; history is never rewritten.
6. Reservation expiry releases the plot and marks the reservation Expired.
7. Plot area must be greater than zero; price cannot be negative.

### 7.3 CRM rules

1. A lead needs at least one name and at least one contact channel.
2. Minimum budget cannot exceed maximum budget.
3. Lost requires a reason.
4. Won, Lost and Merged are terminal for normal transitions.
5. A lost lead cannot be converted.
6. Conversion is idempotent: a converted lead keeps its original customer id.

### 7.4 Customer rules

1. A customer needs an email address or phone number, and a country.
2. Blacklisting requires a reason.
3. KYC rejection requires a reason.
4. Date of birth cannot be in the future.
5. Credit limit cannot be negative.
6. Sensitive identifiers are encrypted at rest and masked unless the caller holds
   `customers.sensitive.read`.
7. A customer's KYC status is derived from its verified documents, not typed manually.

### 7.5 Sales rules

**Quotes**

1. A quote needs a customer or a lead, and a development.
2. Validity is 1–120 days; expired quotes cannot be sent, accepted or converted.
3. Only drafts are editable.
4. Sending requires at least one line.
5. A quote line needs a description, positive quantity, non-negative price and tax, and a
   discount between 0 and 100%.
6. A quote's total cannot be negative.
7. A quote's plot must belong to its development.
8. Only an accepted quote can be converted, and conversion is a one-way transition.

**Contracts**

1. A contract needs a customer, a development, a positive value, a non-negative discount and
   tax, and a deposit between zero and the contract value.
2. One plot may carry only one live contract.
3. Only drafts are editable; after activation, changes require an amendment (planned).
4. Submission and activation require at least one line.
5. Activation sets the effective date and activates draft payment plans.
6. Cancellation supersedes draft and active payment plans and returns the plot to market.
7. Completion completes active payment plans.
8. A suspended contract keeps its schedule but pauses normal progression.
9. A deposit must meet the contractual amount, can be recorded once, and must be positive.

**Payment plans**

1. Instalment count is 1–240.
2. Deposit must be at least zero and below the contract value.
3. The first instalment cannot fall before the contract date.
4. Frequency is Monthly, Quarterly, Bi-Annual or Annual; Custom is rejected.
5. Escalation is 0–100%; grace period is 0–30 days.
6. Schedule amounts must sum to the financed amount; the final instalment absorbs rounding.
7. The latest non-superseded plan is the current plan.
8. A plan can be superseded without losing history.

**Instalments and payments**

1. A payment must be positive and cannot exceed the outstanding balance.
2. Paid, Waived and Cancelled instalments cannot take payments.
3. Every payment is separately recorded with amount, time, reference, method and actor.
4. Status is derived: Paid when balance is zero, Overdue when past due with a balance,
   Part Paid when partially settled, Due on the due date, otherwise Pending.
5. A paid instalment cannot be waived.

**Targets**

1. Period end must be after period start.
2. Rep and Development scopes require a reference.
3. Target amount and units cannot be negative.
4. A target covers a date inclusively between start and end.

**Discounts**

1. A request must reference a quote or a contract.
2. The value must be positive; a percentage cannot exceed 100%.
3. A reason is mandatory.
4. Only a pending request can be approved or rejected.
5. Decisions record the actor, time and notes.

### 7.6 Approval policy

Phase 1 records discount decisions and contract submission state. A configurable multi-step
approval engine is planned. The target policy is documented here so the data model and UX can
evolve without rework:

| Action | Target route |
|---|---|
| Discount ≤ 5% | Sales Manager |
| Discount 5–10% | Sales Director |
| Discount > 10% | CFO |
| Payment-plan override | Sales Director → Finance Manager |
| Contract with special conditions | Sales Manager → Legal |
| Standard contract activation | Sales Manager (auto when template-compliant) |
| Amendment (price/plan) | Sales Manager → Finance (CFO if value increases) |
| Cancellation | Sales Manager → Finance Manager → CFO |
| Refund | Finance Manager → CFO |
| Title transfer | Legal → Finance → Director |
| Early handover | Project Manager → Sales Director |

Approval levels must be configurable by amount, module, entity and organisation without code
changes. Every approval step must capture actor, decision, time, comment and evidence.

### 7.7 Inventory rules

1. Stock is never edited directly: every change to a store balance is a signed movement row.
2. On-hand quantity is derived by summing movements for the item/store pair; negative store
   balances are rejected at posting time.
3. A transfer must name two different stores and at least one positive line; only a draft can be
   completed or cancelled, and completion is idempotent by lifecycle guard.
4. Completing a transfer posts exactly one outbound and one inbound movement per line, both
   referencing the transfer number.
5. A count snapshots system quantities once, accepts counted quantities at or above zero, and on
   completion posts one adjustment per non-zero variance.
6. Completed or cancelled transfers and counts are immutable; corrections are made through a new
   document or movement.
7. Item and store masters can be deactivated but remain readable for history.

### 7.8 Investment rules

1. An investor number (`IVR-####`) and vehicle number (`IVS-YYYY-####`) are generated on
   creation and never reused.
2. A commitment can only be created against a vehicle in **Open** status, and its amount can
   never exceed the vehicle's remaining target.
3. A commitment with any called capital cannot be withdrawn; completed or withdrawn commitments
   stay readable for history.
4. A capital call is allocated pro-rata across active commitments of the vehicle; the final line
   absorbs rounding so the allocation lines sum exactly to the call amount.
5. A capital call follows Draft → Issued → Settled; cancellation is allowed before settlement and
   settled calls are immutable.
6. A distribution is allowed for Open or Closed vehicles and is allocated pro-rata across active
   commitments, again rounding on the final line.
7. A distribution follows Draft → Approved → Paid; cancellation is allowed before payment and
   paid distributions are immutable.
8. Financial totals (committed, called, distributed, remaining) are always derived from
   allocations and commitments, never stored as editable balances.

### 7.9 Budgeting rules

1. A budget number (`BUD-YYYY-####`) is generated per fiscal year on creation and never reused.
2. A budget follows Draft → Approved → Active → Closed. Cancellation is allowed from Draft,
   Approved or Active; Closed and Cancelled budgets are terminal.
3. Header and lines can only be changed while the budget is Draft. Approval requires at least one
   line.
4. Each general-ledger account may appear once per budget, and every planned amount must be
   greater than zero.
5. Actuals come only from **Posted** Accounting journals for the budget's fiscal year: revenue is
   credit less debit, while expense and capital are debit less credit.
6. Variance is actual less planned. Revenue is favourable at or above plan; expense and capital are
   favourable at or below plan.
7. Planned and actual totals, surplus and variance are always derived from lines and posted
   journals, never stored as editable balances.

### 7.10 Assets rules

1. An asset number (`AST-YYYY-####`) is generated from the purchase year on creation, stored in
   upper case and never reused.
2. An asset is In service until a maintenance job starts. It is Under maintenance while any job is
   In progress and returns to In service when the last open job is completed or cancelled.
3. Only a Scheduled job can be edited or started; a completion date, a non-negative final cost and
   the In-progress state are required to complete. A Scheduled or In-progress job can be cancelled
   and is then terminal.
4. Depreciation is straight line: monthly charge = (cost − salvage) ÷ (useful life × 12).
   Accumulated depreciation is the charge per elapsed month, capped at the depreciable base, and
   net book value is cost less accumulated depreciation.
5. No partial month is charged before the purchase date; depreciation starts in the purchase
   month and stops when the asset is fully depreciated.
6. Disposal requires a reason, accepts optional non-negative proceeds, writes off the remaining
   net book value to zero and is blocked while any maintenance job is Scheduled or In progress.
7. A disposed asset keeps its historic cost and disposal evidence but can no longer be edited,
   maintained or disposed again.
8. Totals on the dashboard (cost, accumulated depreciation, net book value, maintenance spend) are
   derived from the register and maintenance records, never stored.

### 7.11 People / HR rules

1. An employee number (`EMP-####`) is generated as the highest existing number plus one, stored in
   upper case and never reused while the record exists. Department codes are unique and upper case.
2. An employee must have a first and last name, a job title, a department, a hire date, a positive
   base salary and a leave entitlement of 0–60 days. Allowances cannot be negative and an email
   address can belong to only one employee.
3. An employee is Active on creation, may be Suspended and resumed, and becomes Exited through an
   exit that requires a date on or after the hire date and a reason. Exited is terminal: the record
   can no longer be edited, suspended, resumed, given leave or given a timesheet.
4. Leave is counted in Monday-to-Friday working days. A request must cover at least one working
   day, start on or after the hire date, have an end date on or after its start and carry a reason.
5. Leave runs Pending → Approved or Rejected; Pending or Approved leave may be Cancelled. A
   decision can be made once and records the decision time and an optional note (the audit trail
   records the actor), and rejection requires a note. Only approved annual leave counts towards
   leave taken in the leave year.
6. A timesheet must have a period end on or after its start, start on or after the hire date, 0–400
   regular hours, 0–200 overtime hours and a positive total. Only a Draft timesheet can be edited.
7. Timesheets run Draft → Submitted → Approved or Rejected. Approval or rejection requires the
   Submitted state and rejection requires a note; a decided timesheet is terminal.
8. Gross is base salary plus housing and transport allowances. The unpaid deduction is gross ÷
   working days in the month × approved unpaid working days overlapping the month, capped at gross.
   Net payable is gross less the deduction.
9. An employee belongs to a payroll month when the hire date is on or before the month end and the
   exit date is empty or on or after the month start.
10. Payroll, dashboard and detail totals are always derived from the employee record, approved
    leave and timesheets, never stored as editable balances.

### 7.12 Documents rules

1. A document number (`DOC-YYYY-####`) is generated per year from the highest existing number
   plus one, stored in upper case and never reused while the record exists.
2. A document must have a title of at most 160 characters and an owner of at most 120;
   description and notes are at most 800 characters, the linked reference 160, tags 300, and the
   category and confidentiality must be valid values. The retention review date is optional and,
   when supplied, must be a valid date.
3. A document is created as Draft. Only a Draft document can be edited; in-review, approved and
   archived documents are locked until returned to Draft by rejection or by a new version.
4. Submission for review requires at least one uploaded version. Approval and rejection are only
   allowed from InReview and record the decision time; the decision note is optional on approval.
   Rejection requires a reason of at most 300 characters and returns the document to Draft.
5. Archiving is allowed only from Approved. Archived is terminal for the library: no edits,
   submissions, decisions or new versions.
6. Every uploaded file becomes the next version number (highest existing plus one). The file
   must be non-empty, 2 MB or smaller, have a file name of at most 260 characters and notes of at
   most 300 characters. The stored checksum is the lower-case hex SHA-256 of the bytes and the
   real bytes are stored in `varbinary(max)`.
7. A new version on an Approved or InReview document returns the document to Draft and clears
   the previous submission and decision data; an Archived document rejects new versions.
8. Dashboard totals (total, draft, in review, approved, archived and versions) are derived from
   documents and versions, never stored. Retention due counts non-archived documents with a
   retention review date on or before today plus 90 days.
9. Domain error codes are prefixed `documents.document.*` and `documents.version.*` and are
   surfaced to the client through the standard exception mapping.

### 7.13 Messaging rules

1. A message number (`MSG-YYYY-####`) is generated per year from the highest existing number
   plus one, stored in upper case and never reused while the record exists.
2. A template code is required, unique, stored in upper case, at most 40 characters and uses
   only letters, numbers, hyphens or underscores. A template name is at most 120 characters,
   the body is required and at most 4000, the subject is required for Email and at most 160, the
   description is at most 400, and the channel must be Email, Sms or WhatsApp.
3. Only an active template whose channel matches the message channel may be used. When a
   template is selected, a blank request subject or body falls back to the template's subject or
   body and the final subject and body have `{{name}}`, `{{recipient}}` and `{{reference}}`
   placeholders rendered (case-insensitive; name and recipient use the recipient name, reference
   uses the related-to value or empty text). Without a template the supplied subject and body are
   trimmed.
4. A message requires a recipient name of at most 120 characters, a recipient address of at most
   200, a body of at most 4000, a related reference of at most 160 and a subject of at most 160
   that is required for Email. Email addresses must look like an email; Sms and WhatsApp addresses
   must contain 7 to 15 digits and may include a leading `+`, spaces, dashes and parentheses.
5. A new message is Queued. Only a Queued message can be edited.
6. Mark sent and mark failed are allowed only from Queued; a failure reason is mandatory and at
   most 300 characters. Retry is allowed only from Failed, returns the message to Queued and clears
   the failure data. Cancel is allowed from Queued or Failed with an optional reason of at most
   300 characters; a blank cancellation reason records "Cancelled by user.".
7. Every transition appends an immutable delivery event with status, note and timestamp. Default
   notes are "Queued for delivery." on creation, "Delivered to the gateway." on send, "Requeued
   after a failed delivery attempt." on retry and the cancellation reason (or the default above)
   on cancel.
8. Dashboard totals (total, queued, sent, failed, cancelled and template counts) are derived from
   messages and templates, never stored. Recent messages are the five most recently updated, and
   the open queue lists queued and failed messages (failed first, then scheduled date, then
   creation).
9. Domain error codes are prefixed `messaging.template.*`, `messaging.message.*` and
   `messaging.event.*` and are surfaced to the client through the standard exception mapping.

### 7.14 Marketing rules

1. An audience code (`AUD-####`) is generated from the highest existing code plus one and is
   unique. A campaign number (`CMP-YYYY-####`) is generated per year from the highest existing
   number plus one; numbers are unique and never reused while the record exists.
2. An audience requires a name of at most 120 characters, a segment of Customers, Leads,
   Investors, Owners or Mixed, a description of at most 400 characters and an estimated size of
   zero or more. Codes and names are trimmed; new audiences are active. An inactive audience
   cannot be attached to a campaign, and referencing a missing audience returns not found.
3. A campaign requires a name of at most 140 characters, a channel and objective from their
   enumerations, an owner of at most 120 characters, start and end dates with the end date on or
   after the start date, a budget of zero or more, and description and notes of at most 600
   characters each. New campaigns start in Draft with zero actual spend, leads generated,
   conversions and attributed revenue.
4. Only Draft or Scheduled campaigns can be edited. Schedule is allowed only from Draft; Start is
   allowed from Draft or Scheduled; Complete requires Active; Cancel is allowed from Draft,
   Scheduled or Active. Completed and Cancelled are terminal. Cancellation accepts an optional
   reason of at most 300 characters; a blank reason records "Cancelled by user.". Schedule, start,
   complete and cancel timestamps are recorded on the campaign.
5. Results can be recorded only on Active or Completed campaigns: leads generated of zero or more,
   conversions of zero or more and not exceeding leads generated, attributed revenue of zero or
   more and actual spend of zero or more.
6. Dashboard figures are derived, never stored. Campaign spend by month uses the campaign start
   date's month within the current year and sums actual spend across all twelve months. Recent
   campaigns are the five most recently updated (falling back to creation time, then number
   descending). Top campaigns are the five with positive attributed revenue ordered by revenue
   descending then number.
7. Domain error codes are prefixed `marketing.audience.*` and `marketing.campaign.*` and are
   surfaced to the client through the standard exception mapping.

### 7.15 Workspace rules

1. Project, task, snag and site diary numbers (`PRJ-YYYY-####`, `TSK-YYYY-####`,
   `SNG-YYYY-####`, `SD-YYYY-####`) are generated from the highest existing number with the same
   year prefix plus one (including soft-deleted diaries). Numbers are unique and immutable.
2. A project requires a name of at most 140 characters, a site of at most 160 characters, an
   optional manager of at most 120 characters, start and target end dates with the target on or
   after the start, a budget of zero or more, and description and notes of at most 600 characters
   each. New projects start Planned.
3. Only Planned, Active or On hold projects can be edited; Completed and Cancelled projects are
   locked. Activate requires Planned; Hold and Complete require Active; Resume requires On hold.
   Cancel is allowed from Planned, Active or On hold, accepts an optional reason of at most 300
   characters and is terminal along with Completed. Cancelled projects reject new tasks, snags
   and diaries, and are excluded from the project options lookup.
4. A task requires a non-cancelled project, a title of at most 160 characters, an optional
   description of at most 600, an optional assignee of at most 120, a priority (Low, Medium, High
   or Critical) and a due date. New tasks start Todo. Start requires Todo; Block requires
   InProgress and a reason of at most 300 characters; Unblock requires Blocked and clears the
   reason; Complete requires InProgress and records the completed time; Reopen requires Done,
   returns the task to InProgress and clears the completed time. Completed tasks lock editing.
5. A snag requires a non-cancelled project, a title of at most 160 characters, an optional
   description of at most 600, a required location of at most 120, optional raised-by and assignee
   values of at most 120 each, a severity (Low, Medium, High or Critical), a raised date and a due
   date on or after the raised date. New snags start Open. Start requires Open; Resolve requires
   InProgress and required resolution notes of at most 600 characters and records the resolved
   time; Close requires Resolved and records the closed time; Reopen requires Resolved or Closed,
   returns the snag to Open and clears resolution notes, resolved time and closed time. Resolved
   and Closed snags lock editing.
6. A site diary requires a non-cancelled project, an entry date, a weather value (Sunny, Cloudy,
   Rainy or Windy), a workforce count of zero or more, required work done of at most 1000
   characters, optional issues of at most 600 and an optional author of at most 120. Diaries may
   be edited and soft-deleted.
7. Dashboard figures and charts are derived live, never stored. Recent projects are the five
   most recently updated (falling back to creation time, then number descending). Priority snags
   are five open or in-progress snags ordered by severity descending, due date ascending, then
   number descending. Site diaries by month counts entries in the current calendar year across
   all twelve months.
8. Domain error codes are prefixed `workspace.project.*`, `workspace.task.*`,
   `workspace.snag.*` and `workspace.diary.*` and are surfaced to the client through the standard
   exception mapping.

### 7.16 Help Desk rules

1. Ticket and knowledge article numbers (`TKT-YYYY-####`, `KB-YYYY-####`) are generated from the
   highest existing number with the same year prefix plus one. Numbers are unique and immutable.
2. A ticket requires a subject of at most 240 characters, a description of at most 4000
   characters, a category of at most 80, a priority (Low, Medium, High or Critical), a channel
   (Email, Phone, Portal or WalkIn), a requester name of at most 120 characters and a valid
   requester email of at most 160 characters; the assignee is optional and at most 120
   characters. New tickets start New with the first response and resolved times unset.
3. Only New, In Progress or Pending tickets can be edited; Closed and Cancelled tickets are
   locked. Start requires New; Pend requires In Progress and a reason of at most 300 characters;
   Resume requires Pending and clears the pending reason; Resolve requires In Progress and a
   resolution summary of at most 1000 characters; Close requires Resolved; Reopen requires
   Resolved or Closed and returns the ticket to In Progress; Cancel is allowed from New, In
   Progress or Pending with an optional reason of at most 300 characters (blank defaults to
   "Cancelled by user."). Closed and Cancelled are terminal. The first response time is recorded
   on the first response activity (start, resume, resolve) when not already set.
4. SLA policy: response deadlines are 2 hours (Critical), 4 hours (High), 8 hours (Medium) and 24
   hours (Low); resolution deadlines are 8 hours (Critical), 24 hours (High), 48 hours (Medium)
   and 72 hours (Low) from ticket creation. Deadlines are stored on the ticket. Changing priority
   on an open ticket recalculates the response deadline only when no first response exists and
   always recalculates the resolution deadline from the creation time; Resolved, Closed and
   Cancelled tickets are never recalculated.
5. SLA state is derived per ticket, never stored: Cancelled is "Closed"; Resolved or Closed is
   "Met" when resolved on or before the resolution deadline, otherwise "Breached"; an open ticket
   is "Breached" when the response deadline has passed with no first response or the resolution
   deadline has passed, otherwise "On track".
6. A knowledge article requires a title of at most 200 characters, a category of at most 80, an
   author of at most 120, a summary of at most 600 and content of at most 8000 characters; tags
   are optional and at most 240 characters. New articles start Draft. Publish moves Draft or
   Archived to Published and records the published time; Archive requires Published, records the
   archived time and locks editing; Archived articles must be republished before editing
   (`helpdesk.article.locked`, "Archived articles must be republished before editing.").
7. CSAT is recorded at most once per ticket for a Resolved or Closed ticket only, with a rating
   from 1 to 5, an optional comment of at most 600 characters and an optional submitted-by name
   of at most 120 characters. Responses are immutable; a duplicate is rejected with a conflict
   ("Feedback has already been recorded for this ticket.") enforced in the domain and by a unique
   database index; other ticket states return `helpdesk.csat.ticket_state` ("Feedback can only be
   recorded for resolved or closed tickets.").
8. Dashboard figures and charts are derived live, never stored. The active SLA universe excludes
   Cancelled tickets; SLA met and breached counts use the derived SLA state; open SLA breaches
   count open tickets whose derived SLA state is Breached; SLA compliance rate is
   met ÷ (met + breached) × 100 rounded to one decimal place. CSAT satisfied means rating 4 or 5
   and satisfaction rate is satisfied ÷ responses × 100 rounded to one decimal place; average
   score is rounded to two decimal places. Recent tickets are the five most recently updated
   (falling back to creation time, then number descending); priority tickets are five open
   tickets ordered by priority descending, resolution due date ascending, then number. Monthly
   ticket volume counts tickets created in the current calendar year across all twelve months.
9. Domain error codes are prefixed `helpdesk.ticket.*`, `helpdesk.article.*` and
   `helpdesk.csat.*` (`helpdesk.article.locked`, `helpdesk.csat.ticket_state`) and are surfaced to
   the client through the standard exception mapping.

### 7.17 Reports rules

1. KPI (`KPI-YYYY-####`), saved view (`RPT-YYYY-####`) and export schedule (`EXP-YYYY-####`)
   numbers are generated from the highest existing number with the same year prefix plus one.
   Numbers are unique and immutable and are never reused.
2. A KPI definition requires a name of at most 120 characters, a category (Sales, Finance,
   Operations, Customer, Marketing or People), a catalogue metric code, a direction
   (HigherIsBetter or LowerIsBetter), an optional description of at most 400 characters and an
   optional target value of zero or more. New KPIs start Active. Health is derived live and never
   stored: No target when the target or the current value is unavailable; On track when a
   HigherIsBetter KPI's value is on or above target or a LowerIsBetter KPI's value is on or below
   target; Off track otherwise.
3. KPI lifecycle is Active ⇄ Archived. Archive is allowed only from Active and records the
   archived time; Reactivate is allowed only from Archived and clears it. Archived KPIs are locked
   from editing (`reports.kpi.locked`, "Archived KPIs must be reactivated before editing.").
4. A saved view requires a name of at most 120 characters, an optional description of at most
   400 characters, an owner of at most 120 characters, a shared flag and one of six whitelisted
   dataset codes (`sales-contracts`, `collections-ageing`, `helpdesk-sla`,
   `workspace-delivery`, `marketing-performance`, `asset-register`). New views start Active.
   Lifecycle is Active ⇄ Archived: Archive is allowed only from Active and records the archived
   time; Restore is allowed only from Archived and clears it. Archived views are locked from
   editing (`reports.view.locked`, "Archived saved views must be restored before editing.").
5. Live metrics and datasets are evaluated on demand through Dapper using fixed, parameterised
   read-only SQL against the owning modules' tables. Callers pass only catalogue metric or
   dataset codes, never SQL, and the Reports module references no other module assembly. A saved
   view result returns the live column metadata and rows for its dataset unchanged; the UI
   previews at most the first 25 rows.
6. Saved view export accepts `format=csv` (the default when omitted) or `format=excel` (with
   `xlsx` accepted as an alias); any other value is rejected with `reports.export.format`. CSV is
   UTF-8 with BOM and `text/csv`; Excel is a minimal Office Open XML workbook built in-house with
   `System.IO.Compression` and the standard spreadsheet content type, with no third-party
   spreadsheet package. The download is named
   `RPT-YYYY-####-dataset-yyyyMMdd.csv` or `.xlsx` using the UTC date at export time.
7. An export schedule requires a name of at most 120 characters, a whitelisted dataset, a format
   (Csv or Excel), a frequency (Daily, Weekly or Monthly) and one or more recipient email
   addresses separated by commas or semicolons, at most 400 characters when trimmed, each a
   valid address (no whitespace, a single `@` with a domain dot after it and no trailing dot);
   recipients are normalised to a comma-space separated list. New schedules start Active with
   `NextRunAt` set to now plus one day (Daily), seven days (Weekly) or one month (Monthly).
8. Schedule lifecycle is Active ⇄ Paused. Pause is allowed only from Active and clears
   `NextRunAt`; Resume is allowed only from Paused and recomputes `NextRunAt` from now. Editing a
   schedule validates all fields; `NextRunAt` is recomputed only when an Active schedule's
   frequency changes, and paused schedules stay paused with no next run.
9. Running a schedule is allowed from Active or Paused; it evaluates the dataset's live row
   count, captures an immutable `ReportRun` snapshot (schedule id, number, name, dataset, format,
   frequency, recipients, row count at least zero, run time and triggered-by of at most 120
   characters, defaulting to the acting user's display name, email or "System"), updates the
   schedule's `LastRunAt` to the run time and, for an Active schedule whose `NextRunAt` is null,
   sets `NextRunAt` to the next occurrence. No email is sent and no export file is stored; runs
   have no edit or delete path. Run history is ordered by run time descending, then schedule
   number descending, then creation time descending.
10. Dashboard figures and charts are derived live, never stored. KPI health counts cover active
    KPIs; KPI category counts cover active KPIs across all six categories; schedule frequency
    counts cover all schedules; runs by month counts all runs in the current calendar year across
    twelve months; runs this month uses the current calendar month. Priority KPIs are the first
    five active KPIs ordered Off track, then No target, then On track, then name
    case-insensitively; recent runs are the five latest by run time then schedule number
    descending.
11. List endpoints order Active rows before Archived or Paused rows, then by number ascending,
    and support single-line search with category, dataset, frequency and status filters as
    applicable.
12. Domain error codes are prefixed `reports.kpi.*`, `reports.view.*`, `reports.schedule.*`,
    `reports.run.*` and `reports.export.*` (`reports.kpi.locked`, `reports.view.locked`,
    `reports.export.format`) and are surfaced to the client through the standard exception
    mapping.

### 7.18 Settings rules

1. Lookup set codes, sequence codes and field codes are trimmed and converted to upper case
   before validation. Lookup set codes allow letters, digits, dashes and underscores (2–40);
   sequence and field codes allow letters, digits and underscores only (2–40). Lookup set and
   sequence codes are unique across the catalogue; field codes are unique per entity type.
   Codes are immutable after creation.
2. A lookup set's module and a number sequence's module must resolve to a code in the module
   catalogue; the stored module is the catalogue code. Names are required (at most 100
   characters) and descriptions are optional (at most 300 characters); blank descriptions are
   stored as null.
3. Lookup option codes are trimmed, upper-cased, unique within the set and immutable; labels
   are required (at most 120 characters); sort order must be zero or more; options are returned
   ordered by sort order, then label (case-insensitive), then code. Options can only be added or
   edited while the parent set is Active.
4. Lookup sets, number sequences, custom fields and locales share the Active ⇄ Archived
   lifecycle: Archive requires Active and stores `ArchivedAt`; Restore requires Archived and
   clears it; editing any archived record (including its options) fails with the catalogue's
   locked error code (`settings.lookup.locked`, `settings.sequence.locked`,
   `settings.field.locked`, `settings.locale.locked`).
5. Number patterns are trimmed and upper-cased, 3–40 characters long, start with a letter or
   digit and contain only letters, digits, `-`, `_`, `/` and tokens. `{YYYY}`, `{YY}` and `{MM}`
   may each appear at most once, at most one number token such as `{####}` is allowed and it
   must contain 2–6 `#` characters; unknown or malformed tokens and patterns without exactly one
   number token fail with `settings.sequence.pattern`. Preview replaces the year and month
   tokens using the current year and month and left-pads the next number with zeroes to the
   number token length. Next number ranges from 1 to 999,999,999 and the reset policy is Never,
   Yearly or Monthly.
6. Custom field entity type (Lead, Customer, Property, Contract, Ticket, Project, Employee or
   Asset, matched case-insensitively and stored in canonical casing), field code and data type
   are fixed at creation and cannot be changed by update. Entity type and field code together
   are unique. A maximum length is stored only for Text fields, defaulting to 200 and ranging
   from 1 to 2,000; other data types reject it.
7. Select field options are trimmed, blank entries removed, must number 2–20, be unique
   (case-insensitive), at most 60 characters each and free of pipe characters and line breaks;
   they are stored pipe-joined. Other data types reject options. Defaults are trimmed; Text
   defaults are limited to the maximum length; Number defaults must parse as invariant decimals;
   Date defaults must be `yyyy-MM-dd`; Boolean defaults accept `true`/`false` in any casing and
   are stored lower case; Select defaults must match a configured option (stored with the
   option's casing). Sort order ranges from 0 to 9,999.
8. Locale codes follow BCP-47 style normalisation: underscores become dashes, the language is
   lower case (2–3 letters), two-letter regions are upper case, four-letter scripts are title
   case and other subtags are lower case; empty segments and invalid parts are rejected. Codes
   are unique and immutable. Names and native names are required (at most 80 characters).
   Date format, currency, time zone, decimal separator and direction must come from the
   localisation catalogue; a non-empty thousand separator must differ from the decimal
   separator. Blank thousand separators are stored as the empty string.
9. Exactly one active locale is the default. Creating the first locale makes it default
   automatically. Make default rejects an archived locale with `settings.locale.cannot_default`,
   clears the previous default and saves it before promoting the target in a second save so the
   unique default index is respected. Update cannot clear the default flag
   (`settings.locale.default_required`) and Archive rejects the default locale
   (`settings.locale.cannot_archive`).
10. List endpoints order Active rows before Archived rows and support paginated search:
    lookup sets and sequences by code within status; custom fields by entity type, sort order
    and label; locales with the default first, then by code within status. Lookup lists filter
    by module and status; sequences by module, reset policy and status; fields by entity type,
    data type and status; locales by direction and status.
11. Dashboard figures, charts and featured tables are derived live and never stored. Active
    counts cover Active records; lookup option totals cover options of every set; chart series
    cover all five field data types, all three reset policies and both text directions (including
    zero values) and group active lookup sets by module ordered by count descending then module
    name; RTL locales count active locales; featured lookup sets and sequences take five active
    rows as specified in FR-SET-140. The as-of date is the current UTC date.
12. Duplicate-code handlers reject collisions with the catalogue's `*.code` error ("…already
    exists."; lookup options use `settings.lookup.option.duplicate`). Domain error codes are
    prefixed `settings.lookup.*`, `settings.sequence.*`, `settings.field.*` and
    `settings.locale.*` and are surfaced through the standard exception mapping. The Settings
    module references only `Rems.SharedKernel` and `Rems.Core`, owns the `settings` schema and
    does not write other modules' tables.

---

## 8. Data requirements

### 8.1 Ownership and schemas

| Schema | Owner | Content |
|---|---|---|
| `core` | Administration | Users, roles, permissions, module grants, profile, sessions/refresh data |
| `audit` | Administration | Append-only audit entries and outbox messages |
| `prop` | Properties | Developments, phases, blocks, plots, status history, reservations |
| `crm` | CRM | Leads, activities, opportunities |
| `crx` | Customers | Customers, KYC documents, interactions |
| `sor` | Sales | Quotes, quote lines, contracts, contract lines, payment plans, instalments, payments, targets, discount requests |
| `acc` | Accounting | Accounts, journal entries, journal lines, sales invoices, invoice lines, receipts |
| `prc` | Procurement | Vendors, purchase orders, purchase order lines, goods receipts, goods receipt lines |
| `inv` | Inventory | Stores, items, stock movements, stock transfers and lines, stock counts and lines |
| `ivs` | Investment | Investors, investment vehicles, commitments, capital calls and lines, distributions and lines |
| `bud` | Budgeting | Budgets and budget lines |
| `ast` | Assets | Assets and maintenance records |
| `hr` | People / HR | Departments, employees, leave requests and timesheets |
| `documents` | Documents | Documents and versioned files |
| `messaging` | Messaging | Message templates, outbox messages and delivery events |
| `marketing` | Marketing | Marketing audiences and campaigns |
| `workspace` | Workspace | Delivery projects, tasks, snags and site diaries |
| `helpdesk` | Help Desk | Support tickets, knowledge articles and CSAT responses |
| `reports` | Reports | KPI definitions, saved views, export schedules and captured run history |
| `settings` | Settings | Lookup sets and options, number sequences, custom field definitions, locale settings |

No module writes another module's tables directly. Cross-module reads use Dapper projections or
core contracts (`ICustomerProvisioner`, `ISalesInventoryCoordinator`).

### 8.2 Core entities

| Entity | Key attributes |
|---|---|
| `AppUser` | Email, display name, job title, password hash, active flag, system-admin flag |
| `AppRole` | Code, name, description, system flag, active flag |
| `Permission` | Code, module, resource, action, description, sensitive flag |
| `Module` | Code, short code, name, description, route, sort order, core flag |
| `RolePermission` / `RoleModule` | Role bundles |
| `UserPermission` / `UserModule` | Direct grants and denies per user |
| `AppProfile` | Product name, short name, tagline, colours, locale, time zone, fiscal year, module-assignment policy |
| `AuditEntry` | Actor, time, action, entity, module, old/new values, IP, user agent, correlation, hashes |
| `OutboxMessage` | Event type, payload, occurred/processed timestamps, attempts, error |

### 8.3 Property entities

| Entity | Key attributes |
|---|---|
| `Development` | Code, name, city, region, address, description, status, coordinates, boundary GeoJSON |
| `Phase` | Development, code, name, start/end dates |
| `Block` | Phase, code, name |
| `Plot` | Development, phase/block, number, type, area, price, currency, status, facing, geometry, centroid |
| `PlotStatusHistory` | From, to, changed at/by, reason |
| `Reservation` | Reference, plot, customer identity, deposit, status, reserved/expires times, extensions |

### 8.4 CRM entities

| Entity | Key attributes |
|---|---|
| `Lead` | Name, contact, source, status, score, owner, interest, budget range, currency, consent, converted customer, lost reason |
| `LeadActivity` | Type, subject, notes, due/completed times, owner |
| `Opportunity` | Name, lead, stage, amount, currency, probability, expected close, owner |

### 8.5 Customer entities

| Entity | Key attributes |
|---|---|
| `Customer` | Number, type, names/company, contacts, address, profile, identification (encrypted), tax/BVN (encrypted), KYC status, risk, lifecycle, owner, source, credit limit, health, consent, preferences, portal fields |
| `KycDocument` | Type, reference, issue/expiry, status, verified by/at, rejection reason |
| `CustomerInteraction` | Channel, direction, subject, notes, outcome, duration, follow-up, actor |

### 8.6 Sales entities

| Entity | Key attributes |
|---|---|
| `Quote` | Number, customer/lead, development, plot, dates, currency, subtotal/discount/tax/total, status, rep, terms, notes, sent/accepted times, rejection reason |
| `QuoteLine` | Description, item type, reference, quantity, unit price, discount %, discount amount, tax, line total, sort |
| `Contract` | Number, customer, development, plot, quote/reservation, type, status, dates, currency, value, discount, tax, deposit, deposit-paid, rep, terms, special conditions, lifecycle timestamps/reasons |
| `ContractLine` | Description, item type, reference, quantity, unit price, discount, tax, line total, sort |
| `PaymentPlan` | Contract, deposit %, deposit amount, financed amount, count, frequency, start, escalation, grace, status, total scheduled |
| `Instalment` | Plan, contract, number, due date, amount due, amount paid, balance, status, paid at, late fee, notes |
| `InstalmentPayment` | Instalment, amount, paid at, reference, method, recorded by |
| `SalesTarget` | Period, start/end, scope, scope name/reference, amount, units, currency, notes |
| `DiscountRequest` | Quote/contract, type, value, reason, status, requester/time, decider/time, notes |

### 8.7 Accounting entities

| Entity | Key attributes |
|---|---|
| `GlAccount` | Code, name, type (Asset, Liability, Equity, Revenue, Expense), parent code, description, postable flag, active flag |
| `JournalEntry` | Number, date, description, reference, currency, source, source id, status, totals, posted by/at, lines |
| `JournalLine` | Account id/code/name, description, debit, credit |
| `SalesInvoice` | Number, customer, dates, currency, status, subtotal, tax, total, amount paid, balance, notes, journal entry, issued/voided times and reason, lines, receipts |
| `SalesInvoiceLine` | Description, quantity, unit price, tax amount, line total |
| `Receipt` | Number, invoice, customer, date, amount, method, reference, notes, journal entry |

### 8.8 Procurement entities

| Entity | Key attributes |
|---|---|
| `Vendor` | Number, name, category, status, contact, email, phone, tax id, address, notes |
| `PurchaseOrder` | Number, vendor, dates, currency, status, subtotal, tax, total, notes, issued by/at, cancelled at/reason, lines, receipts |
| `PurchaseOrderLine` | Description, spend category, quantity, unit price, tax amount, line total, quantity received |
| `GoodsReceipt` | Number, purchase order, vendor, date, received by, notes, lines |
| `GoodsReceiptLine` | Purchase order line, description, quantity |

### 8.9 Inventory entities

| Entity | Key attributes |
|---|---|
| `Store` | Number, name, kind, status, location, notes |
| `InventoryItem` | Code, name, category, unit, reorder level, unit cost, status, notes |
| `StockMovement` | Number, item, store, type, signed quantity, date, reference, notes |
| `StockTransfer` | Number, source store, destination store, date, status, notes, completed time, lines |
| `StockTransferLine` | Item, description, quantity |
| `StockCount` | Number, store, date, status, notes, completed time, lines |
| `StockCountLine` | Item, description, system quantity, counted quantity |

### 8.10 Investment entities

| Entity | Key attributes |
|---|---|
| `Investor` | Number, name, type, status, email, phone, country, notes |
| `InvestmentVehicle` | Number, name, asset class, target amount, currency, open/close dates, status, notes |
| `Commitment` | Number, investor, vehicle, amount, committed date, status, notes, withdrawn time |
| `CapitalCall` | Number, vehicle, date, due date, amount, purpose, status, issued/settled times, lines |
| `CapitalCallLine` | Commitment, investor, amount |
| `Distribution` | Number, vehicle, date, amount, type, status, approved/paid times, lines |
| `DistributionLine` | Commitment, investor, amount |

### 8.11 Budgeting entities

| Entity | Key attributes |
|---|---|
| `Budget` | Number, name, fiscal year, scope, scope name, currency, status, notes, approved/activated/closed times, lines |
| `BudgetLine` | Budget, account code, account name, line type, description, planned amount, notes |

### 8.12 Assets entities

| Entity | Key attributes |
|---|---|
| `Asset` | Number, name, category, location, custodian, serial number, purchase date/cost, currency, useful life, salvage value, status, notes, disposal time/proceeds/reason, maintenance records |
| `MaintenanceRecord` | Asset, description, type, status, scheduled date, started/completed times, vendor, cost, notes |

### 8.13 People / HR entities

| Entity | Key attributes |
|---|---|
| `Department` | Code, name, description, active flag, employees |
| `Employee` | Number, first/last name, email, phone, job title, department, employment type, hire date, base salary, housing/transport allowances, currency, annual leave days, status, exit date/reason, notes, leave requests, timesheets |
| `LeaveRequest` | Employee, type, start/end date, working days, reason, status, decided time, decision note |
| `Timesheet` | Employee, period start/end, regular hours, overtime hours, notes, status, submitted time, decided time, decision note |

### 8.14 Documents entities

| Entity | Key attributes |
|---|---|
| `Document` | Number, title, category, description, owner, linked-to reference, confidentiality, status, retention review date, tags, notes, submitted time, decided time, decision note, versions |
| `DocumentVersion` | Document, version number, file name, content type, size, content (bytes), SHA-256 checksum, notes, uploader, uploaded time |

### 8.15 Messaging entities

| Entity | Key attributes |
|---|---|
| `MessageTemplate` | Code, name, channel, subject, body, description, active flag |
| `Message` | Number, channel, recipient name and address, subject, body, template reference, related-to reference, scheduled date, status, sent/failed/cancelled times, failure reason, cancel reason, delivery events |
| `MessageDeliveryEvent` | Message, status, note, occurred time |

### 8.16 Marketing entities

| Entity | Key attributes |
|---|---|
| `MarketingAudience` | Code, name, segment, description, estimated size, active flag |
| `Campaign` | Number, name, channel, objective, audience reference, owner, start and end dates, budget, actual spend, leads generated, conversions, attributed revenue, description, notes, status, scheduled/started/completed/cancelled times, cancellation reason |

### 8.17 Workspace entities

| Entity | Key attributes |
|---|---|
| `WorkspaceProject` | Number, name, site, manager, start and target end dates, budget, description, notes, status, started/completed/cancelled times, cancellation reason |
| `ProjectTask` | Number, project, title, description, assignee, priority, due date, status, blocked reason, completed time |
| `Snag` | Number, project, title, description, location, raised by, assignee, severity, raised and due dates, status, resolution notes, resolved/closed times |
| `SiteDiary` | Number, project, entry date, weather, workforce count, work done, issues, author |

### 8.18 Help Desk entities

| Entity | Key attributes |
|---|---|
| `SupportTicket` | Number, subject, description, category, priority, channel, requester name and email, assignee, status, first responded time, response and resolution deadlines, pending reason, resolution summary, cancel reason, pending/resolved/closed/cancelled times |
| `KnowledgeArticle` | Number, title, category, author, summary, content, tags, status, published and archived times |
| `CsatResponse` | Ticket, rating, comment, submitted-by, submitted time (unique per ticket, immutable) |

### 8.19 Reports entities

| Entity | Key attributes |
|---|---|
| `KpiDefinition` | Number, name, category, description, catalogue metric code, direction, optional target value, status, archived time |
| `SavedReportView` | Number, name, description, catalogue dataset code, owner, shared flag, status, archived time |
| `ReportSchedule` | Number, name, catalogue dataset code, format, frequency, normalised recipients, status, next run time, last run time |
| `ReportRun` | Schedule reference, schedule number, schedule name, dataset, format, frequency, recipients, row count, run time, triggered-by (immutable snapshot) |

### 8.20 Settings entities

| Entity | Key attributes |
|---|---|
| `LookupSet` | Code, name, description, module code, status, archived time, ordered options |
| `LookupOption` | Lookup set reference, code, label, sort order, active flag |
| `NumberSequence` | Code, name, description, module code, pattern, next number, reset policy, status, archived time |
| `CustomField` | Entity type, field code, label, data type, description, required flag, maximum length, pipe-joined select options, default value, sort order, status, archived time |
| `LocaleSetting` | Code, name, native name, date format, currency code, time zone, decimal separator, thousand separator, direction, default flag, status, archived time |

### 8.21 Numbering

| Record | Format | Generation |
|---|---|---|
| Customer | `CUS-######` | Per organisation, atomic sequence |
| Quote | `QUO-YYYY-####` | Per year, atomic sequence |
| Contract | `CTR-YYYY-####` | Per year, atomic sequence |
| Invoice | `INV-YYYY-####` | Per year, atomic sequence |
| Journal | `JE-YYYY-####` | Per year, atomic sequence |
| Vendor | `VEN-####` | Per organisation, atomic sequence |
| Purchase order | `PO-YYYY-####` | Per year, atomic sequence |
| Goods receipt | `GRN-YYYY-####` | Per year, atomic sequence |
| Store | `STR-####` | Per organisation, atomic sequence |
| Inventory item | `ITM-####` | Per organisation, atomic sequence |
| Stock movement | `MOV-YYYY-####` | Per year, atomic sequence |
| Stock transfer | `TRF-YYYY-####` | Per year, atomic sequence |
| Stock count | `CNT-YYYY-####` | Per year, atomic sequence |
| Investor | `IVR-####` | Per organisation, atomic sequence |
| Investment vehicle | `IVS-YYYY-####` | Per year, atomic sequence |
| Commitment | `CMT-YYYY-####` | Per year, atomic sequence |
| Capital call | `CAL-YYYY-####` | Per year, atomic sequence |
| Distribution | `DST-YYYY-####` | Per year, atomic sequence |
| Budget | `BUD-YYYY-####` | Per year, atomic sequence |
| Asset | `AST-YYYY-####` | Per purchase year, atomic sequence |
| Employee | `EMP-####` | Per organisation, next number after the highest existing |
| Document | `DOC-YYYY-####` | Per year, next number after the highest existing |
| Message | `MSG-YYYY-####` | Per year, next number after the highest existing |
| Campaign | `CMP-YYYY-####` | Per year, next number after the highest existing |
| Audience | `AUD-####` | Per organisation, next number after the highest existing |
| Workspace project | `PRJ-YYYY-####` | Per year, next number after the highest existing |
| Project task | `TSK-YYYY-####` | Per year, next number after the highest existing |
| Snag | `SNG-YYYY-####` | Per year, next number after the highest existing |
| Site diary | `SD-YYYY-####` | Per year, next number after the highest existing |
| Ticket | `TKT-YYYY-####` | Per year, next number after the highest existing |
| Knowledge article | `KB-YYYY-####` | Per year, next number after the highest existing |
| KPI definition | `KPI-YYYY-####` | Per year, next number after the highest existing |
| Saved view | `RPT-YYYY-####` | Per year, next number after the highest existing |
| Export schedule | `EXP-YYYY-####` | Per year, next number after the highest existing |
| Reservation | Module-defined reference | Per organisation |

Numbers are immutable, unique and never reused, including after cancellation.

### 8.22 Audit and history

- Every change writes an audit row through a `SaveChangesInterceptor`.
- Rows include `PrevHash` and `RowHash`; the next row's previous hash must equal the prior row's
  hash.
- Verification walks the chain in order and reports the first mismatch.
- Old and new values are JSON; sensitive fields are masked before writing.
- Audit rows are append-only; no update or delete path exists in the application.
- Plot status history, KYC decisions, payment receipts, contract lifecycle timestamps, leave
  and timesheet decisions, document versions and review decisions, message delivery events,
  campaign lifecycle timestamps with cancellation reasons, project, task and snag lifecycle
  timestamps with cancellation, blocked and resolution reasons, and ticket lifecycle timestamps
  with SLA deadlines, pending, resolution and cancellation reasons, knowledge publish/archive
  times and CSAT responses, KPI, saved view, export schedule and captured run changes with
  archive/restore times, next and last run times, and immutable run snapshots, and lookup set,
  lookup option, number sequence, custom field and locale setting changes with archive and
  restore times and default-locale changes provide business-level history in addition to the
  audit chain.

### 8.23 Concurrency and integrity

- Aggregate roots carry a row version for optimistic concurrency.
- Unique filtered indexes prevent a second live contract for the same plot and a second default
  locale; lookup set, sequence and locale codes are uniquely indexed and field entity/code pairs
  are unique.
- Foreign keys and check-like domain validation protect referential and financial integrity.
- Cross-module identifiers are stored as GUIDs without database foreign keys across schemas,
  preserving module independence.
- Transactions cover multi-table writes (contract + lines, plan + instalments, payment +
  receipt).

### 8.24 Sensitive data

| Data | At rest | In API | In audit |
|---|---|---|---|
| Identification number | AES-256-GCM encrypted | Masked unless authorised | Masked |
| BVN | AES-256-GCM encrypted | Masked unless authorised | Masked |
| Tax ID | Plain | Masked unless authorised | Masked |
| Password | ASP.NET Core password hash | Never returned | Never logged |
| JWT signing key | Configuration/secret store | Never returned | Never logged |

### 8.25 Retention

- Business records (contracts, payments, KYC decisions, audit) are retained for the statutory
  period defined by the organisation, with legal hold support planned.
- Soft-deleted records remain recoverable and auditable.
- Audit evidence must not be purged while related business records are within retention.

---

## 9. Non-functional requirements

### 9.1 Performance

| ID | Requirement | Target |
|---|---|---|
| NFR-PERF-001 | Read API latency | p95 < 300 ms |
| NFR-PERF-002 | Write API latency | p95 < 500 ms |
| NFR-PERF-003 | Payment schedule generation (120 instalments) | < 100 ms |
| NFR-PERF-004 | Dashboard first load | < 3 s on a standard connection |
| NFR-PERF-005 | List pages | Paginated; no unbounded table scans |
| NFR-PERF-006 | Search | Indexed columns; response < 500 ms at 100k rows |

### 9.2 Scalability

- Horizontal scaling of the stateless API behind a load balancer.
- Database indexing on tenant-independent keys, statuses, dates and search columns.
- Read models via Dapper can be materialised or cached without changing handlers.
- Target working set: 100+ concurrent users, 100k plots, 250k contracts, 5M instalments per
  organisation.

### 9.3 Availability and recovery

| ID | Requirement | Target |
|---|---|---|
| NFR-AVL-001 | Monthly availability | 99.9% |
| NFR-AVL-002 | Recovery point objective | ≤ 15 minutes |
| NFR-AVL-003 | Recovery time objective | ≤ 4 hours |
| NFR-AVL-004 | Backups | Daily full, frequent transaction-log backups; restore tested quarterly |
| NFR-AVL-005 | Health endpoint | Reports API and database readiness |

### 9.4 Security

| ID | Requirement |
|---|---|
| NFR-SEC-001 | All traffic over TLS in non-development environments. |
| NFR-SEC-002 | JWT signed with a strong key from a secret store; short-lived access tokens with refresh planned. |
| NFR-SEC-003 | Passwords hashed with ASP.NET Core Identity's password hasher; no plaintext storage. |
| NFR-SEC-004 | Authorisation enforced server-side on every module endpoint. |
| NFR-SEC-005 | Least privilege by default; explicit module assignment required. |
| NFR-SEC-006 | Sensitive identifiers encrypted at rest and masked in responses. |
| NFR-SEC-007 | Input validation at UI, application and domain layers. |
| NFR-SEC-008 | Parameterised SQL only; no string-concatenated queries. |
| NFR-SEC-009 | CORS restricted to configured client origins. |
| NFR-SEC-010 | Security headers and rate limiting at the edge (production). |
| NFR-SEC-011 | Dependency licences reviewed; no monetised runtime packages. |
| NFR-SEC-012 | Audit of access changes, authentication events and privileged actions. |

### 9.5 Usability and accessibility

- Consistent navigation, terminology and visual hierarchy across modules.
- Clear empty, loading, error and success states.
- Confirmation or reason capture for destructive and financial actions.
- Keyboard access to primary flows; visible focus; labelled inputs.
- Target WCAG 2.1 AA for colour contrast and semantics.
- Responsive layout usable on a phone at a site viewing.

### 9.6 Compatibility

- Current evergreen Chrome, Edge, Firefox and Safari.
- Blazor WebAssembly requires a modern browser with WebAssembly support.
- API is JSON over HTTPS and versioned under `/api/v1`.

### 9.7 Maintainability

- Vertical slices with one feature per folder.
- Dependency direction enforced by architecture tests.
- No repository layer, no AutoMapper, no mediator package.
- Central package management and a single build.
- Migrations are additive and applied automatically on startup in development.
- Structured logs with correlation identifiers.

### 9.8 Observability

- Serilog request logging with method, path, status and duration.
- Slow-request warnings from the dispatcher pipeline.
- Correlation id propagated to audit rows.
- Health endpoint for liveness/readiness.
- Audit verification endpoint for integrity checks.

### 9.9 Compliance and privacy

- Lawful basis and consent recorded for marketing.
- Data minimisation: collect only what the process needs.
- Subject access and erasure handled through retention and masking policy; hard delete is not
  exposed.
- Financial and KYC evidence retained according to statute.
- Access to sensitive data is itself audited.

---

## 10. Integration requirements

### 10.1 Internal module contracts

| Contract | Provider | Consumer | Purpose |
|---|---|---|---|
| `ICustomerProvisioner` | Customers | CRM | Convert a lead into a customer without an assembly reference |
| `ISalesInventoryCoordinator` | Properties | Sales | Mark a plot sold on activation and return it to market on cancellation |
| `IApplicationDbContext` | Core | All modules | Persistence without a repository layer |
| `ISender` / pipeline | Core | All modules | Dispatch, authorisation, validation and timing |
| Dapper directory | Sales | Properties, Customers, Core | Cross-module read models for quotes, contracts and dashboards |
| Dapper directory | Budgeting | Accounting | Posted-journal actuals by account and month for variance |

### 10.2 External integrations (planned)

| Integration | Direction | Phase |
|---|---|---|
| Payment gateway / bank feed | Inbound receipts and reconciliation | Phase 2 |
| Email / SMS / WhatsApp | Outbound notifications and reminders | Phase 2 |
| Document e-signature and external sharing | Contract, policy and KYC evidence signing | Phase 2 |
| External ledger / ERP export | Outbound journals and balances | Phase 2 |
| Mapping tiles | Development and plot maps | Phase 2 (permissive provider) |
| Identity provider (OIDC/SAML) | Enterprise single sign-on | Phase 3 |
| BI / warehouse | Read-only analytics | Phase 3 |

No integration may become a hard dependency of the core sales flow; each must be retryable and
auditable.

### 10.3 API standards

- Base path `/api/v1`.
- JSON request/response; camelCase.
- Bearer authentication.
- Pagination via `page` and `pageSize`; bounded maximum page size.
- Search via `search`; module-specific filters as query parameters.
- Errors as RFC 7807 problem details with a stable code.
- `201 Created` with a location for creates; `204 No Content` for deletes.
- OpenAPI available at `/openapi` and Scalar UI at `/scalar/v1`.

---

## 11. Reporting and KPIs

### 11.1 Phase 1 dashboards

| Dashboard | Content |
|---|---|
| Platform dashboard | Available plots, active reservations, open leads, pipeline value, plots by status, module list |
| Sales dashboard | Contracted value, collected, outstanding, average contract, bookings by month, contracts by status, target attainment, rep leaderboard, top developments, overdue instalments |
| Customer summary | Total, active, KYC pending, high risk |
| Procurement dashboard | Committed spend, received value, spend this month, open orders, pending receipts, active vendors, spend by month/category, top vendors |
| Inventory dashboard | Stock value, low-stock count, movements this month, active stores, value by category, movements by month, low-stock items, recent movements |
| Investment dashboard | Committed capital, capital called, distributions paid, active investors, committed capital by vehicle, calls by month, recent calls, recent distributions |
| Budgeting dashboard | Planned revenue, planned expense and capital, actual spend, planned/actual surplus, net variance, planned amount by type, actual spend by month, recent budgets, unfavourable lines |
| Assets dashboard | Total cost, net book value, accumulated depreciation, open maintenance and due-soon jobs, cost by category, maintenance spend by month, recent additions, upcoming maintenance |
| Documents dashboard | Total documents and versions, in review, approved, retention due, documents by category, versions uploaded by month, recent documents, retention watch |
| Messaging dashboard | Total, queued, sent, failed and cancelled messages, template and active-template counts, messages by channel, messages by month, recent messages, open queue |
| Marketing dashboard | Total, active and completed campaigns, total and active audiences, total budget and spend, leads, conversions, attributed revenue, campaigns by channel, spend by month, recent campaigns, top campaigns |
| Workspace dashboard | Total, planned, active, on-hold and completed projects, total and active project budget, total, open, blocked and completed tasks, total, open, resolved and critical snags, total and this-month site diaries, projects by status, tasks by status, open snags by severity, site diaries by month, recent projects, priority snags |
| Help Desk dashboard | Total, open, new, in-progress, pending, resolved, closed and cancelled tickets, critical open tickets, open SLA breaches, SLA met/breached tickets, SLA compliance rate, knowledge articles (total, published, draft, archived), CSAT responses, average score, satisfied responses, satisfaction rate, tickets by status, tickets by priority, tickets created by month, CSAT by rating, recent tickets, priority tickets |
| Reports dashboard | KPIs (total, active, archived, on track, off track, no target), saved views (total, active, archived, shared), schedules (total, active, paused), runs (total, this month), KPIs by category, KPI health, schedules by frequency, runs by month, priority KPIs, recent runs |
| Settings dashboard | Lookup sets (total, active, archived) and options (total, active, inactive), sequences (total, active, archived), custom fields (total, active, archived, required), locales (total, active, archived, RTL, default), lookup sets by module, custom fields by data type, sequences by reset policy, locales by direction, featured lookup sets, featured sequences |

The `/` home dashboard is role-aware: a user with Marketing and `marketing.dashboard.read`
receives the marketing dashboard view, otherwise a user with Workspace and
`workspace.dashboard.read` receives the workspace dashboard view, otherwise a user with Help Desk
and `helpdesk.dashboard.read` receives the help desk dashboard view, otherwise a user with Reports
and `reports.dashboard.read` receives the reports dashboard view, otherwise a user with Settings
and `settings.dashboard.read` receives the settings dashboard view, and every other user keeps
the generic platform dashboard. All home views show four stat cards in one row.

### 11.2 KPI definitions (Phase 1)

| KPI | Definition |
|---|---|
| Contracted value | Sum of `ContractValue` for contracts in Active, Completed or Suspended status as displayed |
| Collected | Sum of instalment payments recorded against active contracts |
| Outstanding | Scheduled amount minus collected |
| Average contract value | Contracted value ÷ contract count |
| Target attainment | Contracted value in the target period ÷ target amount |
| Overdue | Instalments with due date before today and a positive balance |
| Pipeline value | Sum of open opportunity amounts |
| Available plots | Plots in Available status |
| KYC pending | Customers whose KYC status is Pending or Not Started |
| Committed capital | Sum of active commitments across all vehicles |
| Capital called | Sum of issued and settled capital call amounts |
| Distributions paid | Sum of distributions in Paid status |
| Active investors | Investors in Active status, eligible for new commitments |
| Planned budget | Sum of active-budget line amounts by type for the fiscal year |
| Budget actual | Posted journal balance for active-budget accounts: revenue credit less debit, spend debit less credit |
| Budget variance | Actual surplus less planned surplus; a line is favourable by revenue or spend direction |
| Asset cost | Sum of purchase cost for every asset on the register, including disposed assets |
| Accumulated depreciation | Sum of each asset's straight-line charge to date, capped at its depreciable base; a disposed asset counts its full depreciable base |
| Net book value | Asset cost less accumulated depreciation; zero for a disposed asset |
| Open maintenance | Jobs in Scheduled or In progress status across the register |
| Due-soon maintenance | Open jobs scheduled within the next 30 days |
| Maintenance spend | Sum of completed maintenance cost for the current calendar year |
| Retention due (documents) | Non-archived documents whose retention review date is on or before today plus 90 days |
| Active projects | Workspace projects in Active status |
| Project budget | Sum of budget across all workspace projects, including planned, completed and cancelled work |
| Active project budget | Sum of budget for workspace projects in Active status |
| Open tasks | Workspace tasks whose status is To do, In progress or Blocked |
| Open snags | Snags in Open or In progress status |
| Site diaries (this month) | Site diary entries whose entry date falls in the current calendar month |
| Open tickets | Tickets in New, In progress or Pending status |
| Open SLA breaches | Open tickets whose derived SLA state is Breached |
| SLA compliance rate | SLA met tickets ÷ (met + breached tickets) × 100, excluding Cancelled, rounded to one decimal place |
| SLA met / breached tickets | Resolved or Closed tickets resolved on or before the resolution deadline (met) or after it (breached), using the derived SLA state |
| CSAT average | Mean rating across all recorded CSAT responses, rounded to two decimal places |
| CSAT satisfaction rate | Responses rated 4 or 5 ÷ all responses × 100, rounded to one decimal place |
| Published articles | Knowledge articles in Published status |
| Contracted sales value | Sum of contract value for sale contracts in Active status |
| Collections outstanding | Unpaid balance across all instalments |
| Overdue collections | Unpaid balance on instalments past their due date |
| Open pipeline value | Probability-weighted value of open opportunities |
| Plots sold / available plots | Plots with a sold or available status in Properties |
| Active customers | Customer records in Active status |
| Open tickets | Support tickets in New, In progress or Pending status |
| SLA compliance rate (metric) | Share of tickets meeting their SLA target, as evaluated by the reports metric catalogue |
| CSAT average (metric) | Mean rating across recorded CSAT responses |
| Open snags / active projects | Workspace snags in Open or In progress, and projects in Active status |
| Attributed campaign revenue | Attributed revenue recorded across campaigns |
| Asset register cost | Purchase cost of assets on the register |
| Leads won | CRM leads marked as won |
| Active headcount | Employees in Active status |

### 11.3 Planned reports

- Bookings by development, rep, channel and period.
- Discount and price-realisation analysis.
- Cancellation and refund analysis.
- Payment-plan mix and compliance.
- Sales cycle and conversion funnel.
- Backlog (signed but not handed over).
- Revenue recognised versus deferred.
- Title transfer and handover status.
- Rolling forecast, multi-year budget and budget-versus-commitment reports.
- Fixed-asset register and depreciation schedule by category and period.
- Maintenance cost analysis by asset, vendor and type, and asset replacement planning.

---

## 12. Assumptions

1. The organisation operates a single legal entity in one base currency per deployment; contracts
   may carry a currency code but exchange-rate policy is deferred.
2. Users have unique email addresses and are created by an administrator; self-registration is
   not offered.
3. The organisation defines its own roles and module assignments during onboarding.
4. Plot inventory is entered and maintained in Properties; Sales does not create plots.
5. A customer may exist before a contract, but a contract requires an existing customer record.
6. KYC verification is a manual decision by an authorised officer in Phase 1.
7. Discounts are requested and decided inside the platform; the accounting effect is recorded in
   Phase 2.
8. Contracts are generated from data in the platform; document templating is Phase 2.
9. The deployment provides TLS, backups and monitoring at the infrastructure layer.
10. Browser clients have network access to the API and can store a session token.
11. The default fiscal year starts in January and can be configured.
12. The platform is English-first; additional locales are a configuration and content task.

---

## 13. Dependencies

| Dependency | Type | Impact if unavailable |
|---|---|---|
| .NET 10 runtime and SDK | Technical | Cannot build or run |
| SQL Server 2019+ (LocalDB in development) | Technical | No persistence, migrations or audit |
| Modern browser with WebAssembly | Technical | Client cannot run |
| TLS certificate and DNS | Operational | Production access blocked |
| Organisational role and approval policy | Business | Access model and approval routes cannot be finalised |
| Chart of accounts and revenue policy | Business | Default account mapping must be confirmed before production posting |
| KYC and retention policy | Compliance | Customer onboarding and retention rules incomplete |
| Payment and messaging providers | Commercial | Collections automation deferred |

---

## 14. Constraints

1. **No monetised packages.** AutoMapper, MediatR, MassTransit, Hangfire, Duende, QuestPDF,
   Google Maps/Mapbox, Telerik/DevExpress/Syncfusion, FluentAssertions 8+, ImageSharp 3+ and
   EPPlus 5+ are prohibited. The build uses permissively licensed libraries only.
2. **No repository layer.** Handlers use `IApplicationDbContext` or Dapper directly.
3. **No multitenancy.** One deployment serves one organisation.
4. **Single shared DbContext.** Module schemas provide logical isolation.
5. **Product name is configuration.** The default is "Real Estate Management System"; the legacy
   working name must not appear in the product.
6. **Server-side enforcement.** UI hiding is never the only control.
7. **Additive migrations.** Existing audit rows must not be deleted or rewritten.
8. **CQRS with vertical slices.** New features follow the established folder and dispatcher
   pattern.

---

## 15. Risks and mitigations

| ID | Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|---|
| R-01 | Duplicate plot sale under concurrency | Medium | High | Unique live-contract rule, row versions, activation transaction, tests |
| R-02 | Discount applied without authority | Medium | High | Mandatory request/reason, permission gate, audit; threshold engine Phase 2 |
| R-03 | Payment schedule rounding mismatch | Medium | Medium | Deterministic allocation, final-instalment absorption, unit tests |
| R-04 | Access misconfiguration exposes data | Medium | High | Allow-list default, deny precedence, server enforcement, audit, review report |
| R-05 | Audit chain tampering goes unnoticed | Low | High | Hash chain, verify endpoint, restricted DB permissions, monitoring |
| R-06 | Sales depends on unstable cross-module reads | Medium | Medium | Dapper read models and narrow contracts; no assembly coupling |
| R-07 | Manual invoice capture creates a reconciliation gap with sales contracts | High | Medium | Ledger, AR and trial balance are live; automated contract-to-invoice posting is a Phase 2 item |
| R-08 | Sensitive KYC data leakage | Low | High | Encryption, masking, permission gate, audit of access |
| R-09 | Performance degrades with instalment volume | Medium | Medium | Indexes, pagination, projections, query review, load tests |
| R-10 | Scope creep across nineteen modules | High | Medium | Phase gates, catalogue placeholders, change control |
| R-11 | Key-person dependency | Medium | Medium | Documentation, architecture tests, code review, runbooks |
| R-12 | Browser/service-worker staleness after deploy | Medium | Low | Cache-busting, service-worker update policy, smoke tests |

---

## 16. Acceptance criteria

### 16.1 Platform

- [x] A user can sign in, restore a session and sign out.
- [x] The configured product name, tagline and colours render across the shell.
- [x] Navigation contains only modules the user is assigned.
- [x] An unassigned module's API returns 403.
- [x] A user can hold multiple roles and direct permissions.
- [x] Explicit deny overrides role-derived access.
- [x] An administrator can create a user, assign roles and set a module allow-list.
- [x] An administrator can edit branding without a rebuild.
- [x] Every audited change records actor, time, IP, entity and values.
- [x] Audit chain verification succeeds on an untampered database.
- [x] Lists paginate and search across implemented modules.
- [x] The UI is responsive and the sidebar is a white surface matching the cards.

### 16.2 Properties

- [x] A development and plot can be created and listed.
- [x] A plot can be reserved, extended, cancelled and expired.
- [x] A plot status transition writes history.
- [x] A plot cannot be sold unless reserved or allocated.
- [x] Plot geometry and centroid are stored for mapping.

### 16.3 CRM

- [x] A lead can be created, progressed and marked lost with a reason.
- [x] Activities can be logged and completed.
- [x] A lead can be converted to a customer idempotently.
- [x] Opportunities appear on the pipeline.

### 16.4 Customers

- [x] Individual and company customers can be created and searched.
- [x] KYC documents can be added, verified and rejected with a reason.
- [x] Interactions are recorded across channels.
- [x] The 360° view combines profile, KYC, interactions, leads and reservations.
- [x] Identification and BVN are encrypted at rest and masked without permission.
- [x] Customer lifecycle changes require a reason where policy demands it.

### 16.5 Sales

- [x] A quote can be created with lines and a generated number.
- [x] A quote can be sent, accepted, rejected and converted to a contract.
- [x] An expired quote cannot be sent, accepted or converted.
- [x] A contract can be created, submitted, activated, suspended, resumed, cancelled and completed.
- [x] A second live contract for the same plot is rejected.
- [x] Activation marks the plot sold; cancellation returns it to market.
- [x] A payment plan can be previewed and created with a correct schedule.
- [x] Schedule instalments sum to the financed amount.
- [x] A payment can be recorded and updates paid, balance and status.
- [x] A deposit can be recorded once and must meet the contractual amount.
- [x] Targets can be created, listed, updated and deleted with scope validation.
- [x] A discount can be requested, approved and rejected with an audit trail.
- [x] The sales dashboard shows contracted, collected, outstanding, target and leaderboard data.
- [x] Sales lookups return customers, developments, plots and users.

### 16.6 Investment

- [x] An investor can be created, edited, listed and filtered by type and status.
- [x] An investment vehicle can be created, edited and moved through Draft, Open, Closed and Completed.
- [x] A commitment can be created only against an Open vehicle and cannot exceed the remaining target.
- [x] A commitment can be withdrawn while no capital has been called.
- [x] A capital call allocates pro-rata across active commitments and its lines sum to the call amount.
- [x] A call can be issued, settled and cancelled before settlement.
- [x] A distribution can be created, approved, paid and cancelled before payment with pro-rata lines.
- [x] The investment dashboard shows committed, called, distributed and active-investor figures with bar/line charts.
- [x] An unassigned module API (CRM, Inventory) returns 403 for the fund-only account.

### 16.7 Budgeting

- [x] A budget can be created with a generated number, fiscal year, scope and currency.
- [x] Lines can be added, edited and removed only while the budget is Draft.
- [x] Duplicate accounts and non-positive amounts are rejected.
- [x] Approval requires at least one line; the budget then moves through Approved, Active and Closed.
- [x] A draft, approved or active budget can be cancelled.
- [x] Actuals come from posted Accounting journals and drive line and budget variance.
- [x] The budgeting dashboard shows planned, actual and variance figures with bar/line charts.
- [x] A budget manager can view budgeting but the ledger APIs are unavailable without their module.

### 16.8 Assets

- [x] An asset can be created with a generated number and appears on the register with derived depreciation.
- [x] Purchase cost, useful life and salvage validation rejects impossible economics.
- [x] Straight-line depreciation starts at purchase, caps at the depreciable base and leaves the salvage value as net book value.
- [x] A maintenance job can be scheduled, edited, started, completed and cancelled with the asset status following the lifecycle.
- [x] Disposal requires a reason, records proceeds, writes the asset down to zero and is blocked by open maintenance.
- [x] A disposed asset cannot be edited, maintained or disposed again.
- [x] The assets dashboard shows cost, depreciation and maintenance figures with bar/line charts.
- [x] An asset manager can use Assets while ledger and sales APIs return 403.

### 16.9 People / HR

- [x] A department and an employee can be created, and the employee receives a generated `EMP-` number.
- [x] Employee profile validation rejects impossible economics, missing identity and duplicate email.
- [x] An employee can be suspended, resumed and exited; an exited employee cannot be edited, given leave or given a timesheet.
- [x] Leave is counted in Monday-to-Friday working days and follows Pending → Approved/Rejected or Cancelled.
- [x] Rejection requires a note and only approved annual leave counts towards leave taken.
- [x] A timesheet can be logged, edited as a draft, submitted and approved or rejected, with a reason on rejection.
- [x] Payroll prorates approved unpaid leave across the month's working days, caps the deduction at gross and derives net payable.
- [x] The people dashboard shows headcount, monthly payroll, leave today and open timesheets with bar/line charts.
- [x] An HR manager can use People while ledger, procurement and sales APIs return 403.

### 16.10 Documents

- [x] A document can be registered and receives a generated `DOC-` number; draft fields validate and only drafts can be edited.
- [x] A file version can be uploaded through multipart form data, stores the real bytes with a SHA-256 checksum and downloads back byte-for-byte.
- [x] Submission requires at least one version; rejection requires a reason and returns the document to Draft with the decision note recorded.
- [x] Approval allows only archiving; an archived document hides the upload box and a new version is rejected.
- [x] Uploading a new version on an approved or in-review document returns it to Draft and increments the version number.
- [x] The documents dashboard shows totals, in-review, approved and retention-due counts (non-archived within 90 days, including past dates), category and monthly upload charts, recent documents and retention watch.
- [x] The Library and Archive tabs fit without horizontal scrolling, keep the filter toolbar on one line and show five key columns.
- [x] A document controller can use Documents while ledger and HR APIs return 403, and an HR user receives 403 on the documents API.

### 16.11 Messaging

- [x] A template can be created with a unique code, edited, deactivated and activated; duplicate codes and invalid fields are rejected.
- [x] An inactive or wrong-channel template cannot be used to compose a message.
- [x] A message receives a generated `MSG-` number; recipient address validation follows the selected channel.
- [x] Selecting a template fills the compose form, renders `{{name}}`, `{{recipient}}` and `{{reference}}`, and a blank subject or body falls back to the template at save time.
- [x] Only queued messages can be edited; sent and failed require Queued and failed requires a reason.
- [x] Retrying a failed message requeues it and clears the failure; queued or failed messages can be cancelled with an optional reason.
- [x] The delivery history lists every transition with status, note and timestamp.
- [x] The messaging dashboard shows total/queued/failed/templates, channel and monthly charts, recent messages and the open queue.
- [x] The Templates and Outbox tabs fit without horizontal scrolling, keep the filter toolbar on one line and show five key columns.
- [x] A messaging officer can use Messaging while other module APIs return 403; an unassigned user receives 403 and a forbidden page.

### 16.12 Marketing

- [x] An audience can be created with a generated `AUD-` code, edited, deactivated and activated; invalid fields are rejected and inactive audiences cannot be used for campaigns.
- [x] A campaign can be created with a generated `CMP-` number, an active audience and date and budget validation; new campaigns start Draft.
- [x] Draft and Scheduled campaigns can be edited; scheduling, starting, completing and cancelling with an optional reason follow the lifecycle rules, record timestamps and lock terminal states.
- [x] Results can be recorded on Active or Completed campaigns only, with leads, conversions, attributed revenue and actual spend validated.
- [x] The marketing dashboard shows campaign, audience, budget, spend and attributed-revenue totals with channel and monthly spend charts, recent campaigns and top campaigns.
- [x] The Campaigns and Audiences tabs fit without horizontal scrolling, keep the filter toolbar on one line and show five key columns.
- [x] A marketing officer can use Marketing while messaging, documents and other module APIs return 403; an unassigned user receives 403 and a forbidden page.
- [x] The audit trail records audience changes, campaign lifecycle transitions and results capture.

### 16.13 Workspace

- [x] A project can be created with a generated `PRJ-` number and validated fields, edited while Planned, Active or On hold, activated, placed on hold and resumed, completed, and cancelled with an optional reason; Completed and Cancelled projects lock editing and only Active projects can be held or completed.
- [x] Cancelled projects reject new tasks, snags and site diaries and are excluded from the project options lookup.
- [x] Tasks and snags can be created against a non-cancelled project with generated `TSK-` and `SNG-` numbers and validated fields; tasks move through the task lifecycle and completed tasks lock editing; snags move through the snag lifecycle with mandatory resolution notes, reopen clears resolution data and resolved or closed snags lock editing.
- [x] Site diary entries can be created with a generated `SD-` number, edited, soft-deleted and viewed in detail; entry date, weather, workforce count, work done, issues and author are validated.
- [x] The workspace dashboard shows project, budget, task, snag and diary totals with project status, task status, open-snag severity and monthly diary charts, recent projects and priority open snags.
- [x] The Overview, Projects, Tasks, Snags and Site diaries tabs fit without horizontal scrolling, keep filter toolbars on one line and show five key columns; Overview "View all" and dashboard cards switch to the relevant tab, and snag detail shows a distinct "Close snag" action alongside the modal dismiss.
- [x] A workspace manager can use Workspace while marketing, messaging and other module APIs return 403; marketing officers and estate managers receive the matching 403 responses, and the role-aware home dashboard shows rich marketing or workspace views with four stat cards in one row.
- [x] The audit trail records project, task, snag and site diary changes and lifecycle transitions.

### 16.14 Help Desk

- [x] A ticket can be created with a generated `TKT-` number, validated fields and stored response and resolution deadlines derived from the priority SLA policy; new tickets start New.
- [x] Tickets can be edited only while open, move through the full lifecycle with required pending reason and resolution summary, reopen from Resolved or Closed, cancel with an optional reason, and lock editing on Closed and Cancelled.
- [x] Priority changes on an open ticket recalculate the response deadline only when no first response exists and always recalculate the resolution deadline; resolved, closed and cancelled tickets are not recalculated.
- [x] Derived SLA state reports On track, Breached, Met, Closed (Cancelled) as specified, including overdue open response and resolution breaches.
- [x] Knowledge articles receive a generated `KB-` number, start Draft, publish, archive and republish; archived articles are locked from editing with the republish-required message.
- [x] CSAT can be recorded once per resolved or closed ticket with rating 1–5, comment and submitted-by limits; duplicates return 409 and non-resolved/closed tickets return `helpdesk.csat.ticket_state`.
- [x] The help desk dashboard shows ticket status, priority, monthly volume and CSAT rating charts plus recent and priority ticket tables and all derived totals.
- [x] The Overview, Tickets, Knowledge base and CSAT tabs fit without horizontal scrolling, keep filter toolbars on one line and show five key columns; archived article edits are blocked in the UI, ticket detail shows CSAT with a record-feedback shortcut and CSAT detail links to its ticket.
- [x] A help desk manager can use Help Desk while marketing, workspace and other module APIs return 403; other role accounts receive 403 on Help Desk and the home dashboard shows the help desk rich view when neither marketing nor workspace applies, with four stat cards in one row.
- [x] The audit trail records ticket, knowledge article and CSAT changes and lifecycle transitions.

### 16.15 Reports

- [x] KPI definitions receive a generated `KPI-` number, validate name, category, metric, direction, description and target, start Active and derive health as On track, Off track or No target from live metric values and target direction.
- [x] KPIs archive from Active with a stored archive time, reactivate from Archived, and reject edits while archived with `reports.kpi.locked`.
- [x] Saved views receive a generated `RPT-` number, validate name, dataset, owner, description and sharing, start Active, archive, restore and reject edits while archived with `reports.view.locked`.
- [x] Six whitelisted datasets and sixteen catalogue metrics are evaluated live through Dapper with fixed parameterised read-only SQL; callers pass only catalogue codes and the module references no other module assembly.
- [x] Saved view results preview live rows (first 25 in the UI), and CSV/Excel export downloads `RPT-YYYY-####-dataset-yyyyMMdd.csv`/`.xlsx` built in-house, with an exposed `Content-Disposition` header and `reports.export.format` for invalid formats.
- [x] Export schedules receive a generated `EXP-` number, normalise comma/semicolon-separated recipient emails, compute `NextRunAt` on create and resume, clear it on pause, recompute it on edit only when an active schedule changes frequency and stay paused when edited while paused.
- [x] Run now evaluates the dataset row count, captures an immutable run snapshot, updates `LastRunAt`, fills a missing `NextRunAt` for active schedules and returns the run; run history is read-only, newest first, with search and schedule filter.
- [x] The reports dashboard shows KPI health and category, schedule frequency and monthly run charts plus priority KPI and recent run tables with all derived totals.
- [x] The Overview, KPI library, Saved views, Schedules and Run history tabs fit without horizontal scrolling, keep filter toolbars on one line and show five key columns; detail modals support lifecycle actions, result preview, export download, run now and view runs.
- [x] A reports analyst can use Reports while help desk, workspace and other module APIs return 403; the home dashboard shows the reports rich view when marketing, workspace and help desk do not apply, with four stat cards in one row.
- [x] The audit trail records KPI, saved view, export schedule and run changes and lifecycle transitions.

### 16.16 Settings

- [x] Lookup sets validate code, name, description and module, enforce unique codes, manage ordered options with unique codes and active flags, and archive and restore with archived edits blocked by `settings.lookup.locked`.
- [x] Number sequences validate pattern tokens, next number and reset policy, preview zero-padded numbers with the current year and month, enforce unique codes and block edits while archived with `settings.sequence.locked`.
- [x] Custom fields validate entity type, field code, data type, required flag, text maximum length, select options and typed defaults, keep entity type, field code and data type immutable, enforce one field code per entity and block edits while archived with `settings.field.locked`.
- [x] Locale settings normalise BCP-47 codes, validate catalogue date formats, currencies, time zones, separators and direction, maintain a single default that cannot be cleared or archived, and block edits while archived with `settings.locale.locked`.
- [x] The settings dashboard shows lookup, sequence, custom field and locale totals, four charts, featured lookup sets and sequences and latest activity; the `/settings` page has Overview, Lookups, Sequences, Custom fields and Localisation tabs with four stat cards in one row, single-line toolbars and five-column paged tables with View actions.
- [x] A settings administrator can use Settings while reports, CRM and help desk APIs return 403; other role accounts receive 403 on Settings with no Settings navigation link; the home dashboard shows the settings rich view when marketing, workspace, help desk and reports do not apply; and administration branding at `/admin/settings` remains available to the platform administrator.
- [x] The audit trail records lookup set, lookup option, number sequence, custom field and locale setting changes and lifecycle transitions.

### 16.17 Non-functional exit criteria

- [ ] Load test confirms p95 latency targets at the agreed working set.
- [ ] Penetration test confirms no module or permission bypass.
- [ ] Restore test meets RPO/RTO.
- [ ] Accessibility audit meets WCAG 2.1 AA for primary flows.
- [ ] Production monitoring, alerting and runbooks are in place.
- [ ] Backup encryption and key management are verified.
- [ ] Audit retention and legal hold are configured.

---

## 17. Delivery roadmap

| Phase | Scope | Exit |
|---|---|---|
| **Phase 1 — Foundation and revenue core** (current) | Platform, Properties, CRM, Customers, Sales, Accounting, Procurement, Inventory, Investment, Budgeting, Assets, People / HR, Documents, Messaging, Marketing, Workspace, Help Desk, Reports, Settings, audit | Implemented and smoke-verified; nineteen-module suite complete |
| **Phase 2 — Money and evidence** | Revenue schedules, credit notes and period close, document generation/e-signature, approval routing, retention destruction, live notification gateways, discount threshold engine, amendments, cancellations/refunds, handover/title transfer | Sales-to-cash reconciled with accounting |
| **Phase 3 — Operate** | RFQs and supplier invoices, statutory payroll and attendance, project scheduling, cost integration and field attachments | Project cost, people and operations integrated |
| **Phase 4 — Grow** | Configuration binding into transactional module forms, document numbering and shell formatting, marketing automation and journey orchestration, campaign publishing integrations and messaging analytics | Growth extensions delivered after the nineteen-module baseline |

Each phase must preserve the access model, audit chain and module boundaries. No phase may
introduce a repository layer or a monetised runtime dependency.

---

## 18. Glossary

| Term | Meaning |
|---|---|
| **Aggregate root** | Entity that owns a consistency boundary and is loaded/saved as a unit |
| **Allow-list** | Explicit module rows that replace role bundles for a user |
| **Audit chain** | Sequence of audit rows linked by SHA-256 hashes |
| **Accumulated depreciation** | Depreciation charged to date, capped at an asset's cost less salvage |
| **Asset** | A registered fixed asset with a purchase cost, useful life and salvage value |
| **Budget** | Fiscal-year plan of revenue, expense and capital by general-ledger account |
| **Budget line** | One account's planned amount within a budget |
| **Capital call** | Pro-rata request for committed capital from a vehicle's investors |
| **Commitment** | An investor's pledged amount to an investment vehicle |
| **Contract** | Legally binding sale or lease agreement |
| **CQRS** | Command/query separation used by the vertical slices |
| **Deny wins** | An explicit deny overrides any grant |
| **Department** | Organisational unit that groups employees for payroll and reporting |
| **CSAT** | Customer satisfaction response rated 1–5, recorded at most once per resolved or closed ticket |
| **Help Desk** | The service-desk module covering support tickets, SLA tracking, knowledge base articles and CSAT |
| **Development** | A property project containing phases, blocks and plots |
| **Dispatcher** | In-house request pipeline replacing MediatR |
| **Distribution** | Income, capital or exit payment from a vehicle to its investors |
| **Dunning** | Structured reminder and escalation process for overdue amounts |
| **Effective modules** | The modules a user can actually access after role and direct assignment |
| **Employee** | A person employed by the organisation, with a generated number, department, salary and lifecycle status |
| **Gross pay** | Base salary plus housing and transport allowances for a payroll month |
| **Instalment** | One scheduled amount due under a payment plan |
| **Investment vehicle** | Fund or project through which investors commit capital |
| **Investor** | Individual or institution that commits capital to a vehicle |
| **KYC** | Know-your-customer identity verification |
| **Knowledge article** | Guidance article with a generated `KB-` number and a Draft, Published or Archived lifecycle |
| **Custom field** | A named definition extending one entity type with a typed value, optional select options, default and required flag |
| **KPI** | A tracked definition in the KPI library with a generated `KPI-` number, a catalogue metric, direction, optional target and live On track, Off track or No target health |
| **Locale setting** | A supported locale with a BCP-47 code, display names, date/number formatting, currency, time zone, text direction and default flag |
| **Lookup set** | A configurable option list attached to a module, identified by an immutable code and owning ordered active or inactive options |
| **Number sequence** | A document numbering pattern with an immutable code, next number and reset policy (Never, Yearly or Monthly) and a derived next-number preview |
| **Saved view** | A named reusable query over one whitelisted dataset with a generated `RPT-` number, owner, sharing flag and Active or Archived status |
| **Dataset** | A whitelisted, read-only report query (code, name, source and column metadata) evaluated live against the owning module's tables |
| **Schedule** | A scheduled export definition with a generated `EXP-` number, dataset, format, frequency, recipients and Active or Paused status |
| **Run** | An immutable snapshot captured when a schedule is run, recording the schedule details, row count, run time and triggered-by |
| **Reports** | The reporting module covering the KPI library, saved views with live preview and CSV/Excel export, scheduled exports, run history and the reports dashboard |
| **SLA** | Service-level agreement; the stored response and resolution deadlines derived from ticket priority and used to derive On track, Breached, Met or Closed state |
| **Settings** | The configuration module covering lookup sets and options, number sequences, custom field definitions, locale settings and the settings dashboard |
| **Ticket** | A support request with a generated `TKT-` number, priority, channel, SLA deadlines and a New, In progress, Pending, Resolved, Closed or Cancelled lifecycle |
| **Leave request** | An employee's dated request for annual, sick, unpaid or other leave, counted in working days |
| **Maintenance record** | A preventive, corrective or inspection job scheduled against an asset |
| **Module** | Independently assignable business capability with its own schema and API |
| **Net book value** | Asset cost less accumulated depreciation; also called carrying value |
| **Net payable** | Gross pay less the unpaid-leave deduction for a payroll month |
| **Outbox** | Table holding domain events written in the same transaction as the change |
| **Payment plan** | Deposit plus instalment schedule for a contract |
| **Payroll** | The derived monthly cost of employment per employee, before statutory deductions |
| **Plot** | Sellable land parcel within a development |
| **Project** | A delivery project with a generated `PRJ-` number, site, budget, dates and a Planned, Active, On hold, Completed or Cancelled lifecycle |
| **Project task** | A unit of project work with a generated `TSK-` number, priority, assignee, due date and a To do, In progress, Blocked or Done lifecycle |
| **Quote** | Priced offer with validity and lines |
| **Reservation** | Time-bound hold on a plot |
| **Site diary** | A dated project site record with weather, workforce count, work done, issues and author |
| **Slice** | Vertical feature folder containing request, validator, handler and DTOs |
| **Snag** | A defect or outstanding item on a project with a generated `SNG-` number, severity, location and a lifecycle from Open to Closed |
| **Soft delete** | Logical deletion that preserves the record and audit history |
| **Target** | Period-based sales goal by rep, team, branch or development |
| **Task** | See Project task |
| **Timesheet** | An employee's regular and overtime hours for a period, submitted for approval |
| **Unpaid deduction** | Gross pay ÷ working days in the month × approved unpaid working days in the month |
| **Variance** | Actual less planned amount; direction of favourability depends on the line type |
| **Working day** | Monday to Friday; the unit used for leave and payroll proration |

---

## Appendix A — Implemented API surface

| Area | Endpoint |
|---|---|
| Auth | `POST /api/v1/auth/login`, `GET /api/v1/auth/branding` |
| Me | `GET /api/v1/core/me`, `GET /api/v1/core/me/navigation` |
| Dashboard | `GET /api/v1/core/dashboard` |
| Users | `GET/POST /api/v1/core/users`, `GET/PUT /api/v1/core/users/{id}/access` |
| Roles | `GET/POST /api/v1/core/roles`, `GET /api/v1/core/permissions`, `GET /api/v1/core/modules` |
| Branding & settings (core) | `GET/PUT /api/v1/core/settings/profile` |
| Audit | `GET /api/v1/core/audit`, `GET /api/v1/core/audit/verify` |
| Properties | `/api/v1/properties/developments`, `/plots`, `/plots/{id}/price`, `/reservations`, `/reservations/{id}/extend`, `/reservations/{id}/cancel` |
| CRM | `/api/v1/crm/leads`, `/leads/{id}`, `/leads/{id}/status`, `/leads/{id}/convert`, `/leads/{id}/activities`, `/activities/{id}/complete`, `/opportunities` |
| Customers | `/api/v1/customers`, `/summary`, `/{id}`, `/{id}/360`, `/{id}/status`, `/{id}/kyc`, `/{id}/kyc/{documentId}/verify`, `/{id}/kyc/{documentId}/reject`, `/{id}/interactions` |
| Sales dashboard | `GET /api/v1/sales/dashboard` |
| Sales quotes | `GET/POST /api/v1/sales/quotes`, `GET/PUT /quotes/{id}`, `POST /quotes/{id}/send`, `/accept`, `/reject`, `/convert` |
| Sales contracts | `GET/POST /api/v1/sales/contracts`, `GET/PUT /contracts/{id}`, `POST /contracts/{id}/submit`, `/activate`, `/suspend`, `/resume`, `/cancel`, `/complete` |
| Sales plans | `GET /contracts/{id}/payment-plan`, `POST /contracts/{id}/payment-plan/preview`, `POST /contracts/{id}/payment-plan`, `POST /contracts/{id}/payments`, `POST /contracts/{id}/deposit` |
| Sales targets | `GET/POST /api/v1/sales/targets`, `PUT/DELETE /targets/{id}` |
| Sales discounts | `GET/POST /api/v1/sales/discounts`, `POST /discounts/{id}/approve`, `/reject` |
| Sales lookups | `GET /api/v1/sales/lookups/customers`, `/developments`, `/plots`, `/users` |
| Accounting | `GET /api/v1/accounting/dashboard`, `GET/POST /accounts`, `GET /accounts/options`, `GET/POST /journals`, `GET /journals/{id}`, `POST /journals/{id}/post`, `GET/POST /invoices`, `GET /invoices/{id}`, `POST /invoices/{id}/issue`, `/void`, `/receipts`, `GET /receipts`, `GET /reports/trial-balance`, `GET /lookups/customers` |
| Procurement | `GET /api/v1/procurement/dashboard`, `GET/POST /vendors`, `GET /vendors/options`, `GET /vendors/{id}`, `GET/POST /purchase-orders`, `GET /purchase-orders/{id}`, `POST /purchase-orders/{id}/issue`, `/cancel`, `GET/POST /purchase-orders/{id}/receipts`, `GET /receipts`, `GET /receipts/{id}` |
| Inventory | `GET /api/v1/inventory/dashboard`, `GET/POST /items`, `GET /items/options`, `GET/PUT /items/{id}`, `GET/POST /stores`, `GET /stores/options`, `GET/PUT /stores/{id}`, `GET/POST /movements`, `GET/POST /transfers`, `GET /transfers/{id}`, `POST /transfers/{id}/complete`, `/cancel`, `GET/POST /counts`, `GET /counts/{id}`, `POST /counts/{id}/complete`, `/cancel` |
| Investment | `GET /api/v1/investment/dashboard`, `GET/POST /investors`, `GET /investors/options`, `GET/PUT /investors/{id}`, `GET/POST /investments`, `GET /investments/options`, `GET/PUT /investments/{id}`, `GET/POST /commitments`, `GET /commitments/{id}`, `POST /commitments/{id}/withdraw`, `GET/POST /calls`, `GET /calls/{id}`, `POST /calls/{id}/issue`, `/settle`, `/cancel`, `GET/POST /distributions`, `GET /distributions/{id}`, `POST /distributions/{id}/approve`, `/pay`, `/cancel` |
| Budgeting | `GET /api/v1/budgeting/dashboard`, `GET /accounts/options`, `GET/POST /budgets`, `GET/PUT /budgets/{id}`, `POST /budgets/{id}/lines`, `PUT/DELETE /budgets/{id}/lines/{lineId}`, `POST /budgets/{id}/approve`, `/activate`, `/close`, `/cancel` |
| Assets | `GET /api/v1/assets/dashboard`, `GET/POST /assets`, `GET/PUT /assets/{id}`, `POST /assets/{id}/dispose`, `GET /maintenance`, `POST /assets/{id}/maintenance`, `PUT /assets/{id}/maintenance/{recordId}`, `POST /assets/{id}/maintenance/{recordId}/start`, `/complete`, `/cancel` |
| People / HR | `GET /api/v1/hr/dashboard`, `GET/POST /departments`, `GET /departments/options`, `PUT /departments/{id}`, `GET/POST /employees`, `GET/PUT /employees/{id}`, `POST /employees/{id}/status`, `/exit`, `GET /leave`, `POST /employees/{id}/leave`, `POST /leave/{id}/approve`, `/reject`, `/cancel`, `GET /timesheets`, `POST /employees/{id}/timesheets`, `PUT /timesheets/{id}`, `POST /timesheets/{id}/submit`, `/approve`, `/reject`, `GET /payroll` |
| Documents | `GET /api/v1/documents/dashboard`, `GET/POST /documents`, `GET/PUT /documents/{id}`, `POST /documents/{id}/submit`, `/approve`, `/reject`, `/archive`, `GET/POST /documents/{id}/versions`, `GET /documents/{id}/versions/{versionId}/download` |
| Messaging | `GET /api/v1/messaging/dashboard`, `GET/POST /templates`, `GET /templates/options`, `GET/PUT /templates/{id}`, `POST /templates/{id}/status`, `GET/POST /messages`, `GET/PUT /messages/{id}`, `POST /messages/{id}/send`, `/fail`, `/retry`, `/cancel` |
| Marketing | `GET /api/v1/marketing/dashboard`, `GET/POST /audiences`, `GET /audiences/options`, `GET/PUT /audiences/{id}`, `POST /audiences/{id}/status`, `GET/POST /campaigns`, `GET/PUT /campaigns/{id}`, `POST /campaigns/{id}/schedule`, `/start`, `/complete`, `/cancel`, `/results` |
| Workspace | `GET /api/v1/workspace/dashboard`, `GET/POST /projects`, `GET /projects/options`, `GET/PUT /projects/{id}`, `POST /projects/{id}/activate`, `/hold`, `/resume`, `/complete`, `/cancel`, `GET/POST /tasks`, `GET/PUT /tasks/{id}`, `POST /tasks/{id}/start`, `/block`, `/unblock`, `/complete`, `/reopen`, `GET/POST /snags`, `GET/PUT /snags/{id}`, `POST /snags/{id}/start`, `/resolve`, `/close`, `/reopen`, `GET/POST /diaries`, `GET/PUT/DELETE /diaries/{id}` |
| Help Desk | `GET /api/v1/helpdesk/dashboard`, `GET/POST /tickets`, `GET/PUT /tickets/{id}`, `POST /tickets/{id}/start`, `/pend`, `/resume`, `/resolve`, `/close`, `/reopen`, `/cancel`, `GET/POST /knowledge`, `GET/PUT /knowledge/{id}`, `POST /knowledge/{id}/publish`, `/archive`, `GET/POST /csat`, `GET /csat/eligible-tickets` |
| Reports | `GET /api/v1/reports/dashboard`, `GET /datasets`, `GET /kpis/catalog`, `GET/POST /kpis`, `GET/PUT /kpis/{id}`, `POST /kpis/{id}/archive`, `/reactivate`, `GET/POST /views`, `GET/PUT /views/{id}`, `POST /views/{id}/archive`, `/restore`, `GET /views/{id}/result`, `GET /views/{id}/export?format=csv|excel`, `GET/POST /schedules`, `GET/PUT /schedules/{id}`, `POST /schedules/{id}/pause`, `/resume`, `/run`, `GET /runs`, `GET /runs/{id}` |
| Settings | `GET /api/v1/settings/dashboard`, `GET /catalog`, `GET/POST /lookups`, `GET/PUT /lookups/{id}`, `POST /lookups/{id}/archive`, `/restore`, `POST /lookups/{id}/options`, `PUT /lookups/{id}/options/{optionId}`, `GET/POST /sequences`, `GET/PUT /sequences/{id}`, `POST /sequences/{id}/archive`, `/restore`, `GET/POST /fields`, `GET/PUT /fields/{id}`, `POST /fields/{id}/archive`, `/restore`, `GET/POST /locales`, `GET/PUT /locales/{id}`, `POST /locales/{id}/archive`, `/restore`, `/default` |
| Health | `GET /health` |
| Documentation | `GET /openapi/v1.json`, `GET /scalar/v1` |

All list endpoints accept `page` and `pageSize`; most accept `search` and a status filter.

---

## Appendix B — State models

```
Quote:      Draft → Sent → Accepted → Converted
                     ↘ Rejected
              Draft/Sent → Expired

Contract:   Draft → PendingApproval → Active → Completed
                     ↘ Cancelled        ↘ Suspended → Active
                                                  ↘ Cancelled

PaymentPlan: Draft → Active → Completed
                    ↘ Superseded
                    ↘ Defaulted (available in the model)

Instalment:  Pending → Due → PartPaid → Paid
                        ↘ Overdue → Paid
              Any unpaid → Waived / Cancelled

Discount:    Pending → Approved / Rejected / Cancelled

Reservation: Active → Expired / Cancelled / Converted

Invoice:     Draft → Issued → Void
                   ↘ PartPaid / Paid / Overdue (derived)

Journal:     Draft → Posted

PurchaseOrder: Draft → Issued → PartiallyReceived → Received
                    ↘ Cancelled (blocked once received)

Vendor:      Active ⇄ OnHold → Inactive

Store:       Active ⇄ Inactive

StockTransfer: Draft → Completed
                      ↘ Cancelled

StockCount:  Draft → Completed
                    ↘ Cancelled

Investor:    Active ⇄ Inactive

Investment:  Draft → Open → Closed → Completed
                    ↘ Cancelled

Commitment:  Active → Withdrawn / Completed

CapitalCall: Draft → Issued → Settled
                    ↘ Cancelled (before settlement)

Distribution: Draft → Approved → Paid
                     ↘ Cancelled (before payment)

Budget:       Draft → Approved → Active → Closed
                     ↘ Cancelled (from Draft, Approved or Active)

Asset:        InService ⇄ UnderMaintenance
                      ↘ Disposed (terminal)

MaintenanceRecord: Scheduled → InProgress → Completed
                              ↘ Cancelled (from Scheduled or InProgress)

Employee:     Active ⇄ Suspended
                     ↘ Exited (terminal)

LeaveRequest: Pending → Approved / Rejected
                     ↘ Cancelled (from Pending or Approved)

Timesheet:    Draft → Submitted → Approved / Rejected

Document:     Draft → InReview → Approved → Archived
                      ↘ Draft (rejected, with mandatory note)
              Any non-Archived + new version → Draft (previous decision cleared)
              Archived: terminal (no new versions)

DocumentVersion: v1, v2, ... (next highest + 1, immutable, file bytes + SHA-256)

Message:      Queued → Sent (terminal)
                     ↘ Failed → Queued (retry)
              Queued / Failed → Cancelled (terminal)
              Only Queued is editable; every transition appends a delivery event

Template:     Active ⇄ Inactive

Campaign:     Draft → Scheduled → Active → Completed
                    ↘ Cancelled (from Draft, Scheduled or Active)
              Draft/Scheduled only editable; results editable when Active or Completed

Audience:     Active ⇄ Inactive (inactive cannot be attached to a campaign)

Project:      Planned → Active → Completed
                       ⇄ OnHold (Hold from Active, Resume from OnHold)
              Planned / Active / OnHold → Cancelled (optional reason)
              Completed / Cancelled locked from editing

ProjectTask:  Todo → InProgress → Done
                       ⇄ Blocked (required reason to block; unblock clears it)
              Done → InProgress (Reopen, clears completed time)
              Done locked from editing

Snag:         Open → InProgress → Resolved → Closed
              Resolved / Closed → Open (Reopen, clears resolution notes and times)
              Resolved / Closed locked from editing

SiteDiary:    Created / Edited / Soft-deleted (numbers never reused)

Ticket:       New → InProgress → Resolved → Closed
                     ⇄ Pending (required reason to pend; resume clears it)
              New / InProgress / Pending → Cancelled (optional reason)
              Resolved / Closed → InProgress (Reopen)
              Closed / Cancelled locked from editing

KnowledgeArticle: Draft → Published → Archived
                         Archived / Draft → Published (Publish / republish)
                  Archived locked from editing

CsatResponse: Recorded once per Resolved or Closed ticket (immutable; rating 1–5)

SLA state (derived): Cancelled → Closed
                     Resolved/Closed → Met if resolved on or before resolution deadline, else Breached
                     Open → Breached if response overdue with no first response or resolution overdue, else On track

KpiDefinition: Active ⇄ Archived
               Archive stores archived time; Archived locked from editing until reactivated

KPI health (derived): No target when target or current value unavailable
                      On track when current meets target in the configured direction, else Off track

SavedReportView: Active ⇄ Archived
                 Archive stores archived time; Archived locked from editing until restored

ReportSchedule: Active ⇄ Paused
                Pause clears NextRunAt; Resume recomputes NextRunAt from now
                Active frequency change recomputes NextRunAt; Paused edits leave it null
                Run now updates LastRunAt and fills a missing NextRunAt for Active schedules

ReportRun: Captured once per run from the schedule (immutable snapshot; no edit or delete path)

LookupSet: Active ⇄ Archived (Archive stores archived time; Archived locked from editing sets and options)

NumberSequence: Active ⇄ Archived (Archive stores archived time; Archived locked from editing)

CustomField: Active ⇄ Archived (Archive stores archived time; Archived locked from editing; entity, code and data type fixed)

LocaleSetting: Active ⇄ Archived (Archive stores archived time only for non-default locales; Archived locked from editing)
               Exactly one Active locale is Default; Make default moves the flag; default cannot be cleared

Plot:        Available → Reserved → Sold → HandedOver
                    ↘ Blocked     ↘ Allocated
              Any non-terminal → Withdrawn
```

---

## Appendix C — Permission catalogue (module baseline)

| Module | Resources and actions |
|---|---|
| `core` | users (read, create, update, delete, invite, assign-role, assign-permission, assign-module, revoke-sessions); roles (read, create, update, delete, clone, assign); permissions (read, configure); modules (read, configure, assign); audit (read, export, verify); settings (read, configure); health (read); files (read, upload, download, delete) |
| `properties` | developments, phases, blocks, plots, units (read/create/update/delete); reservations (read/create/update/cancel/extend/convert); allocations (read/create/approve); transfers (read/create/approve); handovers (read/create/certify) |
| `crm` | leads (read/create/update/delete/assign/convert/import/export); activities, opportunities (read/create/update/delete); inspections (read/create/update/cancel); pipelines (read/configure); teams (read/create/update) |
| `customers` | customers (read/create/update/delete/export/merge); kyc (read/create/verify); interactions (read/create); sensitive (read) |
| `sales` | quotes (read/create/update/delete/send/accept/reject/convert); contracts (read/create/update/delete/submit/activate/suspend/resume/cancel/complete); payment-plans (read/preview/create); instalments (read/pay/waive); discounts (read/request/approve/reject); targets (read/create/update/delete); dashboard (read); lookups (read) |
| `accounting` | accounts (read/create/update); journals (read/create/post); invoices (read/create/issue/void); receipts (read/create); reports (read); dashboard (read); lookups (read) |
| `procurement` | vendors (read/create/update); orders (read/create/issue/cancel); receipts (read/create); reports (read); dashboard (read) |
| `inventory` | stores (read/create/update); items (read/create/update); movements (read/create); transfers (read/create/complete); counts (read/create/complete); reports (read); dashboard (read) |
| `budgeting` | budgets (read/create/update/approve/activate/close/cancel); reports (read); dashboard (read) |
| `assets` | assets (read/create/update/dispose); maintenance (read/create/update/start/complete/cancel); dashboard (read) |
| `hr` | employees (read/create/update/suspend/resume/exit); departments (read/create/update); leave (read/create/approve/cancel); timesheets (read/create/update/submit/approve); payroll (read); dashboard (read) |
| `documents` | documents (read/create/update/submit/approve/reject/archive/download); versions (read/create); dashboard (read) |
| `messaging` | templates (read/create/update/activate); messages (read/create/update/send/fail/retry/cancel); dashboard (read) |
| `marketing` | audiences (read/create/update/activate); campaigns (read/create/update/schedule/start/complete/cancel/results); dashboard (read) |
| `workspace` | projects (read/create/update/activate/hold/resume/complete/cancel); tasks (read/create/update/start/block/complete/reopen); snags (read/create/update/start/resolve/close/reopen); diaries (read/create/update/delete); dashboard (read) |
| `investment` | investors (read/create/update); investments (read/create/update); commitments (read/create/withdraw); calls (read/create/issue/settle); distributions (read/create/approve/pay); reports (read); dashboard (read) |
| `helpdesk` | tickets (read/create/update/start/pend/resume/resolve/close/reopen/cancel); knowledge (read/create/update/publish/archive); csat (read/record); dashboard (read) |
| `reports` | kpis (read/create/update/archive/reactivate); views (read/create/update/archive/restore/export); schedules (read/create/update/pause/resume/run); runs (read); dashboard (read) |
| `settings` | lookups (read/create/update/archive/restore); sequences (read/create/update/archive/restore); fields (read/create/update/archive/restore); locales (read/create/update/archive/restore/default); dashboard (read) |

Sensitivity flag: `customers.sensitive.read` is marked sensitive, as are other resources whose
payload contains restricted data.

---

## Appendix D — Demo accounts and seeded data

All demo accounts use the password `Admin#12345` unless stated otherwise.

| Account | Role | Modules |
|---|---|---|
| `admin@rems.local` | Platform Administrator | All |
| `sales@rems.local` | Sales Representative | CRM, Properties, Sales (Customers denied) |
| `estate@rems.local` | Estate Manager | Properties, Workspace |
| `auditor@rems.local` | Auditor | Read-only catalogue and audit |
| `fund@rems.local` | Fund Manager | Investment only |
| `budget@rems.local` | Budget Manager | Budgeting only |
| `assets@rems.local` | Asset Manager | Assets only |
| `hr@rems.local` | HR Manager | People / HR only |
| `documents@rems.local` | Document Controller | Documents only |
| `messaging@rems.local` | Messaging Officer | Messaging only |
| `marketing@rems.local` | Marketing Officer | Marketing only |
| `workspace@rems.local` | Workspace Manager | Workspace only |
| `helpdesk@rems.local` | Help Desk Manager | Help Desk only |
| `reports@rems.local` | Reports Analyst | Reports only |
| `settings@rems.local` | Settings Administrator | Settings only |
| `care@rems.local` | Sales Representative, explicit allow-list | Customers only (`Care#12345`) |

Seed data includes:

- Two developments (Palm Grove Estate, Riverside Business Park) with phases, blocks and 37 plots.
- Ten CRM leads and three opportunities.
- Six customers with KYC documents, interactions, a linked reservation and a converted lead.
- Three quotations, three contracts, three payment plans and a 24-instalment schedule.
- Three sales targets and a discount request.
- Payment history used by the dashboard, including a recorded deposit/payment.
- A chart of accounts and posted journals, six sales invoices with receipts, and a balanced trial
  balance for the accounting module.
- Six vendors, eight purchase orders (draft, issued, partially/fully received, overdue and
  cancelled) and three goods receipts for the procurement module.
- Five stores (main, two site, transit and inactive), twelve stock items, a 57-entry movement
  ledger, six transfers (four completed, one draft and one cancelled) and two stock counts (one
  completed with a counted variance, one draft) for the inventory module. Four items sit at or
  below reorder level.
- Six investors, four vehicles (two open, one closed, one draft), eleven commitments, five capital
  calls and five distributions for the investment module. Committed capital is 10,750,000; calls
  issued or settled total 4,250,000 and paid distributions total 515,000.
- Three budgets for the budgeting module: an active corporate operating budget with six lines, a
  draft development budget with three lines and an approved marketing budget with two lines. The
  active plan covers 12,450,000 of revenue against 9,800,000 of operating and capital spend.
- Nine assets for the assets module across buildings, plant, vehicles, furniture, IT and equipment,
  with a historic cost of 2,504,000, accumulated depreciation of 520,406.95 and a net book value of
  1,980,593.05. Ten maintenance jobs cover the register (one in progress, four scheduled and five
  completed) and one concrete mixer is disposed with proceeds recorded.
- Seven departments and thirteen employees (`EMP-0001` to `EMP-0013`, twelve active and one
  exited) for the people module, with a monthly gross of 44,550.00. Eight leave requests (two
  pending, four approved including one covering today and one unpaid week, one rejected and one
  cancelled) and nine timesheets (two draft, two submitted, four approved and one rejected) give
  the leave and approval queues real work. December 2026 payroll reports 23 working days, five
  unpaid days, a 678.26 deduction and 43,871.74 net payable.
- Twelve documents (`DOC-2026-0001` to `DOC-2026-0012`) and nineteen file versions for the
  documents module across all four statuses (three draft, two in review, five approved and two
  archived), all eight categories and all three confidentiality levels. Three documents are on the
  retention watch: `DOC-2026-0008` (past due), `DOC-2026-0004` and `DOC-2026-0003`.
- Nine message templates (seven active across email, SMS and WhatsApp and two inactive) and
  seventeen outbox messages (`MSG-2026-0001` to `MSG-2026-0017`: nine sent, four queued including
  scheduled sends, two failed and two cancelled) for the messaging module, with template-rendered
  and manually written content spread across June to December 2026.
- Five marketing audiences (`AUD-0001` to `AUD-0005`, four active and one inactive legacy list) and
  ten campaigns (`CMP-2026-0001` to `CMP-2026-0010`: five completed, two active, one scheduled,
  one draft and one cancelled) for the marketing module, with a total budget of 87,700,000, actual
  spend of 52,150,000, 1,027 leads, 155 conversions and 966,000,000 attributed revenue.
- Six workspace projects (`PRJ-2026-0001` to `PRJ-2026-0006`: two active, one planned, one on hold,
  one completed and one cancelled) with a total budget of 1,796,000,000 and active budget of
  800,000,000; fourteen tasks (seven to do, two in progress, one blocked and four done); twelve
  snags (five open, two in progress, two resolved and three closed, with seven open in total
  including one critical and two high); and eight site diaries (`SD-2026-0001` to `SD-2026-0008`)
  across October to December 2026 covering all four weather types and 180 total workforce count.
- Twelve support tickets (`TKT-2026-0001` to `TKT-2026-0012`) for the help desk across all six
  statuses (six open: two new, three in progress and one pending; two resolved; three closed; one
  cancelled), including one open response-breach ticket, with four SLA met and two breached
  tickets; eight knowledge articles (`KB-2026-0001` to `KB-2026-0008`: four published, two draft
  and two archived); and four CSAT responses rated 5, 4, 2 and 5 (average 4.00, 75% satisfied),
  leaving closed ticket `TKT-2026-0011` without feedback for the record-feedback demonstration.
- Ten KPIs (`KPI-2026-0001` to `KPI-2026-0010`: eight active with five on track and three off
  track, and two archived), six saved views (`RPT-2026-0001` to `RPT-2026-0006`: four active and
  two archived, four shared), four export schedules (`EXP-2026-0001` to `EXP-2026-0004`: three
  active and one paused) and nine captured runs (seven in December 2026 and two in November 2026)
  for the reports module.
- Eight lookup sets (seven active and one archived) with 34 options (33 active and one inactive),
  eight number sequences (seven active and one archived), eight custom fields across Lead,
  Customer, Property, Contract, Ticket, Employee and Asset covering all five data types (seven
  active, one archived and one required) and six locales (five active and one archived, one RTL
  and `en-GB` as the single default) for the settings module.

The seeder is idempotent: it upserts catalogue, roles, profile and demo users, adds missing access
rows for existing users, removes obsolete permission codes (and their role and user grants) that
are no longer in the permission catalogue, and never deletes audit history.

---

## Appendix E — Requirement traceability

| Requirement group | Primary implementation |
|---|---|
| Platform and access | `Rems.Core` (features, access snapshot, catalogues), `Rems.Infrastructure` (tokens, access service, seeder), `Rems.Api` |
| Audit | `Rems.Core.Domain.AuditEntities`, `AuditSaveChangesInterceptor`, `AuditFeatures` |
| Properties | `Rems.Modules.Properties` (`PropertiesModule`, domain, features), `prop` schema |
| CRM | `Rems.Modules.Crm` (`CrmModule`, domain, features), `crm` schema |
| Customers | `Rems.Modules.Customers` (`CustomersModule`, domain, features), `crx` schema |
| Sales | `Rems.Modules.Sales` (`SalesModule`, `SalesEntities`, quote/contract/plan/target/discount/dashboard/lookup features), `sor` schema |
| Accounting | `Rems.Modules.Accounting` (`AccountingModule`, domain, account/journal/invoice/receipt/report features), `acc` schema |
| Procurement | `Rems.Modules.Procurement` (`ProcurementModule`, domain, vendor/order/receipt/report features), `prc` schema |
| Inventory | `Rems.Modules.Inventory` (`InventoryModule`, domain, store/item/movement/transfer/count/report features), `inv` schema |
| Investment | `Rems.Modules.Investment` (`InvestmentModule`, domain, investor/vehicle/commitment/call/distribution/dashboard features), `ivs` schema |
| Budgeting | `Rems.Modules.Budgeting` (`BudgetingModule`, domain, budget/line/dashboard features, Dapper actuals directory), `bud` schema |
| Assets | `Rems.Modules.Assets` (`AssetsModule`, domain, asset/maintenance/dashboard features, straight-line depreciation), `ast` schema |
| People / HR | `Rems.Modules.Hr` (`HrModule`, domain, department/employee/leave/timesheet/payroll/dashboard features, working-day and payroll math), `hr` schema |
| Documents | `Rems.Modules.Documents` (`DocumentsModule`, domain, document/version/dashboard features, file checksum and size rules), `documents` schema |
| Messaging | `Rems.Modules.Messaging` (`MessagingModule`, domain, template/message/dashboard features, placeholder rendering and template resolution), `messaging` schema |
| Marketing | `Rems.Modules.Marketing` (`MarketingModule`, domain, audience/campaign/dashboard features, number generation and inactive-audience guard), `marketing` schema |
| Workspace | `Rems.Modules.Workspace` (`WorkspaceModule`, domain, project/task/snag/diary/dashboard features, number generation and cancelled-project guard), `workspace` schema |
| Help Desk | `Rems.Modules.HelpDesk` (`HelpDeskModule`, domain, ticket/knowledge/csat/dashboard features, SLA policy, state derivation and number generation), `helpdesk` schema |
| Reports | `Rems.Modules.Reports` (`ReportsModule`, domain, KPI/view/schedule/run/dashboard/export features, metric and dataset catalogues, Dapper `ReportQueryRunner`, in-house CSV/XLSX exporters), `reports` schema |
| Settings | `Rems.Modules.Settings` (`SettingsModule`, domain, lookup/sequence/field/locale/catalog/dashboard features, `NumberPattern` and `LocalisationOptions`), `settings` schema |
| Cross-module safety | `ICustomerProvisioner`, `ISalesInventoryCoordinator`, `SalesDirectory`, Dapper |
| Client | `Rems.Web` (pages, `ApiClient`, `Models`, design system in `wwwroot/css/app.css`) |
| Quality | `Rems.UnitTests` (domain invariants), `Rems.ArchitectureTests` (layering and boundaries) |

---

## Appendix F — Open decisions

| ID | Decision needed | Owner | Impact |
|---|---|---|---|
| OD-01 | Revenue recognition policy and accounting integration boundary | CFO | Phase 2 invoicing and reporting |
| OD-02 | Discount thresholds and approver roles | Sales Director | Approval engine configuration |
| OD-03 | KYC document types and retention period per jurisdiction | Compliance | Customer onboarding and retention |
| OD-04 | Payment provider and reconciliation model | Finance / IT | Collections automation |
| OD-05 | Contract template and e-signature provider | Legal / IT | Documents phase |
| OD-06 | Mapping provider within the no-monetised-package constraint | Product / Engineering | Property map UX |
| OD-07 | Multi-currency policy (contract rate vs daily rate) | CFO | Contract and invoice calculations |
| OD-08 | Handover and title-transfer checklist | Legal / Estate | Phase 2 workflow |
| OD-09 | Commission rules and clawback window | Sales Director / Finance | Marketer module |
| OD-10 | Data retention and legal hold schedule | Compliance | Audit and purge policy |
| OD-11 | Statutory payroll, tax and payslip policy per jurisdiction | CFO / HR | Payroll phase and ledger posting |
| OD-12 | E-signature provider, approval routing beyond a single review decision, retention destruction and external sharing policy for documents | Document Controller / Legal / Product | Phase 2 documents workflow |
| OD-13 | Email, SMS and WhatsApp gateway providers, sender identities and delivery-receipt handling | Messaging Officer / IT | Live message dispatch and webhooks |
| OD-14 | Campaign attribution model and consent policy for marketing audiences and messages | Marketing Officer / Compliance | Attribution reporting and consent-aware campaign targeting |
| OD-15 | Project scheduling, cost integration, snag attachments and field evidence policy for Workspace | Workspace Manager / Engineering / Product | Phase 3 workspace extensions and contractor collaboration |
| OD-16 | Ticket intake channels (email/portal), agent routing and teams, SLA business calendars and escalation alerts, knowledge review/approval and CSAT survey dispatch policy | Help Desk Manager / Engineering / Product | Phase 2/3 help desk extensions and service-desk automation |
| OD-17 | Email delivery channel and template for scheduled report exports, board-pack assembly, custom query builder and additional ageing/variance datasets | Reports Analyst / Managing Director / Engineering | Reports phase 2 extensions and scheduled delivery |
| OD-18 | Binding configured lookups, custom fields, number sequences and locale settings into transactional module forms, document numbering and shell formatting | Settings Administrator / Engineering / Product | Runtime consumption of Settings configuration across modules |

---

*End of document.*
