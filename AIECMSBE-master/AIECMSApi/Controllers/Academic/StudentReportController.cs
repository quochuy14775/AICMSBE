using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Controllers.Academic
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = $"{nameof(RoleIds.Academic)}, {nameof(RoleIds.Teacher)}")]
    public class StudentReportController : BaseController<Mark>
    {
        private readonly IRepository<StudentAttendance> _attendanceRepository;
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<Course> _courseRepository;
        private readonly IRepository<Enrollment> _enrollmentRepository;
        private readonly IRepository<User> _userRepository;

        public StudentReportController(
            IRepository<Mark> markRepository,
            ICurrentUser currentUser,
            IRepository<StudentAttendance> attendanceRepository,
            IRepository<Schedule> scheduleRepository,
            IRepository<Course> courseRepository,
            IRepository<Enrollment> enrollmentRepository,
            IRepository<User> userRepository)
            : base(markRepository, currentUser)
        {
            _attendanceRepository = attendanceRepository;
            _scheduleRepository = scheduleRepository;
            _courseRepository = courseRepository;
            _enrollmentRepository = enrollmentRepository;
            _userRepository = userRepository;
        }

        [HttpPost("student-attendance")]
        public async Task<IActionResult> GetStudentAttendanceReport([FromBody] StudentReportRequest dto)
        {
            var course = await _courseRepository.Query()
                .Include(c => c.Subject)
                .FirstOrDefaultAsync(c => c.Id == dto.CourseId && !c.IsDeleted);

            if (course == null)
                return NotFound(new { message = "Course not found" });

            var schedules = await _scheduleRepository.Query()
                .Include(s => s.Teacher)
                .Include(s => s.Room)
                .Include(s => s.SubTeacher)
                .Where(s => s.CourseId == dto.CourseId && !s.IsDeleted)
                .OrderBy(s => s.ClassDate)
                .ThenBy(s => s.StartTime)
                .ToListAsync();

            var scheduleIds = schedules.Select(s => s.Id).ToList();

            var attendances = await _attendanceRepository.Query()
                .Where(sa => sa.StudentId == dto.StudentId && scheduleIds.Contains(sa.ScheduleId))
                .ToListAsync();

            var student = await _userRepository.Query()
                .FirstOrDefaultAsync(u => u.Id == dto.StudentId);

            var now = DateTime.Now;
            int presentCount = 0;
            int absentCount = 0;
            int notCheckedCount = 0;

            var report = schedules.Select(s =>
            {
                var attendance = attendances.FirstOrDefault(a => a.ScheduleId == s.Id);
                bool? isPresent;

                if (attendance != null)
                {
                    isPresent = attendance.IsPresent;
                    if (attendance.IsPresent)
                        presentCount++;
                    else
                        absentCount++;
                }
                else
                {
                    bool isSchedulePast = s.ClassDate.Date.Add(s.EndTime) < now;
                    if (isSchedulePast)
                    {
                        isPresent = false;
                        absentCount++;
                    }
                    else
                    {
                        isPresent = null;
                        notCheckedCount++;
                    }
                }

                return new
                {
                    ScheduleId = s.Id,
                    s.ClassDate,
                    s.StartTime,
                    s.EndTime,
                    TeacherFullName = s.Teacher?.FullName,
                    Room = s.Room?.Name,
                    SubTeacherFullName = s.SubTeacher?.FullName,
                    IsPresent = isPresent
                };
            }).ToList();

            return Ok(new
            {
                CourseId = course.Id,
                CourseName = course.Name,
                SubjectName = course.Subject?.Name,
                StartDate = course.StartDate,
                EndDate = course.EndDate,
                StudentId = dto.StudentId,
                StudentName = student?.FullName,
                Details = report
            });
        }


        [HttpGet("course-attendance/{courseId}")]
        public async Task<IActionResult> GetCourseAttendanceReport(
     long courseId,
     [FromQuery] DateTime? startDate = null,
     [FromQuery] DateTime? endDate = null,
     [FromQuery] string? search = null,
     [FromQuery] int page = 1,
     [FromQuery] int pageSize = 20)
        {
            var course = await _courseRepository.Query()
                .Include(c => c.Subject).Include(c => c.MainTeacher)
                .FirstOrDefaultAsync(c => c.Id == courseId && !c.IsDeleted);

            if (course == null)
                return NotFound(new { message = "Course not found" });

            var enrollmentsQuery = _enrollmentRepository.Query()
                .Include(e => e.Student)
                .Where(e => e.CourseId == courseId && e.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var lowered = search.ToLower();
                enrollmentsQuery = enrollmentsQuery.Where(e =>
                    (e.Student.FullName != null && e.Student.FullName.ToLower().Contains(lowered)) ||
                    (e.Student.Email != null && e.Student.Email.ToLower().Contains(lowered))
                );
            }

            var enrollments = await enrollmentsQuery.ToListAsync();
            var studentIds = enrollments.Select(e => e.StudentId).ToList();

            var schedulesQuery = _scheduleRepository.Query()
                .Where(s => s.CourseId == courseId && !s.IsDeleted);

            if (startDate.HasValue)
                schedulesQuery = schedulesQuery.Where(s => s.ClassDate.Date >= startDate.Value.Date);

            if (endDate.HasValue)
                schedulesQuery = schedulesQuery.Where(s => s.ClassDate.Date <= endDate.Value.Date);

            var schedules = await schedulesQuery
                .OrderBy(s => s.ClassDate)
                .ThenBy(s => s.StartTime)
                .ToListAsync();

            var scheduleIds = schedules.Select(s => s.Id).ToList();

            var attendances = await _attendanceRepository.Query()
                .Where(a => studentIds.Contains(a.StudentId) && scheduleIds.Contains(a.ScheduleId))
                .ToListAsync();

            var now = DateTime.Now;

            var studentSummaries = enrollments.Select(enrollment =>
            {
                var student = enrollment.Student;
                int presentCount = 0;
                int absentCount = 0;
                int notCheckedCount = 0;

                foreach (var s in schedules)
                {
                    var attendance = attendances.FirstOrDefault(a => a.StudentId == student.Id && a.ScheduleId == s.Id);
                    if (attendance != null)
                    {
                        if (attendance.IsPresent)
                            presentCount++;
                        else
                            absentCount++;
                    }
                    else
                    {
                        var scheduleEndDateTime = s.ClassDate.Date.Add(s.EndTime);
                        bool isSchedulePast = scheduleEndDateTime < now;

                        if (isSchedulePast)
                        {
                            absentCount++;
                        }
                        else
                        {
                            notCheckedCount++;
                        }
                    }
                }

                return new
                {
                    StudentId = student.Id,
                    StudentName = student.FullName,
                    StudentEmail = student.Email,
                    PresentCount = presentCount,
                    AbsentCount = absentCount,
                    NotCheckedCount = notCheckedCount,
                    AttendanceRate = schedules.Count > 0 ? (double)presentCount / schedules.Count * 100 : 0,
                    AbsentRate = schedules.Count > 0 ? (double)absentCount / schedules.Count * 100 : 0,
                };
            });

            var totalStudents = studentSummaries.Count();
            var pagedStudents = studentSummaries
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return Ok(new
            {
                CourseId = course.Id,
                CourseName = course.Name,
                SubjectName = course.Subject?.Name,
                StartDate = course.StartDate,
                EndDate = course.EndDate,
                TeacherName = course.MainTeacher?.FullName,
                TotalStudents = totalStudents,
                TotalSchedules = schedules.Count,
                TotalPresent = studentSummaries.Sum(s => s.PresentCount),
                TotalAbsent = studentSummaries.Sum(s => s.AbsentCount),
                Page = page,
                PageSize = pageSize,
                Students = pagedStudents
            });
        }

    }
}
