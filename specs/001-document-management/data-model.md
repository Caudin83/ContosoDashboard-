# Data Model: Document Upload and Management

This design extends the existing EF Core SQL Server model. All document and user
references use integer keys. Physical file bytes are not stored in SQL Server.

## Entities

### Document

| Field | Type/constraint | Notes |
|---|---|---|
| `DocumentId` | `int`, primary key | Stable identity; not a GUID |
| `Title` | required string, bounded | Trimmed and nonblank |
| `Description` | nullable string, bounded | Optional searchable text |
| `Category` | required string | One of the six specified category labels; not an enum integer |
| `OriginalFileName` | required string, bounded | Display/download name only; never used as a path |
| `FilePath` | required string, bounded | Opaque relative storage key; not exposed to users |
| `FileType` | required string, max 255 | Validated MIME type |
| `FileSize` | required `long` | Current content size in bytes |
| `UploadedByUserId` | required `int`, FK to User | Owner/uploader; immutable |
| `UploadedAt` | UTC timestamp | Original upload time; immutable across replacement |
| `ModifiedAt` | UTC timestamp | Last metadata/content update |
| `ProjectId` | nullable `int`, FK to Project | Immutable association for this release |
| `Status` | string or enum | Active or DeletionPending; pending blocks all content access |
| `Revision` | SQL Server `rowversion` | Required for metadata edit, replacement, and deletion |

Indexes: `(UploadedByUserId, Status, UploadedAt)`, `(ProjectId, Status)`,
`(Category, Status)`, and `(Status, ModifiedAt)` as query patterns warrant. Preserve
original upload time when replacing current file metadata.

### DocumentTag

`DocumentTagId` integer key, `DocumentId` FK, and normalized `Value` string. Add a
unique index on `(DocumentId, normalized value)` and an index supporting value search.
Deleting a document removes its active tag rows. Input tags are trimmed, nonblank,
bounded, and deduplicated case-insensitively.

### DocumentShare

Integer key, `DocumentId` FK, `GrantedByUserId` FK, optional `RecipientUserId` FK,
optional `RecipientDepartment` string, and `GrantedAt` UTC timestamp. Exactly one
recipient target is present. Unique constraints prevent duplicate document/user or
document/department grants. A department grant is evaluated against current
`User.Department`; recipient identities are not copied into the share.

### TaskDocumentLink

Composite key `(TaskId, DocumentId)` or integer key with an equivalent unique
constraint. Both are foreign keys. A link is valid only when the task and document
refer to the same non-null project. The link does not grant document or task access.

### DocumentActivity

Integer key, minimal integer `DocumentId` reference without a cascading FK,
`ActorUserId` where available, action, UTC timestamp, outcome, and non-sensitive
diagnostic code. Record successful and denied/failed upload, download, preview, share,
and deletion actions needed by reporting. Do not store file contents, storage paths,
or sensitive exception text. The non-cascading reference allows minimal history to
remain after permanent content deletion.

### DocumentDelivery

Durable work/outbox row for notification delivery and deletion cleanup. Include
operation kind, document reference, recipient user when applicable, unique
idempotency key, state, created/next-attempt/completed timestamps, attempt count, and
safe error code. Enforce uniqueness per logical recipient operation. Do not retain
file bytes or storage path. Delivery retry re-evaluates access; cleanup retry resolves
the current opaque path from the pending document record before final reference cleanup.

## Relationships and Deletion

- User has many uploaded documents, activity entries, and user-directed shares.
- Project has many documents; its existing manager and membership rows drive access.
- Document has many tags, shares, task links, and activity/work references.
- Task links and active shares are removed only when deletion cleanup completes.
- Once a deletion is accepted, setting `Status = DeletionPending` immediately denies
  reads, mutations, shares, task linking, and list/search exposure. A durable cleanup
  row retries byte removal and active-reference cleanup. Only then is the document
  row removed. Minimal activity and operation status can remain.
- EF concurrency exceptions from stale `Revision` values return a conflict, never an
  automatic update retry.

## Query and Authorization Boundaries

Build authorized document queries from current database state before applying user
filters, sort, search, or paging. Never return inaccessible document counts or
metadata. Search is case-insensitive over title, description, tags, uploader display
name, and associated project name; every search term must match at least one of those
fields. My Documents is based on owner identity; project and shared lists apply their
own additional membership/grant rules.

## Migration and Initialization

Use EF Core migrations for the additive feature schema. Replace unconditional
`EnsureCreated()` startup behavior with a bootstrap that supports a fresh database
and the known existing `EnsureCreated` schema without data loss. Verify schema before
recording the baseline; do not silently stamp unknown schemas or drop/recreate an
existing database. See [research.md](./research.md).
