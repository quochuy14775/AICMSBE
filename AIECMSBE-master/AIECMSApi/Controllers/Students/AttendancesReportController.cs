using System.Security.Claims;
using AIECMSApi.DTOs.Responses.Students;
using AIECMSApi.Models;
using AIECMSApi.Models.Enums;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Controllers.Students
{
    [Route("api/[controller]")]
    [ApiController]
    public class AttendancesReportController : BaseController<StudentAttendance>
    {
        private readonly UserManager<User> _userManager;
        private readonly IRepository<StudentAttendance> _stRepository;
        private readonly IRepository<Student> _studentRepository;
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<Enrollment> _enrollmentRepository;

        public AttendancesReportController(
            UserManager<User> userManager,
            IRepository<StudentAttendance> stRepository,
            ICurrentUser currentUser,
            IRepository<Schedule> scheduleRepository,
            IRepository<Enrollment> enrollmentRepository, IRepository<Student> studentRepository) : base(stRepository, currentUser)
        {
            _userManager = userManager;
            _stRepository = stRepository;
            _scheduleRepository = scheduleRepository;
            _enrollmentRepository = enrollmentRepository;
            _studentRepository = studentRepository;
        }

        

        [HttpGet("student-attendance-report")]
        [Authorize(Roles = nameof(RoleIds.Student) + "," + nameof(RoleIds.Parent))]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetStudentAttendanceReport([FromQuery] long? courseId = null,
            [FromQuery] long? roomId = null, [FromQuery] long? studentId = null)
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var userId))
                    return Unauthorized(new { error = true, message = "Invalid user authentication" });

                var userRoles = User.Claims
                    .Where(c => c.Type == ClaimTypes.Role)
                    .Select(c => c.Value)
                    .ToList();

                long targetStudentId;
                if (userRoles.Contains(nameof(RoleIds.Parent)))
                {
                    if (!studentId.HasValue)
                        return BadRequest(new { error = true, message = "studentId is required for parent." });
                    targetStudentId = studentId.Value;
                }
                else if (userRoles.Contains(nameof(RoleIds.Student)))
                {
                    targetStudentId = userId;
                }
                else
                {
                    return Forbid("Access denied. Only Students and Parents can access attendance reports.");
                }

                // Get all enrollments for the student
                var enrollments = await _enrollmentRepository.Query()
                    .Where(e => e.StudentId == targetStudentId && e.IsActive)
                    .ToListAsync();
                var enrolledCourseIds = enrollments.Select(e => e.CourseId).Distinct().ToList();

                // Get all schedules for the student (by enrollment)
                var scheduleQuery = _scheduleRepository.Query()
                    .Include(s => s.Course)
                    .Include(s => s.Room)
                    .Where(s => s.IsActive && !s.IsDeleted && enrolledCourseIds.Contains(s.CourseId));
                if (courseId.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.CourseId == courseId.Value);
                if (roomId.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.RoomId == roomId.Value);
                var schedules = await scheduleQuery.ToListAsync();
                var scheduleIds = schedules.Select(s => s.Id).ToList();

                // Get all attendance records for the student for these schedules
                var attendances = await _baseRepository.Query()
                    .Where(a => a.StudentId == targetStudentId && scheduleIds.Contains(a.ScheduleId))
                    .ToListAsync();

                // Build schedule info with status and attendance
                var scheduleList = schedules.Select(s => {
                    var attendance = attendances.FirstOrDefault(a => a.ScheduleId == s.Id);
                    return new {
                        scheduleId = s.Id,
                        courseId = s.CourseId,
                        courseName = s.Course?.Name ?? string.Empty,
                        roomId = s.RoomId,
                        roomName = s.Room?.Name ?? string.Empty,
                        classDate = s.ClassDate,
                        startTime = s.StartTime,
                        endTime = s.EndTime,
                        status = s.Status,
                        attendance = attendance == null ? null : new {
                            attendanceId = attendance.Id,
                            isPresent = attendance.IsPresent
                        }
                    };
                }).ToList();

                // Group by status
                var notYet = scheduleList.Where(s => s.status == ScheduleStatus.NotYet).ToList();
                var inProgress = scheduleList.Where(s => s.status == ScheduleStatus.Started).ToList();
                var completed = scheduleList.Where(s => s.status == ScheduleStatus.Ended).ToList();

                return Ok(new {
                    notYet,
                    inProgress,
                    completed
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("student-attendance/filter-options")]
        [Authorize(Roles = nameof(RoleIds.Student) + "," + nameof(RoleIds.Parent))]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetStudentFilterOptions([FromQuery] long? studentId = null)
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var userId))
                    return Unauthorized(new { error = true, message = "Invalid user authentication" });

                var userRoles = User.Claims
                    .Where(c => c.Type == ClaimTypes.Role)
                    .Select(c => c.Value)
                    .ToList();

                IQueryable<StudentAttendance> attendanceQuery;
                long targetStudentId = userId;

                if (userRoles.Contains(nameof(RoleIds.Parent)))
                {
                    if (!studentId.HasValue)
                        return BadRequest(new { error = true, message = "studentId is required for parent." });
                    // TODO: Check parent-student link here if needed
                    targetStudentId = studentId.Value;
                }

                attendanceQuery = _baseRepository.Query()
                    .Include(sa => sa.Student)
                    .Include(sa => sa.Schedule)
                        .ThenInclude(s => s.Course)
                    .Include(sa => sa.Schedule)
                        .ThenInclude(s => s.Room)
                    .Where(sa => sa.StudentId == targetStudentId && !sa.Student.LockoutEnabled && sa.Schedule.IsActive && !sa.Schedule.IsDeleted);

                var courses = await attendanceQuery
                    .Select(sa => new { sa.Schedule.Course.Id, sa.Schedule.Course.Name })
                    .Where(c => c.Name != null)
                    .Distinct()
                    .OrderBy(c => c.Name)
                    .ToListAsync();

                var rooms = await attendanceQuery
                    .Select(sa => new { sa.Schedule.Room.Id, sa.Schedule.Room.Name })
                    .Where(r => r.Name != null)
                    .Distinct()
                    .OrderBy(r => r.Name)
                    .ToListAsync();

                return Ok(new
                {
                    Courses = courses.Select(c => new { Id = c.Id, Name = c.Name ?? string.Empty }).ToList(),
                    Rooms = rooms.Select(r => new { Id = r.Id, Name = r.Name ?? string.Empty }).ToList()
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("student-attendance/statistics")]
        [Authorize(Roles = nameof(RoleIds.Student) + "," + nameof(RoleIds.Parent))]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetStudentAttendanceStatistics([FromQuery] long? courseId = null, [FromQuery] long? roomId = null, [FromQuery] long? studentId = null)
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var userId))
                    return Unauthorized(new { error = true, message = "Invalid user authentication" });

                var userRoles = User.Claims
                    .Where(c => c.Type == ClaimTypes.Role)
                    .Select(c => c.Value)
                    .ToList();

                long targetStudentId = userId;
                if (userRoles.Contains(nameof(RoleIds.Parent)))
                {
                    if (!studentId.HasValue)
                        return BadRequest(new { error = true, message = "studentId is required for parent." });
                    targetStudentId = studentId.Value;
                }

                // Get student info
                var student = await _studentRepository.Query().FirstOrDefaultAsync(s => s.Id == targetStudentId);
                if (student == null)
                    return NotFound(new { error = true, message = "Student not found." });

                // Get all enrollments for the student
                var enrollments = await _enrollmentRepository.Query()
                    .Where(e => e.StudentId == targetStudentId && e.IsActive)
                    .ToListAsync();
                var enrolledCourseIds = enrollments.Select(e => e.CourseId).Distinct().ToList();

                // Get all schedules for the student (by enrollment)
                var scheduleQuery = _scheduleRepository.Query()
                    .Where(s => s.IsActive && !s.IsDeleted && enrolledCourseIds.Contains(s.CourseId));
                if (courseId.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.CourseId == courseId.Value);
                if (roomId.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.RoomId == roomId.Value);
                var schedules = await scheduleQuery.ToListAsync();
                var scheduleIds = schedules.Select(s => s.Id).ToList();

                // Get all attendance records for the student
                var attendanceQuery = _baseRepository.Query()
                    .Include(ta => ta.Schedule)
                    .Where(ta => ta.StudentId == targetStudentId && scheduleIds.Contains(ta.ScheduleId));
                var attendances = await attendanceQuery.ToListAsync();

                // Statistics
                var totalSchedules = schedules.Count;
                var totalClasses = attendances.Count;
                var attendedClasses = attendances.Count(a => a.IsPresent);
                var absentClasses = attendances.Count(a => !a.IsPresent);
                var attendanceRate = totalClasses > 0 ? Math.Round((double)attendedClasses / totalClasses * 100, 1) : 0;
                var absentRate = totalClasses > 0 ? Math.Round((double)absentClasses / totalClasses * 100, 1) : 0;

                // Status distribution
                var presentCount = attendances.Count(a => a.IsPresent);
                var absentCount = attendances.Count(a => !a.IsPresent);
                var notYetCount = schedules.Count(s => !attendances.Any(a => a.ScheduleId == s.Id));
                var statusDistribution = new[]
                {
                    new {
                        Status = "Present",
                        Count = presentCount,
                        Percentage = totalClasses > 0 ? Math.Round((double)presentCount / totalSchedules * 100, 1) : 0
                    },
                    new {
                        Status = "Absent",
                        Count = absentCount,
                        Percentage = totalClasses > 0 ? Math.Round((double)absentCount / totalSchedules * 100, 1) : 0
                    },
                    new {
                        Status = "NotYet",
                        Count = notYetCount,
                        Percentage = totalSchedules > 0 ? Math.Round((double)notYetCount / totalSchedules * 100, 1) : 0
                    }
                };

                // Monthly trend
                var monthlyTrend = attendances
                    .GroupBy(a => new { a.Schedule.ClassDate.Year, a.Schedule.ClassDate.Month })
                    .Select(g => new {
                        Year = g.Key.Year,
                        Month = g.Key.Month,
                        TotalClasses = g.Count(),
                        AttendedClasses = g.Count(a => a.IsPresent),
                        AttendanceRate = g.Count() > 0 ? Math.Round((double)g.Count(a => a.IsPresent) / g.Count() * 100, 1) : 0
                    })
                    .OrderBy(m => m.Year)
                    .ThenBy(m => m.Month)
                    .ToList();

                // Schedules not yet attended (no attendance record)
                var scheduleNotYet = schedules.Count(s => !attendances.Any(a => a.ScheduleId == s.Id));
                var scheduleAttend = schedules.Count(s => attendances.Any(a => a.ScheduleId == s.Id && a.IsPresent));

                // Course completion stats
                var courseStats = schedules
                    .GroupBy(s => s.CourseId)
                    .Select(g => new {
                        CourseId = g.Key,
                        ScheduleIds = g.Select(s => s.Id).ToList()
                    })
                    .ToList();
                int courseCompleted = 0, ongoingCourse = 0, courseNotYet = 0;
                foreach (var course in courseStats)
                {
                    var courseAttendance = attendances.Where(a => course.ScheduleIds.Contains(a.ScheduleId)).ToList();
                    if (courseAttendance.Count == 0)
                    {
                        courseNotYet++;
                    }
                    else if (courseAttendance.All(a => a.IsPresent) && courseAttendance.Count == course.ScheduleIds.Count)
                    {
                        courseCompleted++;
                    }
                    else
                    {
                        ongoingCourse++;
                    }
                }

                var studentInfo = new
                {
                    studentId = student.Id,
                    fullName = student.FullName ?? string.Empty,
                    userName = student.UserName ?? string.Empty,
                    email = student.Email ?? string.Empty,
                    phoneNumber = student.PhoneNumber ?? string.Empty
                };

                return Ok(new
                {
                    totalSchedules,
                    totalClasses,
                    attendedClasses,
                    absentClasses,
                    attendanceRate,
                    absentRate,
                    statusDistribution,
                    monthlyTrend,
                    scheduleNotYet,
                    scheduleAttend,
                    courseCompleted,
                    ongoingCourse,
                    courseNotYet,
                    student = studentInfo
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("students-attendance-summary")]
        [Authorize(Roles = nameof(RoleIds.Parent))]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetStudentsAttendanceSummary(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var parentId))
                    return Unauthorized(new { error = true, message = "Invalid user authentication" });

                var userRoles = User.Claims
                    .Where(c => c.Type == ClaimTypes.Role)
                    .Select(c => c.Value)
                    .ToList();

                if (!userRoles.Contains(nameof(RoleIds.Parent)))
                {
                    return Forbid("Access denied. Only Parents can access students attendance summary.");
                }

                // Get all students whose ParentId is this parent
                var students = await _studentRepository.Query()
                    .Where(s => s.ParentId == parentId && !s.LockoutEnabled)
                    .ToListAsync();
                var studentIds = students.Select(s => s.Id).ToList();

                // Build schedule query with date filters
                var scheduleQuery = _scheduleRepository.Query()
                    .Where(s => s.IsActive && !s.IsDeleted);
                if (startDate.HasValue)
                {
                    scheduleQuery = scheduleQuery.Where(s => s.ClassDate >= startDate.Value);
                }
                if (endDate.HasValue)
                {
                    scheduleQuery = scheduleQuery.Where(s => s.ClassDate <= endDate.Value);
                }
                var schedules = await scheduleQuery.ToListAsync();
                var scheduleIds = schedules.Select(s => s.Id).ToList();

                // Get all attendance records for the filtered schedules and students
                var attendanceRecords = await _baseRepository.Query()
                    .Include(sa => sa.Schedule)
                        .ThenInclude(s => s.Course)
                    .Include(sa => sa.Schedule)
                        .ThenInclude(s => s.Room)
                    .Where(sa => scheduleIds.Contains(sa.ScheduleId) && studentIds.Contains(sa.StudentId))
                    .ToListAsync();

                // Calculate overall statistics
                var totalStudents = students.Count;
                var totalSchedules = schedules.Count;
                var totalClasses = attendanceRecords.Count;
                var attendedClasses = attendanceRecords.Count(sa => sa.IsPresent);
                var absentClasses = attendanceRecords.Count(sa => !sa.IsPresent);

                var overallStatistics = new
                {
                    TotalStudents = totalStudents,
                    TotalSchedules = totalSchedules,
                    TotalClasses = totalClasses,
                    AttendedClasses = attendedClasses,
                    AbsentClasses = absentClasses,
                    AttendanceRate = totalClasses > 0 ? Math.Round((double)attendedClasses / totalClasses * 100, 1) : 0,
                    AbsentRate = totalClasses > 0 ? Math.Round((double)absentClasses / totalClasses * 100, 1) : 0
                };

                // Calculate individual student statistics
                var studentsSummary = new List<object>();
                foreach (var student in students)
                {
                    var studentAttendances = attendanceRecords.Where(sa => sa.StudentId == student.Id).ToList();
                    var studentTotalClasses = studentAttendances.Count;
                    var studentAttendedClasses = studentAttendances.Count(sa => sa.IsPresent);
                    var studentAbsentClasses = studentAttendances.Count(sa => !sa.IsPresent);
                    var studentAttendanceRate = studentTotalClasses > 0 ? Math.Round((double)studentAttendedClasses / studentTotalClasses * 100, 1) : 0;
                    var studentAbsentRate = studentTotalClasses > 0 ? Math.Round((double)studentAbsentClasses / studentTotalClasses * 100, 1) : 0;
                    var status = "Good";
                    if (studentAttendanceRate < 50)
                        status = "Critical";
                    else if (studentAttendanceRate < 80)
                        status = "Warning";

                    // Calculate studentTotalSchedules based on enrollments
                    var studentTotalSchedules = schedules
                        .Join(_enrollmentRepository.Query().Where(e => e.StudentId == student.Id && e.IsActive),
                            s => s.CourseId, e => e.CourseId, (s, e) => s)
                        .Count();

                    studentsSummary.Add(new
                    {
                        StudentId = student.Id,
                        StudentName = student.FullName ?? "Unknown",
                        Email = student.Email ?? "Unknown",
                        TotalClasses = studentTotalClasses,
                        AttendedClasses = studentAttendedClasses,
                        AbsentClasses = studentAbsentClasses,
                        AttendanceRate = studentAttendanceRate,
                        AbsentRate = studentAbsentRate,
                        TotalSchedules = studentTotalSchedules
                    });
                }

                // Sort by absent rate (highest first)
                studentsSummary = studentsSummary
                    .OrderByDescending(ss => ((double)ss.GetType().GetProperty("AbsentRate")!.GetValue(ss)!))
                    .ToList();

                // Apply pagination
                var totalStudentsCount = studentsSummary.Count;
                var totalPages = (int)Math.Ceiling((double)totalStudentsCount / pageSize);
                var paginatedStudents = studentsSummary
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                var paginationMetadata = new
                {
                    CurrentPage = page,
                    PageSize = pageSize,
                    TotalItems = totalStudentsCount,
                    TotalPages = totalPages,
                    HasNextPage = page < totalPages,
                    HasPreviousPage = page > 1
                };

                var response = new
                {
                    OverallStatistics = overallStatistics,
                    StudentsSummary = paginatedStudents,
                    Pagination = paginationMetadata
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }
    }
}
