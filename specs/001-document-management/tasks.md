# Tasks: Document Upload and Management

**Input**: [spec.md](./spec.md), [plan.md](./plan.md), [research.md](./research.md),
[data-model.md](./data-model.md), and [document-access contract](./contracts/document-access.md)

**Tests**: Included because the specification requires repeatable acceptance verification;
write tests before the corresponding implementation and verify they fail for the
intended behavior.

**Organization**: Tasks are ordered by shared setup/foundations, then the six prioritized
user stories, followed by cross-cutting acceptance. `[P]` marks independent work that
can proceed in parallel; each task names concrete files.

## Phase 1: Setup

**Purpose**: Establish test and verification scaffolding without changing application behavior.

- [x] T001 Create `ContosoDashboard.Tests/ContosoDashboard.Tests.csproj` targeting .NET 10, add the application project reference and xUnit/test SDK dependencies, and include it in the repository's build/test workflow.
- [x] T002 Add `ContosoDashboard.Tests/Infrastructure/LocalDbFixture.cs` and `ContosoDashboard.Tests/Infrastructure/TemporaryStorageFixture.cs` for isolated database names and per-test temporary storage roots; ensure fixture cleanup never targets the developer's existing database or files.

## Phase 2: Foundational

**Purpose**: Establish safe persistence, common entities, storage, authorization, and durable processing before user-story implementation.

- [x] T003 Add migration baseline and additive migration tests in `ContosoDashboard.Tests/Data/DatabaseBootstrapTests.cs` for fresh LocalDB and a preserved copy of the current `EnsureCreated` schema; include an unexpected-schema failure case.
- [x] T004 Implement the safe database bootstrap and migration baseline in `ContosoDashboard/Data/DatabaseBootstrapper.cs`, `ContosoDashboard/Data/Migrations/`, and `ContosoDashboard/Program.cs`; preserve existing rows, reject unknown schemas with an actionable diagnostic, and never drop/recreate the database.
- [x] T005 [P] Add the shared persistence entities in `ContosoDashboard/Models/Document.cs`, `DocumentTag.cs`, `DocumentShare.cs`, `TaskDocumentLink.cs`, `DocumentActivity.cs`, and `DocumentDelivery.cs`, including integer keys, textual category, 255-character MIME type, lifecycle state, and rowversion revision.
- [x] T006 Configure entity relationships, uniqueness constraints, indexes, category validation support, and migrations in `ContosoDashboard/Data/ApplicationDbContext.cs` and `ContosoDashboard/Data/Migrations/`; prevent a task link unless document and task share the same non-null project.
- [x] T007 [P] Add `ContosoDashboard/Services/IFileStorageService.cs` and `LocalFileStorageService.cs` with opaque relative keys, server-generated GUID names, a storage root outside `wwwroot`, constrained path resolution, staged writes, read, and delete operations.
- [x] T008 Add common document result and revision types in `ContosoDashboard/Services/DocumentOperationResult.cs` and `DocumentRevision.cs` so services can distinguish validation, access denial/unavailability, conflict, cleanup failure, and success with warning.
- [x] T009 Add reusable current-user permission evaluation in `ContosoDashboard/Services/DocumentAuthorizationService.cs` and corresponding tests in `ContosoDashboard.Tests/Services/DocumentAuthorizationServiceTests.cs` for owner, project member, department Team Lead, responsible Project Manager, administrator, explicit recipient, and denied access.
- [x] T010 Add the durable work-processing foundation in `ContosoDashboard/Services/DocumentWorkProcessor.cs` and `DocumentWorkBackgroundService.cs`; poll persisted `DocumentDelivery` rows and dispatch handler implementations. Concrete notification/deletion handlers, including their idempotency and access checks, are implemented with their dependent stories.
- [x] T011 Register storage, authorization, document services, endpoint routes, and retry processing in `ContosoDashboard/Program.cs`; keep exceptions and startup/database errors visible through standard logging and user-facing failures.
- [x] T012 Run and pass the new migration/bootstrap and authorization tests; verify existing LocalDB rows remain intact and all existing application pages still build.

**Checkpoint**: Fresh and existing database paths are safe; shared document records,
storage, authorization, and durable work processing are ready.

