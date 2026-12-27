# Campus Events – AI Prompts Documentation

## 1. Project Overview

**Project Name:** Campus Events

**Purpose:** Design and develop a web-based university event management system for the University of Kurdistan.

The system allows students to discover events and register for them, organizers to manage their own events and participants, and administrators to manage users, organizers, and all events.

### Technology Stack

- **Backend:** C#, ASP.NET Core Web API, .NET 10
- **Frontend:** React, TypeScript, Vite, CSS
- **Database:** Microsoft SQL Server
- **ORM:** Entity Framework Core
- **Authentication:** ASP.NET Core Identity and JWT
- **Testing:** xUnit and integration tests
- **Email:** Gmail SMTP and MailKit
- **CI/CD:** GitHub Actions

### Architecture

The project follows a layered architecture with MVC principles:

- **Domain:** Entities, enums, and core domain models.
- **Application:** Business logic, service contracts, DTOs, and application interfaces.
- **Infrastructure:** Database access, EF Core, Identity, email services, and external integrations.
- **Api:** Controllers, HTTP endpoints, authentication configuration, and dependency injection.
- **Frontend:** React components, pages, API services, and user interfaces.
- **Tests:** Unit and integration tests.

Business logic must remain in the appropriate Application and Infrastructure layers rather than being implemented inside controllers or frontend components.

---

## 2. General AI Development Instructions

The following principles were included in the development prompts:

1. Read `AGENTS.md` before starting each development task.
2. Inspect the existing project structure and relevant source files before making changes.
3. Reuse existing interfaces, DTOs, services, and implementations whenever possible.
4. Avoid duplicate code and unnecessary dependencies.
5. Preserve previously implemented functionality.
6. Make changes only within the scope of the current task.
7. Do not expose passwords, tokens, connection strings, or other sensitive information.
8. Keep business logic outside controllers.
9. Apply authentication, authorization, and validation on the backend.
10. Write appropriate automated tests for new functionality.
11. Build the solution and run relevant tests after implementation.
12. Run `git diff --check` when requested.
13. Explain important technical decisions in simple language.
14. Report modified and created files, build results, test results, and remaining limitations.
15. Do not create commits or push changes unless explicitly requested.

---

## 3. Main Development Prompts

### 3.1. Initial Project Design

**Goal:** Design the Campus Events system before implementation.

The initial prompt requested:

- C# and ASP.NET Core Web API for the backend.
- React for the frontend.
- SQL Server and Entity Framework Core for data access.
- MVC architecture with separated business logic.
- Three user roles: Student, Organizer, and Admin.
- Event categories: Workshop, Seminar, Competition, ScientificVisit, and Other.
- Database design, relationships, constraints, and indexes.
- API design and implementation planning.
- A detailed mapping of business requirements R1–R7.
- Security, concurrency, and automated testing considerations.

The design also specified that the first version would not include attendance tracking.

### 3.2. AGENTS.md Creation

**Goal:** Establish project-wide AI development instructions.

The prompt requested a root-level `AGENTS.md` containing:

- Technology stack and architecture.
- Responsibilities of each project layer.
- Coding and naming conventions.
- Database and relationship constraints.
- Business requirements R1–R7.
- Authentication and authorization rules.
- Testing requirements.
- Git and documentation practices.

Only `AGENTS.md` was to be created during this task.

### 3.3. Initial Solution Structure

**Goal:** Create the initial backend and frontend projects.

Requested structure:

- `CampusEvents.Api`
- `CampusEvents.Application`
- `CampusEvents.Domain`
- `CampusEvents.Infrastructure`
- `CampusEvents.Tests`
- `Frontend`
- `README.md`

Backend projects were to use ASP.NET Core Web API, Class Library, and xUnit templates as appropriate.

Frontend was to use React, TypeScript, and Vite.

At this stage, database configuration, Identity, JWT, entities, and event-related APIs were explicitly excluded.

### 3.4. Domain Entities

**Goal:** Implement the core Domain models.

Requested files:

- `Entities/Event.cs`
- `Entities/Registration.cs`
- `Enums/EventCategory.cs`
- `Enums/RegistrationStatus.cs`

