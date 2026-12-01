<!--
Sync Impact Report
Version change: unratified scaffold -> 1.0.0 (initial adoption)
Modified principles:
- PRINCIPLE_1_NAME -> I. Specification-Driven Delivery
- PRINCIPLE_2_NAME -> II. Local and Offline Training First
- PRINCIPLE_3_NAME -> III. Clear Responsibilities and Simple Design
- PRINCIPLE_4_NAME -> IV. Authorization at Every Protected Boundary
- PRINCIPLE_5_NAME -> V. Verifiable Behavior and Explicit Failures
Added sections: Technical Constraints; Development Workflow and Quality Gates;
Governance (completed from scaffold).
Removed sections: none.
Deferred TODOs: none.
Dependent templates and commands: unchanged; read this constitution at runtime.
Review note: remove this temporary report before committing the constitution.
-->

# ContosoDashboard Constitution

## Core Principles

### I. Specification-Driven Delivery

Feature work MUST begin with a specification containing prioritized user journeys,
acceptance scenarios, edge cases, and measurable success criteria. The implementation
plan MUST identify affected layers, dependencies, and constitution compliance before
implementation tasks begin. Tasks MUST trace to specified requirements and deliver
independently verifiable user value. Unresolved decisions affecting scope, permissions,
or data integrity MUST be clarified before the affected implementation proceeds.

### II. Local and Offline Training First

After documented prerequisite and dependency setup, training workflows MUST run locally
without cloud accounts, paid services, or external service availability. Persistence
MUST use SQL Server LocalDB and, when file storage is needed, the local filesystem by
default. New replaceable infrastructure integrations MUST expose interface boundaries
and use dependency injection so business logic does not depend on a cloud provider.
Cloud alternatives MAY be documented but MUST NOT become mandatory for training.

### III. Clear Responsibilities and Simple Design

Changes MUST preserve the existing separation between Models, Data, Services, Pages,
and Shared UI components. Business rules and resource authorization MUST reside in
services rather than only in UI components. Persistence relationships and constraints
MUST be represented consistently in Entity Framework Core models and configuration.
Implementations MUST reuse existing patterns and introduce only dependencies and
abstractions required by the specified behavior or replaceable infrastructure boundary.
Unrelated refactoring and speculative production infrastructure are out of scope.

### IV. Authorization at Every Protected Boundary

Protected pages MUST require authentication. Services MUST verify the current user's
permissions for each protected resource operation, including access by identifier;
hiding UI controls is not authorization. Changes MUST preserve role permissions and
user data isolation. Inputs, including uploaded files when introduced, MUST be validated
at the service boundary before persistence or filesystem access. Credentials and real
personal data MUST NOT be committed. Mock login MUST remain explicitly identified as
training-only and MUST NOT be represented as production-ready identity management.

### V. Verifiable Behavior and Explicit Failures

Each changed user journey MUST have repeatable acceptance verification covering its
success path, relevant boundary conditions, and failure behavior. Authorization changes
MUST include denied-access and cross-user access checks. Plans MUST state which checks
are automated and which are manual, with a rationale for manual-only verification.
Existing relevant tests and the application build MUST pass before code changes are
declared complete; unavailable checks MUST be reported as unverified, not passed.
Failures MUST be surfaced to the user appropriately and logged with diagnostic context
without exposing secrets or sensitive data. Silent catches and false success responses
are prohibited.

## Technical Constraints

- The baseline stack is .NET 10, ASP.NET Core, Blazor Server, Entity Framework Core,
  SQL Server LocalDB, and the existing Bootstrap styling conventions.
- Framework upgrades or replacements MUST be explicitly scoped in a specification,
  including local setup compatibility and migration impact.
- Cookie-based mock authentication and claims-based role authorization MUST remain
  usable without an external identity provider.
- New features MUST preserve existing navigation, authorized workflows, and data
  relationships unless the specification explicitly defines a behavior change.
- New UI interactions MUST support keyboard operation, associated input labels, and
  readable validation feedback consistent with the surrounding application.
- Documentation MUST distinguish the educational implementation from production
  requirements. This project MUST NOT claim production readiness.

## Development Workflow and Quality Gates

1. Define the feature specification and resolve critical ambiguities before planning.
2. Record a Constitution Check in the implementation plan before research and repeat
   it after design. Each principle MUST have a compliance statement or a documented
   deviation requiring maintainer approval before implementation.
3. Break work into dependency-aware tasks organized by user journey. Include acceptance
   verification and any required documentation updates in those tasks.
4. Implement focused changes using existing conventions. Update setup, usage, and
   limitation documentation when the corresponding behavior changes.
5. Before acceptance, review requirement traceability, authorization, local operation,
   validation results, and remaining limitations. A failed gate MUST be resolved or
   explicitly recorded as blocking completion.

Documentation-only amendments require document consistency checks, not an application
build. Existing starter-code limitations do not require unrelated remediation; any
limitation affecting new work MUST be documented and addressed in its plan.

## Governance

This constitution governs project specifications, plans, tasks, implementation, and
reviews. Conflicting project guidance MUST be reconciled with it before affected work
proceeds. Every feature review MUST check compliance with the principles and gates.

Amendments MUST document the proposed rule change, rationale, affected workflows, and
any migration or follow-up work. A project maintainer MUST approve an amendment before
it is treated as ratified. Approved changes MUST update this document, its version,
and the last-amended date; the original ratification date MUST remain unchanged.

Constitution versions follow semantic versioning: MAJOR for incompatible principle
removal or redefinition, MINOR for new principles or materially expanded obligations,
and PATCH for clarifications without changed obligations. Version 1.0.0 establishes
the initial governance baseline. Temporary amendment reports MUST be removed before
the amended constitution is committed.

Exceptions MUST identify the affected rule, reason, simpler alternatives considered,
scope, maintainer approval, and follow-up resolution in the implementation plan.
Undocumented deviations MUST NOT pass the Constitution Check.

**Version**: 1.0.0 | **Ratified**: 2026-12-01 | **Last Amended**: 2026-12-01