## Phase 3: User Story 1 - Upload and Retrieve My Documents (Priority: P1) 🎯 MVP

**Goal**: Upload validated personal/project files with metadata and retrieve exact bytes through protected access.

**Independent Test**: Upload a valid personal file, view it in My Documents, and download
an identical copy without creating a project association or share.

### Tests for User Story 1

- [x] T013 [P] [US1] Add file validation and simulated-check unit tests in `ContosoDashboard.Tests/Services/DocumentFileValidatorTests.cs` for every allowed extension, content mismatch, macro-enabled content, zero bytes, exact 25,000,000-byte limit, one byte over, and simulated failure.
- [x] T014 [P] [US1] Add upload service integration tests in `ContosoDashboard.Tests/Services/DocumentUploadTests.cs` for required title/category, per-file batch outcomes, duplicate original filenames, byte-for-byte retrieval, failed metadata save compensation, and no accessible incomplete record.
- [x] T015 [P] [US1] Add protected content route tests in `ContosoDashboard.Tests/Endpoints/DocumentEndpointsTests.cs` for signed-out, owner, authorized reader, unauthorized user, safe filename/content disposition, PDF/image preview, and unsupported preview behavior.

### Implementation for User Story 1

- [x] T016 [US1] Implement `ContosoDashboard/Services/DocumentFileValidator.cs` and `SimulatedMalwareScanner.cs`; validate required metadata, allowlist, signature/package consistency, size, empty input, and macro-enabled package declarations, while clearly identifying that scanning is simulated.
- [x] T017 [US1] Implement upload and basic My Documents/download orchestration in `ContosoDashboard/Services/IDocumentService.cs` and `DocumentService.cs`; stage content, persist metadata/activity, compensate failed saves, authorize each operation, and return per-file outcomes.
- [x] T018 [US1] Implement authenticated preview/download routes in `ContosoDashboard/Endpoints/DocumentEndpoints.cs` and map them in `ContosoDashboard/Program.cs`; return no physical storage paths and recheck current permissions for every request.
- [x] T019 [US1] Build upload and basic My Documents UI in `ContosoDashboard/Pages/Documents.razor` and `ContosoDashboard/Shared/DocumentUploadForm.razor`; support multiple files with independent metadata/results, progress, labels, keyboard access, explicit simulated-scan warning, and `InputFile` state reset/stream-copy behavior.
- [x] T020 [US1] Run US1 unit/integration tests and verify the independent upload/download journey and failure cases in `ContosoDashboard.Tests/Services/DocumentFileValidatorTests.cs`, `DocumentUploadTests.cs`, and `DocumentEndpointsTests.cs`.

**Checkpoint**: An employee can upload and retrieve a document securely; invalid or
failed uploads cannot report success.

## Phase 4: User Story 2 - Find and Read Authorized Documents (Priority: P1)

**Goal**: Browse project documents and find permitted documents through filters, sorting, search, preview, and download.

**Independent Test**: Seed documents for multiple users/projects and compare list, filter,
search, preview, and direct access results as authorized and unauthorized users.

### Tests for User Story 2

- [ ] T021 [P] [US2] Add authorized query tests in `ContosoDashboard.Tests/Services/DocumentSearchTests.cs` for case-insensitive matching, all-terms search across fields, combined category/project/inclusive-date filters, sort directions, authorized counts, and zero restricted metadata leakage.
- [ ] T022 [P] [US2] Add project document access tests in `ContosoDashboard.Tests/Services/ProjectDocumentAccessTests.cs` for current project membership, responsible manager, department Team Lead, explicit share, membership removal, and inaccessible direct identifiers.

### Implementation for User Story 2

- [ ] T023 [US2] Add authorized list, filter, sort, search, and project-document queries in `ContosoDashboard/Services/DocumentService.cs`; apply current authorization before filters, result counts, and pagination, and require every search term to match at least one searchable field.
- [ ] T024 [US2] Extend `ContosoDashboard/Pages/Documents.razor` with category/project/date filters, title/date/category/size sort controls, search, empty/error states, and preview/download actions using labeled keyboard-operable controls.
- [ ] T025 [US2] Add the project documents section to `ContosoDashboard/Pages/ProjectDetails.razor`; use the authorized document service and show upload controls only when project contribution rules allow them.
- [ ] T026 [US2] Run US2 tests and verify the project and restricted-search acceptance scenarios in `ContosoDashboard.Tests/Services/DocumentSearchTests.cs` and `ProjectDocumentAccessTests.cs`.