The Event entity included event information, capacity, organizer ownership, cancellation status, timestamps, optional cover image, and concurrency information.

The Registration entity included event and student identifiers, registration status, registration time, and waitlist entry time.

The Domain layer was required to remain independent of EF Core and ASP.NET Core.

### 3.5. Database Infrastructure

**Goal:** Configure EF Core and SQL Server.

The prompts requested:

- A compatible EF Core version for .NET 10.
- `ApplicationDbContext` in Infrastructure.
- Event and Registration DbSets.
- One-to-many Event–Registration relationship.
- Unique index on `(EventId, StudentId)`.
- Text length and nullable property configuration.
- SQL Server concurrency handling.
- Secure connection string configuration.

No event registration business logic or new event APIs were to be implemented at this stage.

### 3.6. Development Database Connection

**Goal:** Configure the Development SQL Server connection.

The prompt specified:

- SQL Server: `DESKTOP-4TE4D8J`
- Database: `CampusEventsDb`
- Windows Authentication.
- User Secrets for local configuration.
- No credentials or secrets in committed files.
- Review of `.gitignore`.
- No migration creation or database creation during this task.

### 3.7. Initial Database Migration

**Goal:** Create the initial EF Core migration.

Requested tasks:

- Check the installed `dotnet-ef` version.
- Use a compatible local tool version.
- Create `InitialCreate` in Infrastructure.
- Use the API project as the startup project.
- Verify Events, Registrations, keys, indexes, constraints, and RowVersion.
- Build the solution.
- Do not execute `Update-Database` or create the database.

### 3.8. Authentication and User Management Contracts

**Goal:** Define Application-layer contracts and DTOs.

The prompts requested:

- `IAuthenticationService`
- `IUserManagementService`
- Registration, login, refresh, logout, and current-user operations.
- Admin user creation and role-management operations.
- DTOs without sensitive response properties.
- Use of the existing `UserRole` enum.
- String user identifiers.
- Async methods with `CancellationToken`.

Application was not to depend on Infrastructure or ASP.NET Core Identity.

### 3.9. Student Registration

**Goal:** Implement public student registration.

Requirements:

- Register with first name, last name, email, and password.
- Public registration must always create a Student.
- Handle duplicate email addresses.
- Use ASP.NET Core Identity for password storage.
- Create accounts with `EmailConfirmed = false`.
- Generate confirmation tokens through Identity.
- Never expose confirmation tokens in public API responses.
- Keep email sending behind a separate interface.
- Keep registration logic outside controllers.

Login, JWT, refresh tokens, and password recovery were excluded from this stage.

### 3.10. Email Sending and Email Confirmation

**Goal:** Implement Gmail SMTP and email verification.

Requirements:

- Gmail SMTP: `smtp.gmail.com`, port `587`, STARTTLS.
- Use MailKit if required.
- Read sender address and App Password from Configuration.
- Use User Secrets in Development.
- Send an email confirmation link after registration.
- Implement an email confirmation endpoint.
- Validate the user ID and Identity confirmation token.
- Redirect users to a configurable frontend address.
- URL-encode confirmation parameters.
- Prevent unconfirmed accounts from logging in.
- Add appropriate tests.

Secrets, passwords, and confirmation tokens must never be logged.

### 3.11. User Login

**Goal:** Implement the login endpoint.

Requested endpoint:

`POST /api/auth/login`

Requirements:

- Authenticate using email and password.
- Reject unconfirmed accounts.
- Generate an Access Token.
- Store the Refresh Token in an appropriately secured HttpOnly cookie.
- Never return the Refresh Token in JSON.
- Avoid revealing whether an account exists.
- Preserve Identity security and failed-login restrictions.
- Return Persian user-facing messages.
- Add login tests.

### 3.12. Password Recovery

**Goal:** Implement email-based one-time-code password recovery.

Requested endpoints:

- `POST /api/auth/forgot-password`
- `POST /api/auth/verify-reset-code`
- `POST /api/auth/reset-password`

Security requirements:

