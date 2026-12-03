# Examination and Attendance Policy Manual

## Exam Eligibility Rules
To sit for Mid-Term or End-Semester Examinations at CampusConnect College:
- **Rule 1 (Attendance >= 75%)**: The student must achieve >= 75% attendance across all enrolled courses.
- **Rule 2 (Condonation Window 65%–74.99%)**: If attendance is between 65% and 74.99%, the student is *Conditionally Eligible (Condonation Required)* pending Department Head and Dean approval.
- **Rule 3 (Fee Clearance)**: Outstanding tuition or exam fees block hall-ticket issuance until cleared.
- **Rule 4 (Active Enrolment)**: The student must hold an `Active` enrolment status in the course.

## Marks Entry & Result Publication Workflow
1. Faculty enter marks per course exam in the CampusConnect Marks Portal (`0` to `MaxMarks`).
2. When results are published, the database trigger `dbo.tr_Results_UpdateAuditAndGrade` records grade computation and audit logs, and `ExamService` emits a `ResultPublishedEvent` via Azure Service Bus.
3. Students receive automatic notifications and updated GPA calculations.
