# Research: Document Upload and Management

**Date**: 2026-12-02  
**Input**: [spec.md](./spec.md) and current ContosoDashboard source

## Existing Project Findings

- The application is a single .NET 10 ASP.NET Core Blazor Server project.
- EF Core SQL Server 10.0.13 is already referenced. `ApplicationDbContext` models
  integer User/Project/Task keys and is initialized with `EnsureCreated()` in
  `Program.cs`; no migrations or test project were found.
- User roles are `Employee`, `TeamLead`, `ProjectManager`, and `Administrator`.
  `User.Department` is a nullable string; project manager responsibility is
  `Project.ProjectManagerId`, and project membership is `ProjectMember`.
- Tasks carry an optional `ProjectId`; there is no existing task-document relation.
- `Notification` has no document-specific type or idempotency key. Existing
  notifications are created synchronously through `INotificationService`.
- Blazor pages use authentication state claims and inject scoped services. Current
  project/task service authorization patterns return null/false for denied access;
  document operations must be more comprehensive because the spec requires all read
  and mutation paths to check fresh permissions.
- No HTTP file-serving endpoint, document UI, automated test project, or existing
  upload/storage abstraction was found.

## Decisions

### 1. Keep file storage local and replaceable

Use an `IFileStorageService` registered to a local filesystem implementation. Store
files below a configurable application-data directory outside `wwwroot`. Persist only
opaque relative keys of the form `{userId}/{projectId-or-personal}/{guid}{extension}`;
derive the extension from the validated allowlist, not from a path supplied by a user.
Keep original filename as display/download metadata. Do not expose physical paths or
serve storage directly as static files.

**Why**: Meets offline training and future provider-swap constraints while making
authorization possible at the endpoint boundary.

### 2. Use protected read endpoints and service-mediated mutations

Expose only authenticated download/preview routes. Each request resolves the document
through a service that applies current access policy before opening storage. Use
attachment disposition for download and inline disposition only for PDF/JPEG/PNG
preview, with the validated MIME type and safe original filename. Keep upload,
replace, metadata, share, task-link, and delete operations in the service layer called
by Blazor pages.

**Why**: Blazor Server can pass selected streams to the service, but a browser needs a
real HTTP response to download or preview bytes. A public/static URL would bypass the
spec's IDOR and current-permission requirements.

### 3. Treat each file as an independent upload transaction

Validate title/category, byte limit, extension, content signature/structure, and
simulated scan before acceptance. Stage bytes at a server-generated unique location,
then persist the document and its activity in a database transaction. If metadata
persistence fails, remove the staged file and report cleanup failure explicitly.
Return a per-file result so one rejection does not discard other completed files.
Replacement stages and validates new content before a revision-checked swap; retain
the old bytes until the new content and metadata are committed.

**Why**: Filesystem and SQL Server have no shared transaction. Staging plus compensation
prevents false success, collisions, and avoidable orphan records while preserving old
content on failed replacement.

### 4. Model dynamic access as policy checks, not copied membership

Evaluate ownership, current project membership, current owner department for Team
Lead access, responsible Project Manager, administrator, and current explicit user or
department grants when each operation runs. A department share stores the department
label and resolves current members at access and delivery time. Share grants never
confer task/project access. Task links require both current task access and document
access.

**Why**: Copied recipient lists would not respond to department changes and could
disclose task/project context. Additive grants match FR-009 through FR-013.

### 5. Use durable work records for notification and deletion retries

Persist one delivery/work record per operation and recipient with a uniqueness key,
state, attempt information, and next retry time. Create each in-app notification and
mark its delivery complete in one database transaction. A hosted worker processes
pending rows with bounded backoff and rechecks document existence and current access
before delivery. For deletion, first transition the document to a terminal
`DeletionPending` state (thereby denying access), then retry file removal and active
reference cleanup after restart until complete. Keep minimal activity/status records
without content paths or bytes.

**Why**: In-memory jobs and immediate-only sends cannot meet restart survival or
deduplication requirements. Pending deletion is explicitly inaccessible and is not
recovery/trash.

### 6. Use optimistic concurrency and relational tags

Add a SQL Server `rowversion` to `Document` and require the caller's expected revision
for metadata edits, replacements, and deletion. Return a conflict and do not retry
automatically if the stored revision has advanced. Store tags as normalized rows with
case-insensitive matching and a uniqueness constraint per document, instead of an
opaque delimited string.

**Why**: Rowversion atomically enforces first-valid-change wins. Relational tags are
searchable and avoid ambiguous parsing or duplicate tag values.

### 7. Upgrade the database without resetting existing local data

`EnsureCreated()` will not add feature tables to a database it previously created.
Replace it with a migration-based bootstrap tested on both an empty LocalDB database
and a copy of the current `EnsureCreated` schema. The bootstrap must recognize the
known pre-feature schema, establish a baseline migration record without executing
table-creation DDL against existing tables, and then apply additive feature
migrations. It must fail with an actionable diagnostic if the existing schema does
not match the expected baseline; do not drop tables, recreate the database, or erase
user data. Keep startup errors explicit.

**Why**: This preserves training databases while providing an upgrade path. The
baseline recognition is a prerequisite implementation task because simply switching
to `Migrate()` would try to create tables already present in an existing
`EnsureCreated` database.

## File Content Validation Notes

Validate both the allowlisted extension and content characteristics. PDF and raster
image signatures can be checked directly; OOXML formats require ZIP package structure
and matching document type declarations; legacy Office documents require the compound
file signature; text must be valid accepted text encoding without binary control
content. Reject content with macro-enabled OOXML declarations. Do not claim these
checks prove safety. The malware step remains explicitly simulated and can return a
testable failure result.

## Testing Notes

Add tests because no existing suite is present. Use LocalDB for relational behavior
and concurrency integration checks, isolated database names for each run, and a
temporary storage root. Unit tests should cover validation, permissions, per-file
outcomes, and report calculations. Manual timing runs must identify the local machine,
network, data fixture, and file sizes. Never use the stakeholder's destructive reset
examples as a test prerequisite.