- Six-digit code sent by email.
- Five-minute expiration.
- Maximum five incorrect attempts.
- Store only a hashed recovery code.
- Restrict resend requests.
- Do not reveal whether an email is registered.
- Require successful code verification before password reset.
- Use a temporary, expiring, single-use reset authorization.
- Use standard ASP.NET Core Identity password APIs.
- Invalidate previous sessions and refresh tokens after successful password reset.

Tests were requested for valid and invalid emails, codes, expiration, attempt limits, reuse, reset authorization, password changes, and refresh-token invalidation.

### 3.13. Admin User Management Review and Implementation

**Goal:** Review and implement administrative user management.

The review prompt first requested an assessment without modifying files.

The implementation prompt then requested:

- List users with non-sensitive information.
- Retrieve user details.
- Change roles between Student and Organizer.
- Create Organizer accounts through the existing contract.
- Restrict all administrative endpoints to Admin.
- Prevent public creation of Admin accounts.
- Prevent demotion of the last Admin.
- Protect against concurrent changes that could remove the last Admin.
- Keep sensitive fields out of response DTOs.
- Use appropriate SQL Server transaction handling.
- Add authorization, integration, and concurrency tests.

### 3.14. User Profile Management

**Goal:** Add profile viewing and editing.

Requested endpoints:

- `GET /api/users/me`
- `PUT /api/users/me`
- `PUT /api/admin/users/{userId}`

Requirements:

- All authenticated roles can view their own profile.
- Users can edit their own first and last names.
- User identity must come from the JWT, not request input.
- Email changes must use ASP.NET Core Identity's secure confirmation mechanism.
- The previous email must remain active until the new email is confirmed.
- Admin can edit other users' names, but cannot change their email through the administrative endpoint.
- Roles must not be editable through profile endpoints.
- Sensitive information must not be exposed.

### 3.15. Student Academic Information and Account Status

**Goal:** Add academic information and account activation management.

Student academic fields:

- `StudentNumber`
- `FieldOfStudy`
- `StudyLevel`
- `Specialization` (optional)

Study levels:

- Associate
- Bachelor
- Master
- Doctorate

The prompt required:

- Unique student numbers.
- Academic information only for Student accounts.
- No University field.
- Prevention of duplicate accounts for active or deactivated student numbers.
- Preservation of existing account history.
- Distinguishing self-deactivation from Admin deactivation.
- Secure reactivation with email ownership verification.
- Admin-only reactivation of Admin-deactivated accounts.
- Blocking login and refresh for inactive accounts.
- Invalidating existing sessions and refresh tokens after deactivation.
- Profile and administrative academic-information management.
- A migration that is created but not executed.
- Tests for uniqueness, activation, deactivation, access control, and history preservation.

### 3.16. Event Management

**Goal:** Implement event management for Organizer and Admin.

The prompt requested:

- Create, list, retrieve, edit, and cancel events.
- Organizer ownership enforcement.
- Full Admin access.
- Admin-created events defaulting to the Admin as owner.
- Admin-only transfer of event ownership.
- Separate `CreatedByUserId` and `OrganizerId` fields.
- Preservation of creator identity.
- Event validation.
- Capacity validation against confirmed registrations.
- Concurrency handling with RowVersion.
- Preservation of events and registration history after cancellation.
- Automated tests for ownership, permissions, validation, cancellation, and concurrency.

A migration for `CreatedByUserId` was permitted if necessary, but it was not to be applied to the database.

### 3.17. Events by Organizer

**Goal:** Add or complete organizer-specific event retrieval.

Requested endpoint:

`GET /api/events/by-organizer/{organizerId}`

Rules:

- Only authenticated Organizer and Admin users can access it.
- Organizer can view only their own events.
- Admin can view events for any Organizer.
- Return 404 when the Organizer does not exist.
- Include cancelled events in the administrative list.
- Do not change the public events endpoint.
- Add authorization and integration tests.

### 3.18. Event Registration and Waitlist

**Goal:** Implement student event registration and waitlist management.

The main business rules were:

