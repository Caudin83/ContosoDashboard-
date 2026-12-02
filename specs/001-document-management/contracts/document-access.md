# Document Access Contract

This contract defines the service and browser-facing file boundary for the feature.
Blazor UI mutations call the document service; raw file bytes are returned only by
the protected HTTP routes below.

## Access Policy

For an active document, read access is granted to its owner, current project members,
Team Leads in the owner's current department, responsible project managers,
administrators, and effective explicit user/department recipients. Management
(metadata edit, replacement, deletion) is limited to the owner, Team Leads in the
owner's current department, the responsible project manager, and administrators.
Only the owner may share. Project upload additionally requires project contribution
permission or responsible manager/administrator status. Re-evaluate current identity,
membership, department, and grants for every request.

Pending-deletion documents are inaccessible to all users, including the owner and
administrators. Only minimal cleanup status is visible to the initiator and
administrators. A share does not grant task/project access; task links require both
task read access and document read access.

## Protected HTTP Routes

| Method and route | Result |
|---|---|
| `GET /documents/{documentId:int}/download` | Authorized current bytes with attachment disposition and sanitized original filename |
| `GET /documents/{documentId:int}/preview` | Authorized current PDF/JPEG/PNG with inline disposition and validated MIME type; unsupported preview returns a clear response directing the user to download |

Both routes require authentication and service-level authorization on every request.
Use `X-Content-Type-Options: nosniff`; never return a physical storage path. For a
missing, pending-deletion, or unauthorized resource, return a non-disclosing not-found
or access-denied response consistent with the application's handler. Preview failure
does not disable a separately authorized download.

## Service Operations

Service operations receive the authenticated user identity (not a caller-trusted
owner id) and return typed success, validation, forbidden/unavailable, conflict, or
operational-failure results. A multi-file upload returns one result per file.

- Upload: metadata + stream; validates independent file, records activity, and reports
  notification warning separately from completed upload.
- List/search: query only authorized records before filtering, sorting, or counting.
- Edit/replace/delete: require expected document revision; stale revisions return
  conflict and are never retried automatically.
- Share: owner-only, idempotent per recipient; successful grant is independent of
  notice delivery, with pending notices retried idempotently.
- Attach: require task permission, project contributor permission, same project,
  document read permission, and absence of an existing task/document link.
- Reports: administrator-only, inclusive date range, distinguish preview from download.

## Upload Constraints

- Maximum 25,000,000 bytes; empty files are rejected.
- Allowed extensions only: `.pdf`, `.doc`, `.docx`, `.xls`, `.xlsx`, `.ppt`, `.pptx`,
  `.txt`, `.jpg`, `.jpeg`, `.png`. Reject unsupported or macro-enabled formats and
  content inconsistent with the declared supported format.
- Required nonblank title and allowed text category; description, project, and tags
  are optional.
- Simulated malware-check failure rejects the file. The UI explicitly states that no
  real malware detection or safety guarantee is provided.
- Never use the submitted filename as a storage path. A successful response means
  both file content and metadata are durably available. Cleanup errors are surfaced.

## Idempotency, Concurrency, and Retry

- Duplicate original filenames are independent uploads with unique storage keys.
- Same share submitted again creates no duplicate grant or notice and does not cancel
  pending delivery.
- Notifications are committed once per distinct recipient. Retry rechecks access and
  suppresses obsolete delivery.
- Deletion immediately transitions the document to inaccessible pending cleanup.
  Cleanup retries after restart and reports completion only after file and active
  references are removed.
- Metadata edit, replacement, and deletion require the current rowversion. A stale
  request leaves the winning state untouched and requires reload before explicit retry.
