# CampusConnect – College Management System

CampusConnect is a college management platform built with ASP.NET Core MVC, .NET Web API microservices, SQL Server, Redis, Azure cloud services, and a Python RAG + MCP advisor agent. It covers student admissions, course enrolment, daily attendance tracking, exam results & GPA calculation, online fee payments, and student handbook Q&A.

## Architecture

```mermaid
flowchart LR
    User["Admin / Faculty / Student Browser"] --> Web["CampusConnect.Web (MVC Portal)"]
    User --> APIM["Azure APIM / Ocelot Gateway"]
    APIM --> StudentSvc["StudentService (StudentDb)"]
    APIM --> CourseSvc["CourseService (CourseDb)"]
    APIM --> ExamSvc["ExamService (ExamDb)"]
    CourseSvc <--> Redis["Redis Cache (Timetables)"]
    ExamSvc -->|ResultPublishedEvent| SB["Azure Service Bus"]
    SB --> StudentSvc
    SB --> Func["Azure Functions (ServiceBus, Timer, Durable, EventGrid)"]
    Web --> KV["Azure Key Vault (Managed Identity)"]
    Web --> AppCfg["Azure App Configuration (OnlineFeePayment Flag)"]
    Foundry["Foundry Advisor Agent"] --> MCP["MCP Server (Python)"]
    MCP --> Web
    MCP --> APIM
    MCP --> Docs["Student Handbook RAG"]
```

## Solution Structure

- **`src/CampusConnect.Web`** — ASP.NET Core MVC web application using EF Core Code First + SQL Server migrations, repository & service layers, Data Annotations + `IValidatableObject` + `[MinimumAge]` + `[Remote]` validation, custom `RollNumberRouteConstraint`, Session/Cookie role switching (`Admin`, `Faculty`, `Student`), Ajax search/filtering, CSV import/export, and T-SQL programmability (`fn_CalculateStudentGPA`, `vw_AttendanceShortageReport`, `sp_GetStudentTranscript`, `tr_Results_UpdateAuditAndGrade`).
- **`src/Services/CampusConnect.StudentService`** — Student directory, attendance summaries, and Service Bus notification consumer.
- **`src/Services/CampusConnect.CourseService`** — Courses, enrolments, and Redis-cached timetables (`/api/timetables`).
- **`src/Services/CampusConnect.ExamService`** — Exams, marks, GPA/grades, and `ResultPublishedEvent` publisher.
- **`src/CampusConnect.ApiGateway`** — Ocelot API Gateway with JWT role auth (`/api/auth/token`) and security headers.
- **`src/CampusConnect.Functions`** — Isolated Azure Functions (Service Bus notification handler + Event Grid, daily shortage timer job, and Durable admission onboarding orchestrator).
- **`src/M4.AgenticAI`** — TF-IDF RAG engine over `docs/`, JSON-RPC MCP server wrapping CampusConnect REST APIs, and Microsoft Foundry advisor agent (`foundry_agent.py`).
- **`infra/` & `.github/workflows/`** — Bicep templates, Azure APIM policy, Postman collection (`postman/`), and GitHub Actions CI/CD pipeline (`build -> test -> Docker/ACR -> Dev -> Prod`).

## Running Locally

### Option 1: Docker Compose (Recommended)
Starts SQL Server 2022, Redis, all 3 microservices, Ocelot Gateway, and the MVC Web Portal:

```powershell
docker compose up --build
```

- Web Portal: `http://localhost:5200`
- Ocelot Gateway Swagger: `http://localhost:5000/swagger`
- StudentService Swagger: `http://localhost:5101/swagger`
- CourseService Swagger: `http://localhost:5102/swagger`
- ExamService Swagger: `http://localhost:5103/swagger`

### Option 2: Local .NET + SQL Server
```powershell
dotnet ef database update --project src/CampusConnect.Web/CampusConnect.Web.csproj
dotnet run --project src/CampusConnect.Web/CampusConnect.Web.csproj
```

### Running Tests
```powershell
dotnet test tests/CampusConnect.Tests/CampusConnect.Tests.csproj
python -m unittest discover -s src/M4.AgenticAI -p "test_*.py" -v
```

### Running the Advisor Agent
```powershell
python src/M4.AgenticAI/foundry_agent.py
```
