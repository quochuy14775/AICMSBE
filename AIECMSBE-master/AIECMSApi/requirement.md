2. Introduction
AIECMS (AI-Powered English Center Management System) is an education management system that we are developing to support English centers in effectively managing academic operations. The goal of this system is to provide a centralized platform for managing teachers, students, courses, course schedules, curriculums, and subjects while ensuring seamless collaboration between stakeholders.
In addition, our system integrates AI‑powered teacher and student attendance tracking through a secure QR code scanning system in the Academic room, combined with facial recognition verification, to monitor presence and punctuality accurately, enable proactive substitute management, and reduce operational disruptions.
Besides, AIECMS is designed with four distinct roles: Admin, Academic Manager, Teacher, and Student. Each role has specific functionalities, such as managing permissions and accounts for Admin; overseeing academic operations and attendance data for Academic Managers; checking in/out and managing personal schedules for Teachers; and accessing schedules, viewing course status, and receiving real‑time attendance confirmations for Students.
This comprehensive system empowers English centers to streamline their academic management processes, ensure reliable class delivery, and maintain high‑quality educational services for all participants.
3. Product Background
The increasing demand for English learning in Vietnam has led to rapid growth in the number of English centers, including Bac Au English Center, which serves over 1,200 students and employs more than 50 teachers across 80 classes each semester. However, managing attendance and ensuring consistent class delivery at such a scale poses significant operational challenges.
At Bac Au English Center, teacher attendance tracking was previously conducted manually, which resulted in frequent unplanned class cancellations due to teacher no‑shows. Similarly, student attendance was recorded on paper, making it difficult to provide timely updates to parents or analyze engagement trends. Academic managers spent an average of 15 hours per week managing teacher schedules, coordinating substitute teachers, entering student attendance, and handling parent complaints about cancelled classes. These inefficiencies not only affected operational performance but also led to revenue loss and reduced service quality delivered to students and parents.
Moreover, as the center expanded, the lack of predictive insights made it impossible to proactively manage teacher absences, leading to emergency situations where 15–30 students would arrive to find their class cancelled without prior notice. Parents placed over 200 complaint calls monthly regarding sudden schedule changes and lack of communication.
To address these challenges, the development team introduced AIECMS with AI‑powered attendance management, featuring a centralized QR code check‑in system in the Academic room combined with facial recognition verification. This comprehensive system is tailored to streamline Bac Au English Center's operations by ensuring teachers and students physically report for attendance confirmation. With intelligent absence prediction and automated substitute teacher coordination, AIECMS reduces unplanned class cancellations by 80 % and saves over 10 hours of administrative work weekly for Academic Managers.
In addition to attendance tracking, AIECMS provides predictive analytics for teacher reliability, automated parent communication for schedule changes or student absences, and centralized substitute teacher management, ensuring that Bac Au English Center operates more efficiently while delivering consistent learning experiences for students.
4. Business Opportunity
Vietnam's fast‑growing English‑learning market faces critical operational challenges as attendance management complexity outpaces digital capabilities. More than 3,000 facilities in HCM City and Hanoi—and an expanding network in mid‑sized hubs such as Quy Nhon—still rely on manual attendance sheets, emergency phone calls for substitute coordination, and reactive crisis management when teachers fail to show up.
The cost of teacher no‑shows is substantial: each unplanned absence affects 15–30 students, generates 5–10 parent complaint calls, requires 2–3 hours of emergency coordination, and often results in class cancellations costing $50–100 in lost revenue per session. Inaccurate student attendance records further complicate tuition billing and parent communication. With teacher turnover rates of 25–30 % annually in the English education sector, centers face constant staffing uncertainties that manual systems cannot adequately address.
Government policy is amplifying the need for reliable educational service delivery. The Ministry of Education & Training 2024 Digital Transformation Guidelines emphasize consistent class delivery and accurate documentation of both teacher and student attendance, while labor regulations require precise work‑hour tracking for payroll compliance. The wider EdTech sector is rapidly adopting AI‑enabled workforce management solutions, with about 60 % of Vietnamese EdTech products now integrating artificial intelligence for operational optimization.
Bac Au English Center—our pilot customer with 50+ teachers and 80 classes per semester—illustrates the scale of operational pain: Academic Managers spend roughly three workdays each week managing attendance issues, coordinating emergency substitutes, and handling parent complaints; the center experiences 40–50 unplanned class cancellations monthly, resulting in approximately $3,000 in direct revenue loss and significant reputation damage.
This gap between rising operational complexity and limited digital attendance management tools creates a clear opportunity for a platform that can predict teacher absences, automate substitute coordination, provide reliable student attendance data, and ensure consistent class delivery—without forcing centers into inflexible workflows. AIECMS positions itself to fill that gap, enabling centers like Bac Au—and thousands of others facing similar constraints—to maintain service reliability, improve accountability, and deliver consistent educational experiences while scaling sustainably across multiple branches.
5. Software Product Vision
AIECMS is initially developed to optimize attendance management at Bac Au English Center, focusing on predictive absence monitoring, automated substitute coordination, reliable class delivery assurance, and real‑time student attendance visibility.
In the future, our vision is to scale AIECMS into a comprehensive education workforce management platform that serves not only academic departments but also extends to other key operational areas within English centers, including:
- Human Resources Department: Integrating teacher performance analytics, contract management, professional development tracking, and comprehensive workforce planning tools to optimize staffing decisions.
- Operations Management: Managing multi‑location teacher assignments, cross‑branch substitute coordination, and real‑time operational dashboards for center‑wide staff monitoring.
- Quality Assurance: Tracking service delivery consistency, attendance reliability metrics, parent satisfaction correlation, and automated compliance reporting.
- Branch‑wide Workforce Management: Supporting multiple branches across a province or nationwide, with synchronized teacher and student databases, cross‑location substitute availability, and unified performance analytics.
- Advanced Analytics Platform: Implementing machine‑learning models for teacher retention prediction, optimal scheduling algorithms, student engagement analysis, and workforce optimization recommendations.
Our long‑term vision is to transform AIECMS into a modular, AI‑powered workforce and learner intelligence platform capable of managing the entire educational staffing and student‑engagement ecosystem—linking attendance prediction, performance analytics, substitute optimization, compliance monitoring, and strategic workforce planning—under a unified and scalable system. This will enable English centers across Vietnam to transition from reactive management to proactive, data‑driven operations, ensuring consistent service delivery and sustainable growth.
6. Project Scope & Limitations
6.1. Major Features
FE-1: Web Application for Admin role:
FE-1.1 Manage all user accounts in the system.