- **R1:** Confirmed registrations must never exceed event capacity.
- **R2:** Students must enter the end of the waitlist when capacity is full.
- **R3:** Cancelling a confirmed registration automatically promotes the first eligible waitlisted student.
- **R4:** Each student has only one registration record per event. Re-registration reactivates the existing record.
- **R5:** Registration and cancellation are prohibited after an event starts.
- **R6:** Capacity cannot be reduced below the number of confirmed registrations.
- **R7:** Cancelling an event cancels its active registrations, preserves their records, and hides the event from public listings.

Additional requirements:

- Only Students can register or cancel their registrations.
- Waitlist order must be preserved using `WaitlistEnteredAt`.
- Registration, cancellation, and promotion must be transactionally safe.
- SQL Server must genuinely enforce concurrency and capacity safety.
- Mock-only tests are insufficient for concurrency requirements.
- Cancelled events and started events must reject new registrations.

Automated tests were requested for R1–R7, duplicate registrations, waitlist promotion, role access, and concurrent registration.

### 3.19. Event Participants

**Goal:** Provide an event participant list for authorized users.

Requirements:

- Only the event's Organizer and Admin can access participant information.
- Confirmed and Waitlisted registrations must be displayed separately.
- Waitlist entries must be ordered correctly.
- Cancelled registrations must not appear among active participants.
- Return only necessary student information, such as first name, last name, and student number.
- Never expose passwords, tokens, or sensitive account information.
- Use efficient EF Core queries and DTOs.
- Add ownership, authorization, ordering, and filtering tests.

### 3.20. Organizer Event Dashboard Data

**Goal:** Complete event listing for organizers and administrators.

Requirements:

- Organizer sees only events currently assigned to them.
- Admin can see all events and optionally filter by Organizer.
- Cancelled events must remain visible for historical purposes.
- Event summaries include title, category, dates, location, capacity, confirmed count, waitlist count, and cancellation status.
- Participant details must not be returned by this endpoint.
- Reuse existing endpoints and avoid duplicate routes.

### 3.21. README and GitHub Actions

**Goal:** Complete the main project documentation and CI workflow.

README requirements:

- Project introduction and main features.
- Technology stack.
- Main folder structure.
- Prerequisites.
- Secure User Secrets and connection-string configuration.
- Backend and frontend startup commands.
- A documented command for running all tests.
- EF Core migration instructions.

GitHub Actions requirements:

- Run on every Push and Pull Request.
- Restore and build the solution.
- Execute automated tests.
- Execute SQL Server integration tests genuinely, not just mocked tests.
- Configure CI appropriately for SQL Server-dependent tests.
- Fail the workflow when build or tests fail.
- Never expose secrets in workflow logs.

### 3.22. Email Notification Outbox Infrastructure

**Goal:** Implement the email notification Outbox infrastructure and background worker.

Requested components:

- `EmailNotification` model.
- Unique `DeduplicationKey`.
- Notification types and Pending, Sent, Failed, and Skipped statuses.
- EF Core configuration and DbSet.
- Atomic notification claiming.
- Protection against simultaneous processing by multiple workers.
- Email delivery through the existing `IEmailSender` or a suitable contract.
- Maximum five delivery attempts.
- Safe error handling and retry scheduling.
- `EmailNotificationWorker` using `BackgroundService`.
- Periodic processing every 30 seconds.
- Dependency Injection registration.

A migration and relevant tests were requested, but the migration was not to be executed.

At this stage, the Outbox was to remain independent of registration, cancellation, waitlist promotion, and event cancellation workflows.

### 3.23. Comprehensive Frontend Development

**Goal:** Develop a complete, Persian, responsive frontend connected to the real backend.

Technology:

- React
- TypeScript
- Vite
- CSS
- ASP.NET Core Web API

Visual identity:

- Primary blue: `#2F529E`
- Dark blue: `#233F7A`
- Light blue: `#EAF0FC`
- Accent red: `#D52551`
- White: `#FFFFFF`

The prompt required:

- Persian language and RTL layout.
- Vazirmatn or a similar readable Persian font.
- University of Kurdistan logo and campus image.
- Responsive desktop, tablet, and mobile layouts.
- A modern academic design.
- No green color in the design theme.
- Inspiration from `https://yarandievent.com/` without directly copying its design.

