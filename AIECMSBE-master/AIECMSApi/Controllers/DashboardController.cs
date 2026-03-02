using AIECMSApi.Models;
using AIECMSApi.Models.Enums;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AIECMSApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<Course> _courseRepository;
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<TeacherAttendance> _teacherAttendanceRepository;
        private readonly IRepository<TeacherAbsenceRequest> _teacherAbsenceRequestRepository;
        private readonly IRepository<StudentAttendance> _studentAttendanceRepository;
        private readonly IRepository<Enrollment> _enrollmentRepository;
        private readonly IRepository<Subject> _subjectRepository;
        private readonly IRepository<Room> _roomRepository;
        private readonly IRepository<Notification> _notificationRepository;

        public DashboardController(
            IRepository<User> userRepository,
            IRepository<Course> courseRepository,
            IRepository<Schedule> scheduleRepository,
            IRepository<TeacherAttendance> teacherAttendanceRepository,
            IRepository<TeacherAbsenceRequest> teacherAbsenceRequestRepository,
            IRepository<StudentAttendance> studentAttendanceRepository,
            IRepository<Enrollment> enrollmentRepository,
            IRepository<Subject> subjectRepository,
            IRepository<Room> roomRepository,
            IRepository<Notification> notificationRepository)
        {
            _userRepository = userRepository;
            _courseRepository = courseRepository;
            _scheduleRepository = scheduleRepository;
            _teacherAttendanceRepository = teacherAttendanceRepository;
            _teacherAbsenceRequestRepository = teacherAbsenceRequestRepository;
            _studentAttendanceRepository = studentAttendanceRepository;
            _enrollmentRepository = enrollmentRepository;
            _subjectRepository = subjectRepository;
            _roomRepository = roomRepository;
            _notificationRepository = notificationRepository;
        }

        [HttpGet("admin-stats")]
        [Authorize(Roles = nameof(RoleIds.Admin))]
        public async Task<IActionResult> GetAdminStats()
        {
            try
            {
                var totalUsers = await _userRepository.Query().Where(u => !u.LockoutEnabled).CountAsync();
                var totalTeachers = await _userRepository.Query()
                    .Where(u => !u.LockoutEnabled && u.UserRoles.Any(ur => ur.RoleId == RoleIds.Teacher))
                    .CountAsync();
                var totalStudents = await _userRepository.Query()
                    .Where(u => !u.LockoutEnabled && u.UserRoles.Any(ur => ur.RoleId == RoleIds.Student))
                    .CountAsync();
                var totalAcademicManagers = await _userRepository.Query()
                    .Where(u => !u.LockoutEnabled && u.UserRoles.Any(ur => ur.RoleId == RoleIds.Academic))
                    .CountAsync();
                var totalCourses = await _courseRepository.Query().Where(c => !c.IsDeleted).CountAsync();
                var activeCourses = await _courseRepository.Query()
                    .Where(c => !c.IsDeleted && c.IsActive)
                    .CountAsync();
                var totalRooms = await _roomRepository.Query().Where(r => !r.IsDeleted).CountAsync();

                return Ok(new
                {
                    totalUsers = totalUsers,
                    totalTeachers = totalTeachers,
                    totalStudents = totalStudents,
                    totalAcademicManagers = totalAcademicManagers,
                    totalCourses = totalCourses,
                    activeCourses = activeCourses,
                    totalRooms = totalRooms
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("academic-stats")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> GetAcademicStats()
        {
            try
            {
                var today = DateTime.Today;
                var thisWeek = today.AddDays(-(int)today.DayOfWeek);
                var thisMonth = new DateTime(today.Year, today.Month, 1);

                // Pending attendance reports
                var pendingAttendanceReports = await _teacherAttendanceRepository.Query()
                    .Where(ta => ta.ReportStatus == "Pending")
                    .CountAsync();

                // Pending absence requests
                var pendingAbsenceRequests = await _teacherAbsenceRequestRepository.Query()
                    .Where(tar => tar.Status == "Pending")
                    .CountAsync();

                // Active courses
                var activeCourses = await _courseRepository.Query()
                    .Where(c => !c.IsDeleted && c.IsActive && c.Status == CourseStatus.Started)
                    .CountAsync();

                // Today's schedules
                var todaySchedules = await _scheduleRepository.Query()
                    .Where(s => s.ClassDate.Date == today && s.IsActive && !s.IsDeleted)
                    .CountAsync();

                // Teachers without attendance today
                var teachersWithoutAttendance = await _scheduleRepository.Query()
                    .Where(s => s.ClassDate.Date == today && s.IsActive && !s.IsDeleted)
                    .Where(s => !_teacherAttendanceRepository.Query()
                        .Any(ta => ta.ScheduleId == s.Id && ta.IsPresent))
                    .Select(s => s.TeacherId)
                    .Distinct()
                    .CountAsync();

                // Total teachers
                var totalTeachers = await _userRepository.Query()
                    .Where(u => !u.LockoutEnabled && u.UserRoles.Any(ur => ur.RoleId == RoleIds.Teacher))
                    .CountAsync();

                // Total students
                var totalStudents = await _userRepository.Query()
                    .Where(u => !u.LockoutEnabled && u.UserRoles.Any(ur => ur.RoleId == RoleIds.Student))
                    .CountAsync();

                // This week's attendance rate
                var thisWeekAttendance = await _teacherAttendanceRepository.Query()
                    .Where(ta => ta.CreatedAt >= thisWeek)
                    .CountAsync();

                var thisWeekSchedules = await _scheduleRepository.Query()
                    .Where(s => s.ClassDate >= thisWeek && s.IsActive && !s.IsDeleted)
                    .CountAsync();

                return Ok(new
                {
                    pendingAttendanceReports = pendingAttendanceReports,
                    pendingAbsenceRequests = pendingAbsenceRequests,
                    activeCourses = activeCourses,
                    todaySchedules = todaySchedules,
                    teachersWithoutAttendance = teachersWithoutAttendance,
                    totalTeachers = totalTeachers,
                    totalStudents = totalStudents,
                    thisWeekAttendanceRate = thisWeekSchedules > 0 ? 
                        Math.Round((double)thisWeekAttendance / thisWeekSchedules * 100, 1) : 0
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("teacher-stats")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        public async Task<IActionResult> GetTeacherStats()
        {
            try
            {
                var teacherIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!long.TryParse(teacherIdClaim, out var teacherId))
                    return Unauthorized();

                var today = DateTime.Today;
                var thisWeek = today.AddDays(-(int)today.DayOfWeek);
                var thisMonth = new DateTime(today.Year, today.Month, 1);

                // Today's schedules
                var todaySchedules = await _scheduleRepository.Query()
                    .Where(s => s.TeacherId == teacherId && s.ClassDate.Date == today && s.IsActive && !s.IsDeleted)
                    .CountAsync();

                // This week's schedules
                var thisWeekSchedules = await _scheduleRepository.Query()
                    .Where(s => s.TeacherId == teacherId && s.ClassDate >= thisWeek && s.IsActive && !s.IsDeleted)
                    .CountAsync();

                // Active courses teaching
                var activeCourses = await _courseRepository.Query()
                    .Where(c => c.MainTeacherId == teacherId && !c.IsDeleted && c.IsActive && c.Status == CourseStatus.Started)
                    .CountAsync();

                // Pending absence requests
                var pendingAbsenceRequests = await _teacherAbsenceRequestRepository.Query()
                    .Where(tar => tar.TeacherId == teacherId && tar.Status == "Pending")
                    .CountAsync();

                // This month's attendance rate
                var thisMonthSchedules = await _scheduleRepository.Query()
                    .Where(s => s.TeacherId == teacherId && s.ClassDate >= thisMonth && s.IsActive && !s.IsDeleted)
                    .CountAsync();

                var thisMonthAttendance = await _teacherAttendanceRepository.Query()
                    .Where(ta => ta.TeacherId == teacherId && ta.CreatedAt >= thisMonth && ta.IsPresent)
                    .CountAsync();

                // Students in courses
                var totalStudentsInCourses = await _enrollmentRepository.Query()
                    .Where(e => e.Course.MainTeacherId == teacherId && e.IsActive)
                    .CountAsync();

                // Unread notifications
                var unreadNotifications = await _notificationRepository.Query()
                    .Where(n => n.UserId == teacherId && !n.IsRead)
                    .CountAsync();

                return Ok(new
                {
                    todaySchedules = todaySchedules,
                    thisWeekSchedules = thisWeekSchedules,
                    activeCourses = activeCourses,
                    pendingAbsenceRequests = pendingAbsenceRequests,
                    thisMonthAttendanceRate = thisMonthSchedules > 0 ? 
                        Math.Round((double)thisMonthAttendance / thisMonthSchedules * 100, 1) : 0,
                    totalStudentsInCourses = totalStudentsInCourses,
                    unreadNotifications = unreadNotifications
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("student-stats")]
        [Authorize(Roles = nameof(RoleIds.Student))]
        public async Task<IActionResult> GetStudentStats()
        {
            try
            {
                var studentIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!long.TryParse(studentIdClaim, out var studentId))
                    return Unauthorized();

                var today = DateTime.Today;
                var thisWeek = today.AddDays(-(int)today.DayOfWeek);
                var thisMonth = new DateTime(today.Year, today.Month, 1);

                // Enrolled courses
                var enrolledCourses = await _enrollmentRepository.Query()
                    .Where(e => e.StudentId == studentId && e.IsActive)
                    .CountAsync();

                // Today's schedules
                var todaySchedules = await _scheduleRepository.Query()
                    .Where(s => s.ClassDate.Date == today && s.IsActive && !s.IsDeleted &&
                           _enrollmentRepository.Query().Any(e => e.StudentId == studentId && e.CourseId == s.CourseId && e.IsActive))
                    .CountAsync();

                // This week's schedules
                var thisWeekSchedules = await _scheduleRepository.Query()
                    .Where(s => s.ClassDate >= thisWeek && s.IsActive && !s.IsDeleted &&
                           _enrollmentRepository.Query().Any(e => e.StudentId == studentId && e.CourseId == s.CourseId && e.IsActive))
                    .CountAsync();

                // This month's attendance rate
                var thisMonthAttendedClasses = await _studentAttendanceRepository.Query()
                    .Where(sa => sa.StudentId == studentId && sa.IsPresent && sa.AttendanceTime >= thisMonth)
                    .CountAsync();

                var thisMonthTotalClasses = await _scheduleRepository.Query()
                    .Where(s => s.ClassDate >= thisMonth && s.ClassDate <= DateTime.Now && s.IsActive && !s.IsDeleted &&
                           _enrollmentRepository.Query().Any(e => e.StudentId == studentId && e.CourseId == s.CourseId && e.IsActive))
                    .CountAsync();

                // Additional attendance statistics
                var totalClassesAttended = await _studentAttendanceRepository.Query()
                    .Where(sa => sa.StudentId == studentId && sa.IsPresent)
                    .CountAsync();

                var totalClassesMissed = await _studentAttendanceRepository.Query()
                    .Where(sa => sa.StudentId == studentId && !sa.IsPresent)
                    .CountAsync();

                var overallAttendanceRate = (totalClassesAttended + totalClassesMissed) > 0 ? 
                    Math.Round((double)totalClassesAttended / (totalClassesAttended + totalClassesMissed) * 100, 1) : 0;

                // This week's attendance
                var thisWeekAttended = await _studentAttendanceRepository.Query()
                    .Where(sa => sa.StudentId == studentId && sa.IsPresent && sa.AttendanceTime >= thisWeek)
                    .CountAsync();

                var thisWeekTotalClasses = await _scheduleRepository.Query()
                    .Where(s => s.ClassDate >= thisWeek && s.ClassDate <= DateTime.Now && s.IsActive && !s.IsDeleted &&
                           _enrollmentRepository.Query().Any(e => e.StudentId == studentId && e.CourseId == s.CourseId && e.IsActive))
                    .CountAsync();

                var thisWeekAttendanceRate = thisWeekTotalClasses > 0 ? 
                    Math.Round((double)thisWeekAttended / thisWeekTotalClasses * 100, 1) : 0;

                // Unread notifications
                var unreadNotifications = await _notificationRepository.Query()
                    .Where(n => n.UserId == studentId && !n.IsRead)
                    .CountAsync();

                return Ok(new
                {
                    enrolledCourses = enrolledCourses,
                    todaySchedules = todaySchedules,
                    thisWeekSchedules = thisWeekSchedules,
                    thisMonthAttendanceRate = thisMonthTotalClasses > 0 ? 
                        Math.Round((double)thisMonthAttendedClasses / thisMonthTotalClasses * 100, 1) : 0,
                    thisWeekAttendanceRate = thisWeekAttendanceRate,
                    overallAttendanceRate = overallAttendanceRate,
                    totalClassesAttended = totalClassesAttended,
                    totalClassesMissed = totalClassesMissed,
                    unreadNotifications = unreadNotifications
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("parent-stats")]
        [Authorize(Roles = nameof(RoleIds.Parent))]
        public async Task<IActionResult> GetParentStats()
        {
            try
            {
                var parentIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!long.TryParse(parentIdClaim, out var parentId))
                    return Unauthorized();

                var thisMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                var thisWeek = DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek);

                // Get children count based on Parent-Student relationship
                var childrenCount = await _userRepository.Query()
                    .OfType<Student>()
                    .Where(s => s.ParentId == parentId && !s.LockoutEnabled)
                    .CountAsync();

                // Get all children IDs for attendance statistics
                var childrenIds = await _userRepository.Query()
                    .OfType<Student>()
                    .Where(s => s.ParentId == parentId && !s.LockoutEnabled)
                    .Select(s => s.Id)
                    .ToListAsync();

                // Children's overall attendance statistics
                var totalClassesAttendedByChildren = await _studentAttendanceRepository.Query()
                    .Where(sa => childrenIds.Contains(sa.StudentId) && sa.IsPresent)
                    .CountAsync();

                var totalClassesMissedByChildren = await _studentAttendanceRepository.Query()
                    .Where(sa => childrenIds.Contains(sa.StudentId) && !sa.IsPresent)
                    .CountAsync();

                var childrenOverallAttendanceRate = (totalClassesAttendedByChildren + totalClassesMissedByChildren) > 0 ? 
                    Math.Round((double)totalClassesAttendedByChildren / (totalClassesAttendedByChildren + totalClassesMissedByChildren) * 100, 1) : 0;

                // This month's attendance for children
                var thisMonthAttendedByChildren = await _studentAttendanceRepository.Query()
                    .Where(sa => childrenIds.Contains(sa.StudentId) && sa.IsPresent && sa.AttendanceTime >= thisMonth)
                    .CountAsync();

                var thisMonthTotalClassesForChildren = await _scheduleRepository.Query()
                    .Where(s => s.ClassDate >= thisMonth && s.ClassDate <= DateTime.Now && s.IsActive && !s.IsDeleted &&
                           _enrollmentRepository.Query().Any(e => childrenIds.Contains(e.StudentId) && e.CourseId == s.CourseId && e.IsActive))
                    .CountAsync();

                var childrenThisMonthAttendanceRate = thisMonthTotalClassesForChildren > 0 ? 
                    Math.Round((double)thisMonthAttendedByChildren / thisMonthTotalClassesForChildren * 100, 1) : 0;

                // This week's attendance for children
                var thisWeekAttendedByChildren = await _studentAttendanceRepository.Query()
                    .Where(sa => childrenIds.Contains(sa.StudentId) && sa.IsPresent && sa.AttendanceTime >= thisWeek)
                    .CountAsync();

                var thisWeekTotalClassesForChildren = await _scheduleRepository.Query()
                    .Where(s => s.ClassDate >= thisWeek && s.ClassDate <= DateTime.Now && s.IsActive && !s.IsDeleted &&
                           _enrollmentRepository.Query().Any(e => childrenIds.Contains(e.StudentId) && e.CourseId == s.CourseId && e.IsActive))
                    .CountAsync();

                var childrenThisWeekAttendanceRate = thisWeekTotalClassesForChildren > 0 ? 
                    Math.Round((double)thisWeekAttendedByChildren / thisWeekTotalClassesForChildren * 100, 1) : 0;
                
                var unreadNotifications = await _notificationRepository.Query()
                    .Where(n => n.UserId == parentId && !n.IsRead)
                    .CountAsync();

                return Ok(new
                {
                    children = childrenCount,
                    childrenOverallAttendanceRate = childrenOverallAttendanceRate,
                    childrenThisMonthAttendanceRate = childrenThisMonthAttendanceRate,
                    childrenThisWeekAttendanceRate = childrenThisWeekAttendanceRate,
                    totalClassesAttendedByChildren = totalClassesAttendedByChildren,
                    totalClassesMissedByChildren = totalClassesMissedByChildren,
                    unreadNotifications = unreadNotifications
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }
    }
}