FE-2: Web Application for Academic Manager role:
FE-2.1 Manage teacher information.
FE-2.2 Monitor real-time teacher attendance dashboard.
FE-2.3 Approve/reject teacher absence requests with available teachers.
FE-2.4 Manage course schedules and teacher assignments.
FE-2.5 Generate teacher attendance and performance reports.
FE-2.6 Manage curriculum and subject assignments.
FE-2.7 View student information and course details.
FE-2.8 Register facial images for students to enable attendance tracking.
FE-2.9 View and generate student attendance reports.

FE-3: Web Application for Teacher role:
FE-3.1 Perform AI-powered check-in by scanning QR code in the Academic room and capturing facial image for verification.
FE-3.2 View teaching schedule and attendance history.
FE-3.3 Submit absence requests.
FE-3.4 Update personal profile and facial recognition data.
FE-3.5 View assigned curriculum and subject materials.
FE-3.6 View notifications.
FE-3.7 Take student attendance by capturing class images for facial recognition processing.

FE-4: Web Application for Student role:
FE-4.1 View course schedule and teacher assignments.
FE-4.2 View notifications.
FE-4.3 View curriculum and subject information.
FE-4.4 View personal attendance records.

FE-5: AI-Powered Teacher Attendance System:
FE-5.1 Dynamic QR code generation and display system in Academic room (refreshes every 5 minutes).
FE-5.2 Real-time attendance monitoring.

FE-6: Automated Notification System:
FE-6.1 Notifications to teacher about their absence request status.
FE-6.2 Notifications to substitute teacher about schedule changes.
FE-6.3 Notification to student about schedule changes.
FE-6.4 Notification to student when absent a schedule.
6.2. Limitations & Exclusions
EX-1: The AIECMS does not deploy student attendance modules, parent portal, or student assessment scoring systems.
LI-1: Only Admin users can manage Academic Manager accounts and system-wide attendance policies.
LI-2: Teachers must complete facial registration before accessing attendance features.
LI-3: Teacher check-in requires scanning the dynamic QR code displayed in the Academic room and completing facial recognition verification.
LI-4: QR codes are location-specific and refresh every 30 minutes to ensure teachers physically visit the Academic room for check-in.
LI-4: Absence predictions are advisory only; final substitute assignments require Academic Manager approval.
LI-5: Only Academic Managers have authority to modify teacher attendance records or override AI recommendations.
LI-6: Substitute teacher suggestions are based on availability and subject qualifications; actual assignments require manual confirmation.
LI-7: Real-time alerts are limited to within-system notifications; SMS/email integration requires additional configuration.
LI-8: Teacher performance analytics are visible only to Academic Managers and Admin roles; individual teachers can only view their own attendance history.
LI-9: AI predictions require minimum 30 days of historical data per teacher for accurate risk assessment.
LI-10: Emergency substitute assignments outside the registered substitute pool require manual Academic Manager intervention.
