# CampusConnect Student Handbook (Academic Year 2026-2027)

## 1. Attendance Policy and Examination Eligibility
1. **Minimum Attendance Threshold**: Every student must maintain a minimum of **75% attendance** in each enrolled course to be eligible to appear in the end-semester examinations.
2. **Overall vs. Per-Course Requirement**: Both overall attendance and individual course attendance are tracked daily by Faculty. Falling below 75% in any single course triggers an **Attendance Shortage Alert** for that course.
3. **Medical Condonation (65% – 74%)**: Students whose attendance is between **65% and 74.99%** due to documented medical emergencies or college-approved extracurricular representation may apply for **Dean Condonation** at least 7 days before exams begin. Supporting medical certificates must be verified by the Department Head.
4. **Debarred Status (< 65%)**: Students with attendance strictly below **65%** are **not eligible** for condonation and will be marked *Detained / Not Eligible* for the respective course exam.
5. **Fee Clearance Requirement**: All tuition and semester examination fees must be cleared (`FeeCleared = true`) before hall tickets are generated. Online fee payment is available through the CampusConnect Fee Portal when enabled.

## 2. Course Enrolment & Credit System
1. Students enrol in core and elective courses offered by their Department each semester via CampusConnect (many-to-many Student-Course enrolment).
2. Maximum course load is **6 courses (24 credits)** per semester; minimum load for full-time status is **12 credits**.
3. Course drop/add requests must be submitted within the first 14 days of the semester.

## 3. Grading & GPA Calculation (10-Point Scale)
CampusConnect computes student GPA via the SQL function `dbo.fn_CalculateStudentGPA` using credit-weighted grade points:
- **O (Outstanding)**: 90–100% -> 10.0 Grade Points
- **A+ (Excellent)**: 80–89% -> 9.0 Grade Points
- **A (Very Good)**: 70–79% -> 8.0 Grade Points
- **B+ (Good)**: 60–69% -> 7.0 Grade Points
- **B (Above Average)**: 50–59% -> 6.0 Grade Points
- **C (Pass)**: 40–49% -> 5.0 Grade Points
- **F (Fail)**: Below 40% -> 0.0 Grade Points

A minimum GPA of **5.0** and passing marks (>= 40%) in all courses are required for semester promotion.

## 4. Academic Integrity & Conduct
1. Any form of examination malpractice results in immediate cancellation of the exam paper and referral to the Disciplinary Committee.
2. Students receive real-time notifications via the CampusConnect Notification Center when exam results are published.
