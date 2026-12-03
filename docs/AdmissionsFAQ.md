# CampusConnect Admissions & Student Portal FAQ

## How are Roll Numbers formatted?
Roll numbers follow the pattern `^[A-Z]{2,4}\d{4,}$` (for example, `CS2024001`, `EC2024002`, `ME2024003`), combining the 2-to-4-letter Department Code with the admission year and sequence number.

## What are the minimum admission requirements?
- Applicants must be at least **16 years old** on the date of admission (enforced by `[MinimumAge(16)]`).
- Applicants requesting a merit scholarship (`ScholarshipPercentage > 0`) must score at least **75%** on the College Entrance Exam (enforced via `IValidatableObject`).
- Email addresses and Roll Numbers must be unique across the college (validated asynchronously via `[Remote]` validation).

## How do I check my attendance and exam eligibility?
1. Visit **Attendance -> Shortage Report** in the CampusConnect web portal, or
2. Ask the **AI Academic Advisor** *"What is my attendance and am I eligible for exams?"* along with your Roll Number.