**Checkpoint**: Authorized users can discover project and personal documents without
restricted results, counts, or metadata leaking through queries or direct requests.

## Phase 5: User Story 3 - Maintain Documents Within My Responsibilities (Priority: P2)

**Goal**: Edit metadata, replace files, and permanently delete documents with conflict safety and restart-persistent cleanup.

**Independent Test**: Exercise allowed and denied edit/replace/delete operations as owner,
department Team Lead, project manager, administrator, and read-only recipient.

### Tests for User Story 3

- [ ] T027 [P] [US3] Add metadata/revision tests in `ContosoDashboard.Tests/Services/DocumentMaintenanceTests.cs` for allowed fields, immutable owner/project/original upload time, stale revision conflicts, and no automatic overwrite.
- [ ] T028 [P] [US3] Add replacement/deletion failure tests in `ContosoDashboard.Tests/Services/DocumentLifecycleTests.cs` for old-byte preservation, immediate pending-deletion denial, file/reference cleanup failures, restart retry, and completion only after cleanup.

### Implementation for User Story 3

- [ ] T029 [US3] Implement revision-checked metadata edits and replacement in `ContosoDashboard/Services/DocumentService.cs`; retain old bytes until replacement acceptance, preserve stable identity/shares/task links/original upload time, and reject stale revisions without retry.
- [ ] T030 [US3] Implement confirmed deletion and pending cleanup in `ContosoDashboard/Services/DocumentService.cs` and `DocumentWorkProcessor.cs`; deny all access immediately, retry file and active-reference cleanup across restart, and retain only allowed minimal status/activity.
- [ ] T031 [US3] Add metadata edit, replacement, delete-confirmation, conflict, and pending-cleanup UI to `ContosoDashboard/Pages/Documents.razor` and `ContosoDashboard/Shared/DocumentMaintenanceDialog.razor`; show actionable failure and reload-before-retry guidance.
- [ ] T032 [US3] Run US3 tests and verify owner/manager/reader access plus injected replacement and cleanup failures in `ContosoDashboard.Tests/Services/DocumentMaintenanceTests.cs` and `DocumentLifecycleTests.cs`.

**Checkpoint**: Authorized managers maintain current documents safely; stale updates
conflict, failed replacements preserve content, and pending deletions remain inaccessible.

## Phase 6: User Story 4 - Share Documents With People and Departments (Priority: P2)

**Goal**: Let owners create read-only user/department shares with effective access, notifications, and Shared with Me discovery.

**Independent Test**: Share a document with an outside-project user and department and
verify current read-only access, notifications, deduplication, and denied mutations.

### Tests for User Story 4

- [ ] T033 [P] [US4] Add share and access tests in `ContosoDashboard.Tests/Services/DocumentSharingTests.cs` for owner-only grants, dynamic department membership, duplicate grants, overlapping recipients, deletion, and no project/task privilege expansion.
- [ ] T034 [P] [US4] Add notification retry tests in `ContosoDashboard.Tests/Services/DocumentNotificationDeliveryTests.cs` for one notice per distinct recipient, failed delivery warning, retry after restart, successful-delivery deduplication, and revoked-access suppression.

### Implementation for User Story 4

- [ ] T035 [US4] Implement owner-only, idempotent user/department share creation and effective shared-document queries in `ContosoDashboard/Services/DocumentService.cs`; resolve department members at access and notification time.
- [ ] T036 [US4] Implement durable share notification creation and retry handling in `ContosoDashboard/Services/DocumentWorkProcessor.cs` and `ContosoDashboard/Services/NotificationService.cs`; create notification and mark delivery complete atomically and recheck access on retry.
- [ ] T037 [US4] Add a document-specific notification type and safe document link behavior in `ContosoDashboard/Models/Notification.cs` and `ContosoDashboard/Pages/Notifications.razor`; stale or unauthorized links must not reveal content.
- [ ] T038 [US4] Build sharing controls and Shared with Me in `ContosoDashboard/Shared/DocumentShareDialog.razor` and `ContosoDashboard/Pages/SharedWithMe.razor`; show effective documents once and present notification warnings without undoing completed grants.
- [ ] T039 [US4] Run US4 tests and verify user/department recipients, cross-project read-only access, notification delivery, and denied reshare/mutations in `ContosoDashboard.Tests/Services/DocumentSharingTests.cs` and `DocumentNotificationDeliveryTests.cs`.

