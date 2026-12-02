# Quickstart: Document Upload and Management

This guide is the implementation acceptance checklist. It assumes the existing
training prerequisites (.NET 10 SDK and SQL Server LocalDB) and does not require
internet access after package restore.

## Start the Application

1. From the repository's `ContosoDashboard` directory, restore and build:

   ```powershell
   dotnet restore .\ContosoDashboard\ContosoDashboard.csproj
   dotnet build .\ContosoDashboard\ContosoDashboard.csproj
   ```

2. Start the application:

   ```powershell
   dotnet run --project .\ContosoDashboard\ContosoDashboard.csproj
   ```

3. Log in using the existing mock-login users. Use the existing seeded project and
   membership records when checking project access. Do not reset or delete the
   developer's LocalDB database to prepare this feature.

## Acceptance Walkthroughs

### Upload, browse, and retrieve (P1)

- Open Documents and upload a small valid PDF with a title and category.
- Confirm progress, per-file success, and the explicit simulated-scan/no-real-scanning
  warning. Check that the row displays title, category, upload date, size, and project.
- Download while signed in and compare the received bytes with the original. Preview
  a PDF or PNG and confirm other supported Office/text formats offer download.
- Try a zero-byte file, a file exactly 25,000,000 bytes, a file one byte larger, an
  unsupported extension, misleading content, blank title, and invalid category.
  Verify each result is actionable and valid siblings in a multi-file batch remain
  successful.
- Verify stored content is outside `wwwroot`, has a unique server-generated path,
  and is not reachable as a static file.

### Access, search, sharing, and maintenance

- As an unrelated employee, try direct preview/download and search for another user's
  restricted document; verify no content, metadata, or counts are disclosed.
- As a current project member, browse and retrieve project documents. Remove project
  membership and verify access changes on the next request.
- As an owner, share with one user and one department; verify read-only access,
  deduplicated notices, and Shared with Me. Confirm a manager cannot share another
  user's document and a share does not permit task/project access.
- As owner and authorized managers, edit metadata and replace content. Submit a stale
  revision after another change and verify a conflict with no overwrite.
- Cancel a deletion confirmation and verify no change. Confirm deletion and verify
  immediate denial; inject storage cleanup failure, restart, and verify pending state
  remains inaccessible until retry completes.

### Tasks, dashboard, activity, and reports

- Upload from an authorized task and verify inherited project/task association.
- Attach an existing same-project accessible document; reject personal,
  cross-project, and duplicate links. Confirm task access and document access are
  checked independently.
- Upload at least six documents as one user; confirm Recent Documents shows the five
  newest and the count includes all non-deleted uploads.
- As an administrator, compare date-filtered file-type, uploader, download, preview,
  share, and deletion reports to a known activity fixture. Verify a non-admin is
  denied.

## Automated Verification

- Run the focused `ContosoDashboard.Tests` suite after it is added.
- Run `dotnet build .\ContosoDashboard\ContosoDashboard.csproj`.
- Integration tests use isolated LocalDB database names and temporary storage roots.
  Verify both fresh-database migration and an existing `EnsureCreated` database with
  preserved sample/user rows.
- Test injected database-save, scanner, notification, replacement, and file-delete
  failures. Confirm visible errors, safe compensation, and restart-persistent retries.

## Performance and Offline Record

For SC-001 through SC-003, test the specified file and 500-visible-document limits,
record machine/OS, LocalDB fixture size, file sizes, and network conditions, and time
ten runs per scenario. Do not infer measured acceptance from compilation alone.
After restore/setup, disconnect the network and repeat the core upload, browse,
download, share/notification, task, and report workflows. Record environment-specific
failures as unverified; never represent the simulated check as malware protection.
