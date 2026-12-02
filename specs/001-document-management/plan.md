# Implementation Plan: Document Upload and Management

**Branch**: `001-document-management` | **Date**: 2026-12-02 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/001-document-management/spec.md`

## Summary

Add offline document upload, protected browsing and retrieval, sharing, task links,
dashboard summaries, and administrator reporting to the existing .NET 10 Blazor Server
application. Keep business rules and authorization in services, metadata in EF Core,
and file bytes in a local directory outside `wwwroot`, accessed only through
authorization-checked endpoints. Persist notification delivery and deletion cleanup
work so retries survive restarts. The training scan is explicitly simulated and must
never be represented as real malware protection.

## Technical Context

**Language/Version**: C# / .NET 10  
**Primary Dependencies**: ASP.NET Core Blazor Server; Entity Framework Core SQL Server 10.0.13; existing Bootstrap UI  
**Storage**: SQL Server LocalDB for metadata; local filesystem outside `wwwroot` for content  
**Testing**: No existing test project; add focused .NET 10 unit and LocalDB integration tests  
**Target Platform**: Windows training environment; app remains offline-capable after prerequisites  
**Project Type**: Single ASP.NET Core web application  
**Performance Goals**: Lists and search under 2 seconds at 500 visible documents; supported previews under 3 seconds; 25 MB uploads under 30 seconds in the recorded local test environment  
**Constraints**: Preserve existing LocalDB data; integer document keys and textual categories; unique opaque storage names; current permission checks on every operation; no cloud dependency or real malware scanner  
**Scale/Scope**: One application; six user journeys; new document, share, tag, task-link, activity, and durable operation/delivery records; protected endpoints and additions to existing dashboard, project, task, and notification experiences

## Constitution Check

**Before Phase 0**

| Principle | Status | Plan |
|---|---|---|
| I. Specification-Driven Delivery | PASS | The approved feature spec has six prioritized journeys, testable acceptance criteria, edge cases, and measurable outcomes. Resolve data and permission concerns in the design before implementation. |
| II. Local and Offline Training First | PASS | Keep SQL Server LocalDB and local disk as defaults; introduce no cloud account or external runtime dependency. |
| III. Clear Responsibilities and Simple Design | PASS | Preserve Models/Data/Services/Pages/Shared boundaries. Keep policy in services and file I/O behind `IFileStorageService`; avoid unrelated refactors. |
| IV. Authorization at Every Protected Boundary | PASS | Enforce current permissions in services and protected file endpoints, not only in UI; validate uploads before disk or database changes. |
| V. Verifiable Behavior and Explicit Failures | PASS | Add focused automated coverage for validation, access, concurrency, retries, and persistence; record manual performance and offline checks with environment details. |

**After Phase 1 design**: PASS. The design retains all five principles. The simulated
scan is an explicit, user-approved training constraint, not a deviation. Database
upgrade planning preserves existing data and forbids database-reset prerequisites.

## Project Structure

### Documentation (this feature)

```text
specs/001-document-management/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
└── contracts/
    └── document-access.md
```

### Source Code (repository root)

```text
ContosoDashboard/
├── Data/
│   ├── ApplicationDbContext.cs
│   └── Migrations/                       # Baseline/upgrade and feature schema
├── Models/
│   ├── Document.cs
│   ├── DocumentShare.cs
│   ├── DocumentTag.cs
│   ├── TaskDocumentLink.cs
│   ├── DocumentActivity.cs
│   └── DocumentDelivery.cs               # Durable notification/cleanup work
├── Services/
│   ├── IDocumentService.cs
│   ├── DocumentService.cs
│   ├── IFileStorageService.cs
│   ├── LocalFileStorageService.cs
│   ├── document validation/scanning helpers
│   └── durable retry worker and scoped processor
├── Endpoints/
│   └── DocumentEndpoints.cs              # Authorized preview and download
├── Pages/
│   ├── Documents.razor
│   ├── SharedWithMe.razor
│   ├── DocumentReports.razor
│   ├── ProjectDetails.razor               # Project document area
│   ├── Tasks.razor / task detail UI       # Task document links and upload
│   └── Index.razor                        # Recent documents and count
├── Shared/
│   └── document upload/list/dialog components as needed
└── wwwroot/css/site.css