**Checkpoint**: Owners can grant read-only access to people/departments; retries do
not duplicate notices or deliver to former recipients.

## Phase 7: User Story 5 - Use Documents in Tasks and the Dashboard (Priority: P2)

**Goal**: Attach same-project documents to tasks, upload from task context, and show recent uploads/count on the dashboard.

**Independent Test**: Attach an eligible project document, upload from a task, and verify
task/project access plus the five newest uploads and total count.

### Tests for User Story 5

- [ ] T040 [P] [US5] Add task-document tests in `ContosoDashboard.Tests/Services/TaskDocumentTests.cs` for task and project authorization, inherited project association, same-project enforcement, duplicate prevention, inaccessible document rejection, and no access expansion.
- [ ] T041 [P] [US5] Add dashboard query tests in `ContosoDashboard.Tests/Services/DocumentDashboardTests.cs` for five newest uploads by original upload time and total non-deleted owner upload count.
- [ ] T042 [P] [US5] Add project-upload notice tests in `ContosoDashboard.Tests/Services/ProjectDocumentNotificationTests.cs` for current project members excluding uploader, exactly-once delivery, and retry access rechecks.

### Implementation for User Story 5

- [ ] T043 [US5] Implement task attachment and task-context upload operations in `ContosoDashboard/Services/DocumentService.cs` and `TaskService.cs`; require task edit/contribution permission, inherit the task project, enforce same-project attachment, and prevent duplicates or access expansion.
- [ ] T044 [US5] Implement project-upload notification work in `ContosoDashboard/Services/DocumentService.cs` and `DocumentWorkProcessor.cs`; notify current project members except the uploader and preserve successful upload on notification failure.
- [ ] T045 [US5] Add task document list, attach, and upload controls to `ContosoDashboard/Shared/TaskDocumentPanel.razor` and integrate it into `ContosoDashboard/Pages/Tasks.razor`; independently authorize task and document access.
- [ ] T046 [US5] Extend `ContosoDashboard/Services/DashboardService.cs` and `DashboardSummary` with the non-deleted document count and five newest owner uploads; exclude pending/deleted documents.
- [ ] T047 [US5] Add Recent Documents and document count to `ContosoDashboard/Pages/Index.razor` with empty/error states and safe protected links.
- [ ] T048 [US5] Run US5 tests and verify task/project boundary behavior, project-upload notifications, and dashboard ordering/count in the three US5 test files.

**Checkpoint**: Task links do not grant access on their own; dashboard content is
limited to the current user's non-deleted uploads.

## Phase 8: User Story 6 - Review Document Activity (Priority: P3)

**Goal**: Record document operations and let administrators generate date-filtered usage reports.

**Independent Test**: Run known successful/failed operations, compare report results with
the fixture, and verify non-administrators are denied.

### Tests for User Story 6

- [ ] T049 [P] [US6] Add activity/report tests in `ContosoDashboard.Tests/Services/DocumentReportTests.cs` for uploads, downloads, previews, shares, deletions, denied/failed outcomes, inclusive date filters, ranking, deleted references, and non-admin denial.

### Implementation for User Story 6

- [ ] T050 [US6] Ensure upload, download, preview, edit/replacement, share, task-link, and deletion service paths write minimal activity records in `ContosoDashboard/Services/DocumentService.cs` and `DocumentEndpoints.cs`; omit bytes, physical paths, and sensitive exception details.
- [ ] T051 [US6] Implement administrator-only date-filtered report queries in `ContosoDashboard/Services/DocumentReportService.cs` and `IDocumentReportService.cs` for successful upload file types, uploader activity, and document/user/date access counts with preview distinct from download.
- [ ] T052 [US6] Add the authorized reports page in `ContosoDashboard/Pages/DocumentReports.razor`; validate date ranges, show actionable empty/error states, and expose no report data to non-admin users.
- [ ] T053 [US6] Run US6 tests and compare report totals with the known activity fixture in `ContosoDashboard.Tests/Services/DocumentReportTests.cs`.

