# Aptitude Test Platform - Backend Architecture & File Documentation

This document provides a comprehensive, file-by-file breakdown of the entire backend system for the Aptitude Test Practice Platform. 

The backend follows **Clean Architecture** principles, divided into four distinct layers (projects):
1. **AptitudeTest.Domain**: The core business entities and rules.
2. **AptitudeTest.Shared**: Cross-layer contracts (Interfaces, DTOs, Enums).
3. **AptitudeTest.Infrastructure**: Data access, external concerns, and service implementations.
4. **AptitudeTest.API**: The presentation layer (Controllers, Dependency Injection, Routing).

---

## 1. AptitudeTest.Domain
This project contains the core Entity Framework (EF) Core entities that map directly to the database tables. These are pure C# classes with no dependencies on outside layers.

*   **`Entities/User.cs`**: Inherits from ASP.NET Core `IdentityUser<Guid>`. Represents all users (Candidates, Admins, Moderators) in the system. Implements `IMustHaveTenant` to ensure data isolation.
*   **`Entities/CandidateProfile.cs`**: A one-to-one child entity of `User`. Stores Candidate-specific data such as `Points`, `Level`, `Accuracy`, and links to their historical tests.
*   **`Entities/AdminProfile.cs`**: A one-to-one child entity of `User`. Stores Admin-specific data.
*   **`Entities/AdminActivityLogEntry.cs`**: Tracks all actions performed by Admins (e.g., creating tests, reviewing questions) for auditing purposes.
*   **`Entities/Question.cs`**: The core question bank entity. Stores the `Category`, `SubTopic`, `Difficulty`, `Status`, and metadata required for the review workflow.
*   **`Entities/QuestionOption.cs`**: A child entity of `Question`. Represents the multiple-choice options for a specific question.
*   **`Entities/QuestionStatByCategory.cs`**: Tracks how many questions a candidate has solved in each specific category.
*   **`Entities/Test.cs`**: Represents a specific, assigned instance of an assessment for a candidate. Tracks the `TotalQuestions`, `PercentageScore`, `Status`, and timestamps.
*   **`Entities/TestQuestion.cs`**: The mapping table linking a specific `Test` to a `Question`. This represents the exact randomized pool of questions drawn for a candidate's test instance.

---

## 2. AptitudeTest.Shared
This project contains the shared contracts used by both the backend layers and the Blazor frontend.

### Interfaces
*   **`Interfaces/IMustHaveTenant.cs`**: A critical marker interface containing `Guid TenantId { get; set; }`. Any entity implementing this is automatically filtered by EF Core to enforce multi-tenant data isolation.
*   **`Interfaces/ITenantService.cs`**: Defines `GetTenantId()` to extract the current Tenant ID from the HTTP Request (usually via the JWT token).
*   **`Interfaces/IAuthService.cs`**: Defines `RegisterAsync()` and `LoginAsync()` for user authentication.
*   **`Interfaces/IQuestionService.cs`**: Defines `GetAllQuestionsAsync()` and `CreateQuestionAsync()` for Question Bank management.
*   **`Interfaces/ITestService.cs`**: Defines `CreateAndAssignTestAsync()` which houses the complex question-selection algorithm.
*   **`Interfaces/IDashboardService.cs`**: Defines `GetCandidateDashboardAsync()` to aggregate performance statistics.
*   **`Interfaces/IAdminService.cs`**: Defines `GetCandidatesAsync()` to fetch targetable candidates for test assignment.

### Enums
*   **`Enums/CandidateLevel.cs`**: `Beginner`, `Intermediate`, `Skilled`, `Advanced`, `Expert`, `Master`, `Grandmaster`.
*   **`Enums/Difficulty.cs`**: `Easy`, `Medium`, `Hard`.
*   **`Enums/QuestionStatus.cs`**: `Active`, `Archived`, `Deleted`.
*   **`Enums/TestStatus.cs`**: `Incomplete`, `Completed`.

### DTOs (Data Transfer Objects)
*   **Auth**: `LoginRequestDto.cs`, `LoginResponseDto.cs`, `RegisterRequestDto.cs`
*   **Questions**: `QuestionCreateDto.cs`, `QuestionResponseDto.cs`, `QuestionOptionDto.cs`
*   **Tests**: `CreateTestRequestDto.cs` (Payload from Admin UI containing topic arrays and difficulty counts), `TestCreateDto.cs`, `TestResponseDto.cs`, `TestQuestionDto.cs`, `TestSubmitDto.cs`, `AnswerDto.cs`.
*   **Dashboard**: `DashboardResponseDto.cs` (Contains aggregate stats), `CategoryStatDto.cs`, `CandidateSummaryDto.cs`.