ContosoDashboard.Tests/                    # New focused test project
```

**Structure Decision**: Extend the existing single Blazor Server project and its
service-oriented layers. Use a small endpoint registration module for protected file
responses instead of making local content static or exposing physical paths. Add one
test project because the repository currently has no test suite. Keep new UI in the
existing `Pages`/`Shared` structure.

## Implementation Sequence

1. Establish a safe EF Core migration path for both fresh databases and existing
   `EnsureCreated` LocalDB databases; preserve data and test both startup paths.
2. Add document entities, constraints, indexes, navigation, and the file-storage
   abstraction/local implementation. Keep storage references relative and opaque.
3. Implement validation, simulated scanning, upload/replace compensation, revision
   checks, service-level access policy, and protected content endpoints.
4. Build My Documents, project documents, search/filter/sort, preview/download,
   metadata maintenance, confirmation-based deletion, and Shared with Me.
5. Add task links and task-context upload, plus dashboard recent documents and count.
6. Add share/project notifications, durable idempotent delivery retries, deletion
   cleanup retries, activity recording, and admin reports.
7. Verify journeys, failure cases, access matrix, preserved-database startup, timing
   goals, keyboard accessibility, and offline operation; update user documentation.

## Verification Strategy

- **Automated unit tests**: file size/type/content checks and simulated scanner
  outcomes; category/title rules; effective permission matrix; combined filters and
  all-term search; stale revision rejection; deduplication rules; report aggregation.
- **Automated integration tests (LocalDB and temporary local storage)**: upload and
  byte-for-byte download; failed metadata save compensation; replacement preserving
  prior bytes on failure; no cross-user disclosure through list/search/preview/download;
  task/project boundaries; deletion pending and restart retry; durable notification
  retries without duplicates; fresh and existing database upgrade paths.
- **Manual acceptance**: representative UI journeys for all six stories, keyboard
  operation/labels/progress/error feedback, and explicit simulated-scan disclosure.
- **Measured acceptance**: record machine, LocalDB fixture size, file sizes, and
  network conditions; time ten 500-document list/search runs, supported previews,
  and representative uploads against SC-001 through SC-003. Do not claim a threshold
  passed from an unmeasured build or a different fixture.
- **Offline acceptance**: after dependency restore and database setup, disconnect
  network and demonstrate login plus upload, browse, share/notification, task, and
  report workflows without cloud services.
- Run the new focused tests and `dotnet build` for the application; report any
  environment-dependent LocalDB or timing checks as unverified rather than passed.

## Risks and Mitigations

| Risk | Mitigation |
|---|---|
| Existing `EnsureCreated` databases do not gain new tables automatically. | Adopt a tested baseline-and-additive-migration bootstrap that detects the existing schema, preserves rows, and fails explicitly on unexpected schema; never drop/recreate the database. |
| A local path or direct static-file route could bypass authorization. | Store outside `wwwroot`, generate GUID-based relative paths server-side, canonicalize and constrain paths in storage, and authorize every metadata/content request. |
| Disk and database operations cannot share a transaction. | Stage content, validate and simulate scan before acceptance, use compensation on metadata failure, retain old content during replacement, and persist deletion cleanup state before physical removal. |
| Retry after restart could duplicate notices or grant access to former recipients. | Persist unique per-operation recipient delivery records; commit notification and delivery completion atomically; recheck current effective access before retry. |
| Concurrent changes can overwrite accepted content. | Use a SQL Server rowversion as the document revision and reject stale edits, replacements, and deletion without an automatic retry. |
| “Scan” wording could imply actual protection. | UI and documentation explicitly say simulated only and advise trusted training files; scanner failure blocks acceptance. |
| Performance goals depend on the local machine and fixture. | Test at the specified 500-document and 25 MB boundaries and record conditions; do not make unsupported universal guarantees. |

## Complexity Tracking

No constitution deviations. The durable delivery/cleanup records and background
processor directly support specified restart-safe behavior; a simpler in-memory retry
or synchronous-only deletion would violate the spec.