**Checkpoint**: Administrators can reconcile reports with recorded events; other users
cannot access reports or infer restricted document activity.

## Phase 9: Polish and Cross-Cutting Acceptance

**Purpose**: Verify the full spec, accessibility, performance, offline operation, and documentation.

- [ ] T054 [P] Add automated keyboard/label and accessible feedback checks for upload, list, filters, and confirmation dialogs in `ContosoDashboard.Tests/Accessibility/DocumentAccessibilityTests.cs`; record manual keyboard and screen-reader checks where automation is insufficient.
- [ ] T055 Add repeatable 500-document list/search, 25 MB upload, and PDF/JPEG/PNG preview timing fixtures in `ContosoDashboard.Tests/Performance/DocumentPerformanceTests.cs`; record machine, fixture, and network conditions for SC-001 through SC-003.
- [ ] T056 [P] Update `ContosoDashboard/README.md` with local storage location/configuration, offline setup, simulated-scan limitation, protected access behavior, and document feature usage; do not describe the training implementation as production-ready.
- [ ] T057 Run fresh/existing database migration verification, all focused tests, `dotnet build .\ContosoDashboard\ContosoDashboard.csproj`, and offline core workflow acceptance; preserve existing local data and report unmeasured performance thresholds as unverified.
- [ ] T058 Complete the requirements-to-tests acceptance record for FR-001–FR-030 and SC-001–SC-011 in `ContosoDashboard.Tests/` test names/results and the feature verification notes; document any blocked or unverified criterion without claiming it passed.

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No application feature prerequisites.
- **Foundational (Phase 2)**: Depends on test scaffolding; blocks all user-story implementation.
- **US1 (Phase 3)**: Depends on the foundational schema, storage, and authorization.
- **US2 (Phase 4)**: Depends on the US1 document service and protected read boundary.
- **US3 (Phase 5)**: Depends on US1 upload/storage and rowversion schema; the shared durable worker is foundational.
- **US4 (Phase 6)**: Depends on US1 active documents, authorization, and foundational durable work processing.
- **US5 (Phase 7)**: Depends on US1 document operations and foundational task/project models; project notification delivery uses the US4 durable delivery processor.
- **US6 (Phase 8)**: Depends on activity writes from US1, US3, US4, and US5.
- **Polish (Phase 9)**: Depends on the user stories included in the release.

### User Story Dependencies

- **US1 (P1)**: Starts after Phase 2; establishes the first independently demonstrable upload/retrieval workflow.
- **US2 (P1)**: Depends on US1 read/list service and protected endpoints.
- **US3 (P2)**: Depends on US1 document and storage lifecycle.
- **US4 (P2)**: Depends on US1 documents and shared authorization.
- **US5 (P2)**: Depends on US1 document operations; project-upload notices additionally depend on US4 retry processing.
- **US6 (P3)**: Depends on activity recording across earlier stories.

### Parallel Opportunities

- T005 and T007 can proceed in parallel after the test harness; T009's tests can be
  prepared alongside the shared model work. T006 depends on T005; T010 depends on the
  `DocumentDelivery` model.
- Within each story, independent test files marked `[P]` can be authored together
  before implementation.
- After US1, US2, US3, and US4 contain their stated prerequisites, their implementation
  can be parallelized across separate pages/services/tests. US5 must wait for the
  notification retry processor; US6 report implementation must wait for activity data.
- Tasks touching `Program.cs`, `ApplicationDbContext.cs`, `DocumentService.cs`, or the
  shared notification worker should be integrated serially to avoid conflicting edits.

## Implementation Strategy

1. Complete setup and foundational tasks; prove fresh and existing database bootstrap
   preserve data before feature work.
2. Deliver US1 as the MVP and stop for its independent upload, validation, authorization,
   and download checks.
3. Add P1 discovery (US2), then P2 maintenance/sharing/integration (US3–US5), validating
   each story at its checkpoint.
4. Add P3 reporting (US6), then complete accessibility, performance, offline, and
   traceability acceptance.
5. Do not mark performance or offline criteria passed without recorded measurements;
   do not use database deletion/recreation as a shortcut for test setup.