---

## 3. AptitudeTest.Infrastructure
This project contains the concrete implementation of the business logic, database access, and EF Core configurations.

### Data Access
*   **`Data/AptitudeTestDbContext.cs`**: The core EF Core database context.
    *   *Role:* Defines all `DbSet<T>` tables. In the `OnModelCreating` function, it intercepts queries to inject **Global Query Filters** (`modelBuilder.Entity<T>().HasQueryFilter(e => e.TenantId == _tenantId)`), guaranteeing multi-tenant security at the database engine level.
*   **`Data/DbInitializer.cs`**: Contains the `Initialize()` function.
    *   *Role:* Automatically runs on startup to seed the database with required Roles ("Admin", "Candidate") and seed default users (`admin@test.com`, `user@test.com`) mapped to a `DefaultTenant`.
*   **`Migrations/*.cs`**: Auto-generated EF Core files tracking the history of database schema changes over time.

### Services (Business Logic Implementations)
*   **`Services/TenantService.cs`**: Implements `ITenantService`. Inspects the `IHttpContextAccessor` to pull the `TenantId` claim from the incoming JWT token.
*   **`Services/AuthService.cs`**: Implements `IAuthService`. Uses ASP.NET Core `UserManager` to create users, hash passwords, and generate JWT tokens using symmetric security keys.
*   **`Services/DashboardService.cs`**: Implements `IDashboardService`. Scans a candidate's completed tests to calculate their `TotalQuestionsSolved`, dynamically computes their `AverageScore`, and formats their recent test history for the UI.
*   **`Services/AdminService.cs`**: Implements `IAdminService`. Queries the ASP.NET Identity tables to fetch users specifically in the "Candidate" role.
*   **`Services/TestService.cs`**: Implements `ITestService`. **This is the most complex file in the system.** 
    *   *Function `CreateAndAssignTestAsync`:* Validates Admin inputs against FR-3.2 and FR-3.6. For each specified candidate, it queries the Active question bank, identifies questions the candidate has already seen, prioritizes unseen questions, and randomly draws the exact required number of Easy/Medium/Hard questions to perfectly match the Admin's configuration.
*   **`Services/QuestionService.cs`**: Implements basic CRUD logic for managing the Question Bank.

---

## 4. AptitudeTest.API
This is the entry point of the backend application. It exposes the Infrastructure logic over HTTP REST endpoints.

### Core Configuration
*   **`Program.cs`**: The bootstrapper.
    *   *Role:* Configures Cross-Origin Resource Sharing (CORS) so the Blazor app can talk to it. Configures the JWT Bearer Authentication middleware. Registers all Interfaces to their Infrastructure implementations via Dependency Injection (`builder.Services.AddScoped<...>`). Connects to SQL Server. Triggers the `DbInitializer`.

### Controllers (API Endpoints)
*   **`Controllers/AuthController.cs`**: 
    *   `POST api/Auth/register`: Accepts candidate registration.
    *   `POST api/Auth/login`: Validates credentials and returns the JWT.
*   **`Controllers/DashboardController.cs`**: 
    *   `GET api/Dashboard/me`: Protected by `[Authorize]`. Extracts the logged-in candidate's ID from the JWT and returns their full dashboard statistics.
*   **`Controllers/AdminController.cs`**:
    * `GET api/Admin/dashboard-activity`: Protected (`Roles:Admin`). Handled by `AdminController.GetDashboardActivity`. No parameters.
    * `GET api/Admin/Users`: Protected (`Roles:Admin`). Handled by `AdminController.GetUsers`. No parameters. 
    *   `GET api/Admin/Candidates`: Protected by `[Authorize(Roles = "Admin")]`. Returns users eligible for test assignment.
*   **`Controllers/TestController.cs`**:
    *   `POST api/Test/Assign`: Protected by `[Authorize(Roles = "Admin")]`. Accepts the `CreateTestRequestDto` from the Admin UI, extracts the Admin's user ID from the token, and passes execution to `TestService` to generate the test instances.
*   **`Controllers/QuestionController.cs`**:
    *   `GET api/Question`: Returns all questions.
    *   `POST api/Question`: Admin-only endpoint to add new questions to the bank.
