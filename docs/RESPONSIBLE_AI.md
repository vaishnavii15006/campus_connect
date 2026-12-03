# Responsible AI Note – CampusConnect Academic Advisor Agent

## 1. Data Visibility Boundaries (Least Privilege)
The CampusConnect Foundry Agent & MCP Server (`src/M4.AgenticAI/mcp_server.py`) operate with **strict read-only least-privilege access**:
- **Permitted Data**:
  - Student academic identifiers (`RollNumber`, `FullName`, `DepartmentCode`, `CurrentSemester`)
  - Course attendance counts and percentages (`get_student_attendance`)
  - Exam eligibility status, GPA summary, and boolean `FeeCleared` status (`check_exam_eligibility`)
  - Published grades (`get_student_results_and_gpa`)
  - Public college policy documents (`docs/StudentHandbook.md`, `docs/ExamAndAttendancePolicy.md`, `docs/AdmissionsFAQ.md`)
- **Restricted / Never Exposed to Agent**:
  - Personal phone numbers, home addresses, dates of birth, scholarship financial amounts, payment gateway card/bank details, JWT signing keys, or database connection strings.
  - Other students' records (queries are scoped strictly to the requested `roll_number`).

## 2. Actions Requiring Explicit Human Confirmation
The agent **cannot** autonomously mutate academic or financial state. The following actions require explicit human confirmation in the UI or via Faculty/Admin role workflow:
1. **Submitting Medical Condonation Requests** (when attendance is 65%–74.99%) — requires student confirmation and Department Head/Dean review.
2. **Initiating Online Fee Payments** (when `OnlineFeePayment` feature flag is active) — requires explicit student payment confirmation.
3. **Publishing or Modifying Exam Marks / Attendance Records** — restricted to authenticated Faculty/Admin users.

## 3. Grounding, Transparency & Prompt Injection Mitigations
- Every policy explanation is grounded in `StudentHandbook.md` and cited inline.
- Numeric metrics (attendance %, GPA) come strictly from validated REST endpoints (`CampusConnect.Web` / `StudentService` / `ExamService`) rather than model memory.
- Roll numbers are validated with regex `^[A-Z]{2,4}\d{4,}$` before invoking downstream REST APIs.
