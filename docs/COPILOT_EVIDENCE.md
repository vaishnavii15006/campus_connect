# Evidence of GitHub Copilot Usage (Milestone 4)

This document records how GitHub Copilot was applied across the CampusConnect lifecycle:

## 1. Generated Unit Tests (`tests/CampusConnect.Tests/`)
- Used Copilot inline completions and test generation prompts to scaffold parameterized `[Theory]` cases for:
  - `AcademicGrading_ComputeGrade_MapsExpectedScale` (10-point GPA scale `O`, `A+`, `A`, `F`)
  - `RollNumberRouteConstraint_MatchesExpectedPattern` (`CS2024001`, `EC202610`, invalid formats)
  - `SaveMarksAndPublishAsync_RaisesResultPublishedDomainAndIntegrationEvents` (Moq verification of `IIntegrationEventPublisher` and C# `ResultPublished` event).

## 2. Refactoring (SOLID & Shared Abstractions)
- Refactored duplicate JWT Bearer setup, Security Headers middleware, Azure Key Vault (`DefaultAzureCredential`), and Azure App Configuration (`OnlineFeePayment` feature flag) out of individual services into `CampusConnect.Shared`.
- Extracted `AcademicGrading` pure helper so both `StudentService`, `ExamService`, and Razor views share one canonical grade-point calculation.

## 3. Copilot Chat Debugging
- **SQL Server Multiple Cascade Paths Fix**: Diagnosed EF Core SQL Server migration error when `Department -> Student -> Enrolment` and `Department -> Course -> Enrolment` both used `Cascade`. Updated `CampusConnectDbContext.OnModelCreating` to use `DeleteBehavior.Restrict` on secondary foreign keys.
- **Route Conflict (`ASP0023`) Resolution**: Resolved ambiguous route warning on `AdmissionsController.Apply` and `AttendanceController.ShortageReport` by consolidating case-insensitive attribute routes.
- **Custom Unobtrusive Client Validation**: Added `MinimumAgeAttribute : IClientModelValidator` paired with `jQuery.validator.unobtrusive.adapters.addSingleVal("minimumage", "years")` in `_ValidationScriptsPartial.cshtml`.

## 4. Documentation & Knowledge Grounding
- Authored `docs/StudentHandbook.md`, `docs/ExamAndAttendancePolicy.md`, `docs/AdmissionsFAQ.md`, and `README.md` architecture diagrams to ground the M4 RAG advisor.
