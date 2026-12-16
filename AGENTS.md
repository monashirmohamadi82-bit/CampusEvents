# Campus Events - Agent Instructions

## Project Overview

Campus Events is a university event management system. Follow the scope and requirements in this file. Do not implement features outside the agreed exercise without the user's approval. Event attendance tracking is outside the first-version scope.

## Technology and Architecture

- Backend: C# and ASP.NET Core Web API
- Frontend: React, preferably with TypeScript
- Database: SQL Server
- ORM: Entity Framework Core
- Authentication: ASP.NET Core Identity and JWT
- Backend tests: xUnit
- Frontend end-to-end tests: Playwright

The primary architecture is MVC:

- **Model:** backend entities and models
- **View:** React pages and components
- **Controller:** ASP.NET Core Web API controllers

Use the following responsibility-separated layers:

- **Api:** receive HTTP requests, handle authentication and access control, and return responses.
- **Application:** use cases, services, validation, and DTOs.
- **Domain:** core entities, states, and domain concepts.
- **Infrastructure:** database access, EF Core, Identity, and migrations.
- **Frontend:** React user interface and API communication.
- **Tests:** unit, integration, and user-interface tests.

Controllers must not access the database directly. Business rules must not be implemented in controllers or React. Keep controllers focused on HTTP concerns and put business logic in independent Application-layer services.

## Roles and Authorization

The only roles are `Student`, `Organizer`, and `Admin`. Every user must have exactly one role.

- Enforce authorization on the server. Hiding frontend controls is not authorization.
- A student may only perform actions on their own account and registrations.
- An organizer may only manage their own events.
- Only an administrator may manage users and assign or change roles.
- Enforce the one-role-per-user constraint in both user-management services and the database design.

## Business Rules

Implement all rules R1–R7 in independent services in the Application layer:

- **R1 — Capacity:** confirmed registrations must never exceed an event's capacity.
- **R2 — Waitlist:** when capacity is full, add the student to the end of the waitlist.
- **R3 — Automatic promotion:** when a confirmed student cancels, automatically confirm the first eligible student on the waitlist.
- **R4 — One registration record:** each student has exactly one registration record per event. A duplicate active registration is not allowed. Re-registration after cancellation reactivates the same record.
- **R5 — Time limit:** registration and cancellation are forbidden after the event starts. Do not add separate registration-window start or end fields to the first-version scope.
- **R6 — Capacity reduction:** an event's capacity cannot be reduced below its current number of confirmed registrations.
- **R7 — Event cancellation:** hide cancelled events from public listings, but retain the event and registration records.

Order the waitlist by `WaitlistEnteredAt`, then by the registration record's identifier. When a cancelled registration is reactivated and placed on the waitlist, update `WaitlistEnteredAt` so it receives the correct new position.

## Database Integrity and Concurrency

- Add a unique database constraint for the `(EventId, StudentId)` pair in registrations.
- Do not physically delete cancelled events or their registration records.
- Make registration, cancellation, waitlist promotion, event cancellation, and capacity changes safe under concurrent requests.
- Use SQL Server transactions and an appropriate coordination/locking strategy to preserve capacity and registration invariants.
- Cancellation of a confirmed registration and promotion of the first waitlisted student must be atomic.
- Do not rely on frontend validation or an in-memory check to enforce database invariants.

## Coding Standards and Scope

- Write clear, simple, maintainable code.
- Use meaningful English names for classes, methods, and variables.
- Avoid duplicating business logic.
- Use `async`/`await` for asynchronous operations where appropriate.
- Validate inputs on the server.
- Never put passwords, tokens, connection strings, or other secrets in source code or Git.
- Do not add dependencies or change the architecture without first explaining the reason and obtaining the user's approval.
- Do not make unrelated changes or implement unapproved features.

## User Interface Language

- All text presented to users in the application must be in Persian, including errors and validation messages, success messages, warnings, help text, and operation confirmations.
- Use Persian for button labels, page titles, forms, placeholders, empty states, and messages related to sign-in, registration, email confirmation, password recovery, and user management.
- Backend error messages intended to be shown in the frontend must be clear, understandable Persian.
- Keep technical identifiers in English, including class, method, and variable names, API routes, and database field names.
- Do not rename libraries or internal programming messages solely to translate them.
- Ensure Persian display text is well-written, clear, non-ambiguous, and presented with appropriate right-to-left layout. Avoid literal or confusing translations.

## Tests

Provide at least one automated test for each rule R1–R7. Also test:

- Authentication and logout
- Role-based access control
- Rejection of attempts to edit another organizer's event
- Prevention of duplicate active registrations
- Concurrent registrations and capacity limits
- Automatic waitlist promotion

Use SQL Server integration tests for concurrency and transaction scenarios; unit tests alone are insufficient to verify those behaviors.

## Git, CI, and Documentation

- Make changes in small, reviewable steps.
- After each approved step, report changed files and how the work was verified.
- Backend and frontend tests must run in GitHub Actions on every push and pull request. The workflow belongs at `.github/workflows/ci.yml`; do not create or modify it unless that implementation step is approved.
- `README.md` and `PROMPTS.md` will be completed in later, separately approved steps.

## Collaboration and Approval

The user is learning React and developing this project with AI assistance:

- Before each step, explain its goal and intended changes in simple terms.
- Break work into small steps.
- Do not proceed to the next step without the user's explicit approval.
- Avoid unnecessary changes.
- When a significant technical decision has multiple reasonable options, explain the options and recommendation before proceeding.