Required pages and features:

**Public pages**
- Homepage and hero section.
- Upcoming events.
- Event categories.
- Search and filtering.
- Event listing and details.
- Registration status and registration actions.

**Authentication and account**
- Student registration.
- Login.
- Email confirmation.
- Password recovery.
- Six-digit code verification.
- Password reset.
- Profile viewing and editing.
- Account deactivation and supported reactivation.

**Student dashboard**
- Registered events.
- Confirmed and Waitlisted status.
- Waitlist position.
- Registration and cancellation.
- Cancelled event history.
- Academic profile management.

**Organizer dashboard**
- Organizer-owned event listing.
- Event creation, editing, and cancellation.
- Event details and capacity.
- Confirmed participants and waitlist.

**Admin dashboard**
- User listing and management.
- Role changes between Student and Organizer.
- Organizer account creation.
- Account activation and deactivation.
- User profile management.
- Full event management.
- Organizer assignment.
- Event participant management.

Frontend integration requirements:

- Inspect actual backend endpoints and DTOs before implementation.
- Use real APIs rather than mock data.
- Centralize API communication.
- Use `VITE_API_BASE_URL`.
- Match TypeScript types to actual backend DTOs.
- Handle HTTP errors, loading states, and empty states.
- Manage Access Token and Refresh Token according to backend authentication.
- Never store Refresh Tokens in LocalStorage.
- Enforce UI-level role-based navigation while retaining backend authorization as the actual security boundary.
- Display dates in the Persian calendar.
- Add confirmation for sensitive actions.
- Preserve existing email verification and account activation flows.

Quality requirements:

- Build the frontend.
- Fix TypeScript errors.
- Run the available lint checks.
- Verify main routes and forms.
- Check API integration.
- Verify role-based navigation.
- Check responsive layouts.
- Add or complete Playwright tests when appropriate.

---

## 4. Important Business and Security Requirements

The following requirements apply across the project:

### Roles

Exactly three roles are supported:

- Student
- Organizer
- Admin

Each user must have exactly one role.

Public registration must always create a Student account. Admin accounts must not be created through public registration or the Organizer management API.

### Event Ownership

- Organizers manage only events assigned to them.
- Admins can manage all events.
- Only Admins can transfer event ownership.
- `CreatedByUserId` identifies the original creator.
- `OrganizerId` identifies the current responsible Organizer.

### Registration and Waitlist

R1–R7 must be enforced by the backend and protected against concurrent operations.

The unique registration record per `(EventId, StudentId)` must be preserved. Re-registration must reactivate the existing record rather than create a duplicate.

### Account Security

- Passwords must be handled through ASP.NET Core Identity.
- Email confirmation is required for login.
- Refresh Tokens must be protected.
- Inactive accounts must not be able to log in or refresh their sessions.
- Sensitive information must never be exposed in API responses or logs.

### Data Preservation

Event, registration, and user history must be preserved when accounts or events are deactivated or cancelled.

---

## 5. Verification and Reporting Requirements

Development prompts repeatedly requested the following checks, depending on the scope of each task:

- Build the full .NET solution.
- Build the frontend.
- Run xUnit tests.
- Run SQL Server integration tests.
- Run Playwright tests when applicable.
- Run `git diff --check`.
- Review migrations before execution.
- Report all created and modified files.
- Report added dependencies and their reasons.
- Report build and test results.
- Explain technical decisions and remaining limitations.

A successful build alone must not be treated as proof that all business requirements have been tested.

---

## 6. Important Notes About This Prompt History

- The prompts were collected from the project's development conversations and organized by development objective.
- Some original stage numbers were repeated or contained typing errors. The sections above are organized by subject and development sequence rather than preserving every original numbering error.
- Several prompts requested an initial review without changing files, followed by a separate implementation prompt.
- Some requirements were refined in later prompts, especially event ownership, registration reactivation, account status, and event cancellation.
- This document records the requested development scope. It does not independently certify that every requested feature was implemented successfully.
- Actual implementation status, migration execution, test results, and final repository contents must be verified against the source code and Git history.

**End of AI Prompt Documentation**