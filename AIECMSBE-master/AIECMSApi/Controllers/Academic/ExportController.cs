using AIECMSApi.DTOs.Responses.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using OfficeOpenXml.Table;
using System.Drawing;
using System.Security.Claims;

namespace AIECMSApi.Controllers.Academic
{
    [Route("api/[controller]")]
    [ApiController]
    public class ExportController : ControllerBase
    {
        private readonly UserManager<User> _userManager;
        private readonly IRepository<TeacherAttendance> _taRepository;
        private readonly IRepository<StudentAttendance> _stRepository;
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<LearningPath> _learningPathRepository;
        private readonly IRepository<Course> _courseRepository;
        private readonly IRepository<Enrollment> _enrollmentRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<Mark> _markRepository;
        private readonly IRepository<MarkColumn> _markColumnRepository;
        private readonly IRepository<Parent> _parentRepository;
        private readonly ICurrentUser _currentUser;

        public ExportController(
            UserManager<User> userManager,
            IRepository<TeacherAttendance> taRepository,
            IRepository<Schedule> scheduleRepository,
            IRepository<StudentAttendance> stRepository,
            IRepository<LearningPath> learningPathRepository,
            IRepository<Course> courseRepository,
            IRepository<Enrollment> enrollmentRepository,
            IRepository<User> userRepository,
            ICurrentUser currentUser,
            IRepository<Mark> markRepository,
            IRepository<MarkColumn> markColumnRepository,
            IRepository<Parent> parentRepository)
        {
            _userManager = userManager;
            _taRepository = taRepository;
            _scheduleRepository = scheduleRepository;
            _stRepository = stRepository;
            _learningPathRepository = learningPathRepository;
            _courseRepository = courseRepository;
            _enrollmentRepository = enrollmentRepository;
            _userRepository = userRepository;
            _currentUser = currentUser;
            _markRepository = markRepository;
            _markColumnRepository = markColumnRepository;
            _parentRepository = parentRepository;
        }

        [HttpGet("teachers-attendance-summary")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> ExportTeachersAttendanceSummaryToExcel(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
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

                if (!userRoles.Contains(nameof(RoleIds.Academic)))
                {
                    return Forbid("Access denied. Only Academic Managers can access teachers attendance summary.");
                }

                // Set EPPlus license context (non-commercial use)
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                // Get all active teachers
                var teachersInRole = await _userManager.GetUsersInRoleAsync("Teacher");
                var teacherIds = teachersInRole.Select(t => t.Id).ToList();

                var teachers = await _userManager.Users
                    .Where(u => !u.LockoutEnabled && teacherIds.Contains(u.Id))
                    .ToListAsync();

                // Build schedule query with date filters
                var scheduleQuery = _scheduleRepository.Query()
                    .Include(s => s.Teacher)
                    .Include(s => s.Course)
                    .Include(s => s.Room)
                    .Where(s => teacherIds.Contains(s.TeacherId) && s.IsActive && !s.IsDeleted);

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

                // Get all attendance records for the filtered schedules
                var attendanceRecords = await _taRepository.Query()
                    .Include(ta => ta.Teacher)
                    .Include(ta => ta.Schedule)
                    .ThenInclude(s => s.Course)
                    .Include(ta => ta.Schedule)
                    .ThenInclude(s => s.Room)
                    .Where(ta => scheduleIds.Contains(ta.ScheduleId))
                    .ToListAsync();

                // Calculate overall statistics
                var totalTeachers = teachers.Count;
                var totalSchedules = schedules.Count;
                var totalClasses = attendanceRecords.Count;
                var attendedClasses = attendanceRecords.Count(ta => ta.Status == "Attended");
                var lateClasses = attendanceRecords.Count(ta => ta.Status == "Lated");
                var absentClasses =
                    attendanceRecords.Count(ta => ta.Status == "Absent" || string.IsNullOrEmpty(ta.Status));

                var overallStatistics = new OverallStatistics
                {
                    TotalTeachers = totalTeachers,
                    TotalSchedules = totalSchedules,
                    TotalClasses = totalClasses,
                    AttendedClasses = attendedClasses,
                    LateClasses = lateClasses,
                    AbsentClasses = absentClasses,
                    AttendanceRate = totalClasses > 0 ? Math.Round((double)attendedClasses / totalClasses * 100, 1) : 0,
                    LateRate = totalClasses > 0 ? Math.Round((double)lateClasses / totalClasses * 100, 1) : 0,
                    AbsentRate = totalClasses > 0 ? Math.Round((double)absentClasses / totalClasses * 100, 1) : 0
                };

                // Calculate individual teacher statistics (without pagination for Excel export)
                var teachersSummary = new List<DTOs.Responses.Academic.TeacherSummary>();

                foreach (var teacher in teachers)
                {
                    var teacherSchedules = schedules.Where(s => s.TeacherId == teacher.Id).ToList();
                    var teacherAttendances = attendanceRecords.Where(ta => ta.TeacherId == teacher.Id).ToList();

                    var teacherTotalSchedules = teacherSchedules.Count;
                    var teacherTotalClasses = teacherAttendances.Count;
                    var teacherAttendedClasses = teacherAttendances.Count(ta => ta.Status == "Attended");
                    var teacherLateClasses = teacherAttendances.Count(ta => ta.Status == "Lated");
                    var teacherAbsentClasses =
                        teacherAttendances.Count(ta => ta.Status == "Absent" || string.IsNullOrEmpty(ta.Status));

                    var teacherAttendanceRate = teacherTotalClasses > 0
                        ? Math.Round((double)teacherAttendedClasses / teacherTotalClasses * 100, 1)
                        : 0;
                    var teacherLateRate = teacherTotalClasses > 0
                        ? Math.Round((double)teacherLateClasses / teacherTotalClasses * 100, 1)
                        : 0;
                    var teacherAbsentRate = teacherTotalClasses > 0
                        ? Math.Round((double)teacherAbsentClasses / teacherTotalClasses * 100, 1)
                        : 0;

                    // Determine status based on attendance rate
                    var status = "Good";
                    if (teacherAttendanceRate < 50)
                        status = "Critical";
                    else if (teacherAttendanceRate < 80)
                        status = "Warning";

                    teachersSummary.Add(new TeacherSummary
                    {
                        TeacherId = teacher.Id,
                        TeacherName = teacher.FullName ?? "Unknown",
                        Email = teacher.Email ?? "Unknown",
                        TotalSchedules = teacherTotalSchedules,
                        TotalClasses = teacherTotalClasses,
                        AttendedClasses = teacherAttendedClasses,
                        LateClasses = teacherLateClasses,
                        AbsentClasses = teacherAbsentClasses,
                        AttendanceRate = teacherAttendanceRate,
                        LateRate = teacherLateRate,
                        AbsentRate = teacherAbsentRate,
                        Status = status
                    });
                }

                // Sort by late rate (highest first), then by absent rate (highest first)
                teachersSummary = teachersSummary
                    .OrderByDescending(ts => ts.LateRate)
                    .ThenByDescending(ts => ts.AbsentRate)
                    .ToList();

                // Create Excel package
                using (var package = new ExcelPackage())
                {
                    // Summary worksheet
                    var summaryWorksheet = package.Workbook.Worksheets.Add("Summary");

                    // Summary headers and data
                    var summaryHeaders = new string[] { "Metric", "Value" };
                    for (int i = 0; i < summaryHeaders.Length; i++)
                    {
                        summaryWorksheet.Cells[1, i + 1].Value = summaryHeaders[i];
                        summaryWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        summaryWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        summaryWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Summary data
                    var summaryData = new object[,]
                    {
                        { "Total Teachers", overallStatistics.TotalTeachers },
                        { "Total Schedules", overallStatistics.TotalSchedules },
                        { "Total Classes", overallStatistics.TotalClasses },
                        { "Attended Classes", overallStatistics.AttendedClasses },
                        { "Late Classes", overallStatistics.LateClasses },
                        { "Absent Classes", overallStatistics.AbsentClasses },
                        { "Overall Attendance Rate (%)", overallStatistics.AttendanceRate },
                        { "Overall Late Rate (%)", overallStatistics.LateRate },
                        { "Overall Absent Rate (%)", overallStatistics.AbsentRate }
                    };

                    for (int i = 0; i < summaryData.GetLength(0); i++)
                    {
                        for (int j = 0; j < summaryData.GetLength(1); j++)
                        {
                            summaryWorksheet.Cells[i + 2, j + 1].Value = summaryData[i, j];
                            summaryWorksheet.Cells[i + 2, j + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    // Teachers Detail worksheet
                    var detailWorksheet = package.Workbook.Worksheets.Add("Teachers Detail");

                    // Detail headers
                    var headers = new string[]
                    {
                        "Teacher ID", "Teacher Name", "Email", "Total Schedules",
                        "Total Classes", "Attended Classes", "Late Classes", "Absent Classes",
                        "Attendance Rate (%)", "Late Rate (%)", "Absent Rate (%)", "Status"
                    };

                    for (int i = 0; i < headers.Length; i++)
                    {
                        detailWorksheet.Cells[1, i + 1].Value = headers[i];
                        detailWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        detailWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        detailWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        detailWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Data rows
                    for (int row = 0; row < teachersSummary.Count; row++)
                    {
                        var teacher = teachersSummary[row];
                        var excelRow = row + 2;

                        detailWorksheet.Cells[excelRow, 1].Value = teacher.TeacherId;
                        detailWorksheet.Cells[excelRow, 2].Value = teacher.TeacherName;
                        detailWorksheet.Cells[excelRow, 3].Value = teacher.Email;
                        detailWorksheet.Cells[excelRow, 4].Value = teacher.TotalSchedules;
                        detailWorksheet.Cells[excelRow, 5].Value = teacher.TotalClasses;
                        detailWorksheet.Cells[excelRow, 6].Value = teacher.AttendedClasses;
                        detailWorksheet.Cells[excelRow, 7].Value = teacher.LateClasses;
                        detailWorksheet.Cells[excelRow, 8].Value = teacher.AbsentClasses;
                        detailWorksheet.Cells[excelRow, 9].Value = teacher.AttendanceRate;
                        detailWorksheet.Cells[excelRow, 10].Value = teacher.LateRate;
                        detailWorksheet.Cells[excelRow, 11].Value = teacher.AbsentRate;
                        detailWorksheet.Cells[excelRow, 12].Value = teacher.Status;

                        // Color coding based on status
                        var statusColor = teacher.Status switch
                        {
                            "Critical" => Color.LightCoral,
                            "Warning" => Color.LightYellow,
                            "Good" => Color.LightGreen,
                            _ => Color.White
                        };

                        for (int col = 1; col <= headers.Length; col++)
                        {
                            detailWorksheet.Cells[excelRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            detailWorksheet.Cells[excelRow, col].Style.Fill.BackgroundColor.SetColor(statusColor);
                            detailWorksheet.Cells[excelRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    // Auto-fit columns
                    summaryWorksheet.Cells[summaryWorksheet.Dimension.Address].AutoFitColumns();
                    detailWorksheet.Cells[detailWorksheet.Dimension.Address].AutoFitColumns();

                    // Generate file
                    var fileContents = package.GetAsByteArray();
                    var fileName = $"Teachers_Attendance_Summary_{DateTime.UtcNow.AddHours(7):yyyyMMdd_HHmmss}.xlsx";

                    return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("teacher-attendance-detail")]
        [Authorize(Roles = nameof(RoleIds.Teacher) + "," + nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> ExportTeacherAttendanceDetailToExcel(
            [FromQuery] long? teacherId = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] long? courseId = null,
            [FromQuery] long? roomId = null)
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

                // Check authorization and determine target teacher ID
                long targetTeacherId;
                if (userRoles.Contains(nameof(RoleIds.Teacher)))
                {
                    // Teachers can only export their own data or when teacherId is not provided
                    if (teacherId.HasValue && teacherId.Value != userId)
                        return Forbid("Access denied. Teachers can only export their own attendance data.");

                    // Use current user's ID if teacherId is not provided
                    targetTeacherId = teacherId ?? userId;
                }
                else if (userRoles.Contains(nameof(RoleIds.Academic)))
                {
                    // Academic managers must provide teacherId
                    if (!teacherId.HasValue)
                        return BadRequest(new
                            { error = true, message = "Teacher ID is required for Academic Managers." });

                    targetTeacherId = teacherId.Value;
                }
                else
                {
                    return Forbid("Access denied. Only Teachers and Academic Managers can export attendance details.");
                }

                // Set EPPlus license context
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                // Get teacher information
                var teacher = await _userManager.FindByIdAsync(targetTeacherId.ToString());
                if (teacher == null || teacher.LockoutEnabled)
                    return NotFound(new { error = true, message = "Teacher not found or is not active" });

                // Build query for attendance data (similar to AttendancesController.GetTeacherAttendanceReport)
                var query = _taRepository.Query()
                    .Include(ta => ta.Teacher)
                    .Include(ta => ta.Schedule)
                    .ThenInclude(s => s.Course)
                    .Include(ta => ta.Schedule)
                    .ThenInclude(s => s.Room)
                    .Where(ta => ta.TeacherId == targetTeacherId &&
                                 !ta.Teacher.LockoutEnabled &&
                                 ta.Schedule.IsActive &&
                                 !ta.Schedule.IsDeleted);

                // Apply date filters
                if (startDate.HasValue)
                {
                    query = query.Where(ta => ta.Schedule.ClassDate >= startDate.Value);
                }

                if (endDate.HasValue)
                {
                    query = query.Where(ta => ta.Schedule.ClassDate <= endDate.Value);
                }

                // Apply course filter
                if (courseId.HasValue)
                {
                    query = query.Where(ta => ta.Schedule.CourseId == courseId.Value);
                }

                // Apply room filter
                if (roomId.HasValue)
                {
                    query = query.Where(ta => ta.Schedule.RoomId == roomId.Value);
                }

                // Get all data (no pagination for export)
                var attendanceData = await query.OrderByDescending(ta => ta.Schedule.ClassDate).ToListAsync();

                // Calculate statistics
                var totalRecords = attendanceData.Count;
                var attendedCount = attendanceData.Count(ta => ta.Status == "Attended");
                var lateCount = attendanceData.Count(ta => ta.Status == "Lated");
                var absentCount = attendanceData.Count(ta => ta.Status == "Absent" || string.IsNullOrEmpty(ta.Status));
                var reportedCount = attendanceData.Count(ta => ta.Status == "Reported");

                var attendanceRate = totalRecords > 0 ? Math.Round((double)attendedCount / totalRecords * 100, 1) : 0;
                var lateRate = totalRecords > 0 ? Math.Round((double)lateCount / totalRecords * 100, 1) : 0;
                var absentRate = totalRecords > 0 ? Math.Round((double)absentCount / totalRecords * 100, 1) : 0;

                // Create Excel package
                using (var package = new ExcelPackage())
                {
                    // Summary worksheet
                    var summaryWorksheet = package.Workbook.Worksheets.Add("Summary");

                    // Teacher Information
                    summaryWorksheet.Cells["A1"].Value = "Teacher Information";
                    summaryWorksheet.Cells["A1"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A1"].Style.Font.Size = 14;

                    summaryWorksheet.Cells["A2"].Value = "Teacher Name:";
                    summaryWorksheet.Cells["B2"].Value = teacher.FullName ?? teacher.UserName;
                    summaryWorksheet.Cells["A2"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A2"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B2"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    summaryWorksheet.Cells["A3"].Value = "Email:";
                    summaryWorksheet.Cells["B3"].Value = teacher.Email;
                    summaryWorksheet.Cells["A3"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A3"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B3"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    summaryWorksheet.Cells["A4"].Value = "Phone:";
                    summaryWorksheet.Cells["B4"].Value = teacher.PhoneNumber;
                    summaryWorksheet.Cells["A4"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A4"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B4"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    // Statistics
                    summaryWorksheet.Cells["A6"].Value = "Attendance Statistics";
                    summaryWorksheet.Cells["A6"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A6"].Style.Font.Size = 14;

                    var statsData = new object[,]
                    {
                        { "Total Records", totalRecords },
                        { "Attended Classes", attendedCount },
                        { "Late Classes", lateCount },
                        { "Absent Classes", absentCount },
                        { "Reported Classes", reportedCount },
                        { "Attendance Rate (%)", attendanceRate },
                        { "Late Rate (%)", lateRate },
                        { "Absent Rate (%)", absentRate }
                    };

                    for (int i = 0; i < statsData.GetLength(0); i++)
                    {
                        summaryWorksheet.Cells[i + 7, 1].Value = statsData[i, 0];
                        summaryWorksheet.Cells[i + 7, 2].Value = statsData[i, 1];
                        summaryWorksheet.Cells[i + 7, 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[i + 7, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        summaryWorksheet.Cells[i + 7, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Filter Information
                    if (startDate.HasValue || endDate.HasValue || courseId.HasValue || roomId.HasValue)
                    {
                        var filterRow = 16;
                        summaryWorksheet.Cells[filterRow, 1].Value = "Applied Filters";
                        summaryWorksheet.Cells[filterRow, 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[filterRow, 1].Style.Font.Size = 14;
                        filterRow++;

                        if (startDate.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Start Date:";
                            summaryWorksheet.Cells[filterRow, 2].Value = startDate.Value.ToString("yyyy-MM-dd");
                            summaryWorksheet.Cells[filterRow, 1].Style.Font.Bold = true;
                            summaryWorksheet.Cells[filterRow, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            summaryWorksheet.Cells[filterRow, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            filterRow++;
                        }

                        if (endDate.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "End Date:";
                            summaryWorksheet.Cells[filterRow, 2].Value = endDate.Value.ToString("yyyy-MM-dd");
                            summaryWorksheet.Cells[filterRow, 1].Style.Font.Bold = true;
                            summaryWorksheet.Cells[filterRow, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            summaryWorksheet.Cells[filterRow, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            filterRow++;
                        }

                        if (courseId.HasValue)
                        {
                            var course = attendanceData.FirstOrDefault(ta => ta.Schedule.CourseId == courseId.Value)
                                ?.Schedule?.Course;
                            summaryWorksheet.Cells[filterRow, 1].Value = "Course:";
                            summaryWorksheet.Cells[filterRow, 2].Value = course?.Name ?? "Unknown";
                            summaryWorksheet.Cells[filterRow, 1].Style.Font.Bold = true;
                            summaryWorksheet.Cells[filterRow, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            summaryWorksheet.Cells[filterRow, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            filterRow++;
                        }

                        if (roomId.HasValue)
                        {
                            var room = attendanceData.FirstOrDefault(ta => ta.Schedule.RoomId == roomId.Value)?.Schedule
                                ?.Room;
                            summaryWorksheet.Cells[filterRow, 1].Value = "Room:";
                            summaryWorksheet.Cells[filterRow, 2].Value = room?.Name ?? "Unknown";
                            summaryWorksheet.Cells[filterRow, 1].Style.Font.Bold = true;
                            summaryWorksheet.Cells[filterRow, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            summaryWorksheet.Cells[filterRow, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    // Detail worksheet
                    var detailWorksheet = package.Workbook.Worksheets.Add("Attendance Details");

                    // Headers
                    var headers = new string[]
                    {
                        "Date", "Course", "Time", "Room", "Attendance Time",
                        "Status", "Verification Method", "Report Reason"
                    };

                    for (int i = 0; i < headers.Length; i++)
                    {
                        detailWorksheet.Cells[1, i + 1].Value = headers[i];
                        detailWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        detailWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        detailWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        detailWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Data rows
                    for (int row = 0; row < attendanceData.Count; row++)
                    {
                        var data = attendanceData[row];
                        var excelRow = row + 2;

                        detailWorksheet.Cells[excelRow, 1].Value =
                            data.Schedule?.ClassDate.ToString("yyyy-MM-dd (ddd)");
                        detailWorksheet.Cells[excelRow, 2].Value = data.Schedule?.Course?.Name ?? "N/A";
                        detailWorksheet.Cells[excelRow, 3].Value =
                            $"{data.Schedule?.StartTime} - {data.Schedule?.EndTime}";
                        detailWorksheet.Cells[excelRow, 4].Value = data.Schedule?.Room?.Name ?? "N/A";

                        // Attendance Time (using CheckInTime data)
                        if (data.CheckInTime != null && data.CheckInTime != DateTime.MinValue)
                        {
                            detailWorksheet.Cells[excelRow, 5].Value = data.CheckInTime?.ToString("HH:mm");
                        }
                        else
                        {
                            detailWorksheet.Cells[excelRow, 5].Value = "-";
                        }

                        detailWorksheet.Cells[excelRow, 6].Value = data.Status ?? "NotYet";
                        detailWorksheet.Cells[excelRow, 7].Value = data.VerificationMethod ?? "-";
                        detailWorksheet.Cells[excelRow, 8].Value = data.ReportReason ?? "-";

                        // Apply color coding based on status
                        var status = data.Status ?? "NotYet";
                        Color statusColor = Color.White;
                        switch (status.ToLower())
                        {
                            case "attended":
                                statusColor = Color.LightGreen;
                                break;
                            case "lated":
                                statusColor = Color.LightYellow;
                                break;
                            case "absent":
                                statusColor = Color.LightCoral;
                                break;
                            case "reported":
                                statusColor = Color.LightBlue;
                                break;
                        }

                        // Apply formatting to all cells in the row (including borders)
                        for (int col = 1; col <= headers.Length; col++)
                        {
                            detailWorksheet.Cells[excelRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            detailWorksheet.Cells[excelRow, col].Style.Fill.BackgroundColor.SetColor(statusColor);
                            detailWorksheet.Cells[excelRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    // Auto-fit columns
                    summaryWorksheet.Cells[summaryWorksheet.Dimension.Address].AutoFitColumns();
                    detailWorksheet.Cells[detailWorksheet.Dimension.Address].AutoFitColumns();

                    // Generate file
                    var fileContents = package.GetAsByteArray();
                    var teacherNameForFile = teacher.FullName?.Replace(" ", "_") ??
                                             teacher.UserName?.Replace(" ", "_") ?? "Teacher";
                    var fileName =
                        $"Teacher_Attendance_Detail_{teacherNameForFile}_{DateTime.UtcNow.AddHours(7):yyyyMMdd_HHmmss}.xlsx";

                    return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("export-course-attendance/{courseId}")]
        [Authorize(Roles = nameof(RoleIds.Academic) + "," + nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> ExportCourseAttendanceReport(
            long courseId,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? search = null)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            var course = await _courseRepository.Query()
                .Include(c => c.Subject)
                .Include(c => c.MainTeacher)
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

            var attendances = await _stRepository.Query()
                .Where(a => studentIds.Contains(a.StudentId) && scheduleIds.Contains(a.ScheduleId))
                .ToListAsync();

            var now = DateTime.Now;

            // Prepare attendance summary for each student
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
            }).ToList();

            using (var package = new ExcelPackage())
            {
                // --- Course Summary Sheet ---
                var summaryWorksheet = package.Workbook.Worksheets.Add("Course Summary");

                // Summary headers
                var summaryHeaders = new string[] { "Metric", "Value" };
                for (int i = 0; i < summaryHeaders.Length; i++)
                {
                    summaryWorksheet.Cells[1, i + 1].Value = summaryHeaders[i];
                    summaryWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                    summaryWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    summaryWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    summaryWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                }

                // Summary data
                var summaryData = new object[,]
                {
                    { "Course Name", course.Name },
                    { "Subject", course.Subject?.Name },
                    { "Teacher", course.MainTeacher?.FullName },
                    { "Start Date", course.StartDate.ToString("yyyy-MM-dd") },
                    { "End Date", course.EndDate.ToString("yyyy-MM-dd") },
                    { "Total Students", studentSummaries.Count },
                    { "Total Schedules", schedules.Count },
                    { "Total Present", studentSummaries.Sum(s => s.PresentCount) },
                    { "Total Absent", studentSummaries.Sum(s => s.AbsentCount) }
                };

                for (int i = 0; i < summaryData.GetLength(0); i++)
                {
                    for (int j = 0; j < summaryData.GetLength(1); j++)
                    {
                        summaryWorksheet.Cells[i + 2, j + 1].Value = summaryData[i, j];
                        summaryWorksheet.Cells[i + 2, j + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }
                }

                summaryWorksheet.Cells[summaryWorksheet.Dimension.Address].AutoFitColumns();

                // --- Students Detail Sheet ---
                var detailWorksheet = package.Workbook.Worksheets.Add("Students Detail");

                var headers = new string[]
                {
                    "Student ID", "Student Name", "Email", "Present Count",
                    "Absent Count", "Not Checked Count", "Attendance Rate (%)", "Absent Rate (%)"
                };

                for (int i = 0; i < headers.Length; i++)
                {
                    detailWorksheet.Cells[1, i + 1].Value = headers[i];
                    detailWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                    detailWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    detailWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    detailWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                }

                for (int row = 0; row < studentSummaries.Count; row++)
                {
                    var student = studentSummaries[row];
                    var excelRow = row + 2;

                    detailWorksheet.Cells[excelRow, 1].Value = student.StudentId;
                    detailWorksheet.Cells[excelRow, 2].Value = student.StudentName;
                    detailWorksheet.Cells[excelRow, 3].Value = student.StudentEmail;
                    detailWorksheet.Cells[excelRow, 4].Value = student.PresentCount;
                    detailWorksheet.Cells[excelRow, 5].Value = student.AbsentCount;
                    detailWorksheet.Cells[excelRow, 6].Value = student.NotCheckedCount;
                    detailWorksheet.Cells[excelRow, 7].Value = student.AttendanceRate;
                    detailWorksheet.Cells[excelRow, 8].Value = student.AbsentRate;

                    // Color coding based on attendance rate
                    Color statusColor = Color.White;
                    if (student.AttendanceRate < 50)
                        statusColor = Color.LightCoral;
                    else if (student.AttendanceRate < 80)
                        statusColor = Color.LightYellow;
                    else
                        statusColor = Color.LightGreen;

                    for (int col = 1; col <= headers.Length; col++)
                    {
                        detailWorksheet.Cells[excelRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        detailWorksheet.Cells[excelRow, col].Style.Fill.BackgroundColor.SetColor(statusColor);
                        detailWorksheet.Cells[excelRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }
                }

                detailWorksheet.Cells[detailWorksheet.Dimension.Address].AutoFitColumns();

                // Generate file
                var fileContents = package.GetAsByteArray();
                var fileName =
                    $"Course_Attendance_Report_{course.Name.Replace(" ", "_")}_{DateTime.UtcNow.AddHours(7):yyyyMMdd_HHmmss}.xlsx";
                return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
            }
        }

        [HttpGet("export-student-attendance")]
        [Authorize(Roles = nameof(RoleIds.Academic) + "," + nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> ExportStudentAttendanceReport(
            [FromQuery] long courseId,
            [FromQuery] long studentId)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            var course = await _courseRepository.Query()
                .Include(c => c.Subject)
                .Include(c => c.MainTeacher)
                .FirstOrDefaultAsync(c => c.Id == courseId && !c.IsDeleted);

            if (course == null)
                return NotFound(new { message = "Course not found" });

            var student = await _userRepository.Query()
                .FirstOrDefaultAsync(u => u.Id == studentId);

            if (student == null)
                return NotFound(new { message = "Student not found" });

            var schedules = await _scheduleRepository.Query()
                .Include(s => s.Teacher)
                .Include(s => s.Room)
                .Include(s => s.SubTeacher)
                .Where(s => s.CourseId == courseId && !s.IsDeleted)
                .OrderBy(s => s.ClassDate)
                .ThenBy(s => s.StartTime)
                .ToListAsync();

            var scheduleIds = schedules.Select(s => s.Id).ToList();

            var attendances = await _stRepository.Query()
                .Where(sa => sa.StudentId == studentId && scheduleIds.Contains(sa.ScheduleId))
                .ToListAsync();

            var now = DateTime.Now;
            int presentCount = 0;
            int absentCount = 0;
            int notCheckedCount = 0;

            var report = schedules.Select(s =>
            {
                var attendance = attendances.FirstOrDefault(a => a.ScheduleId == s.Id);
                string status;
                if (attendance != null)
                {
                    if (attendance.IsPresent)
                    {
                        presentCount++;
                        status = "Present";
                    }
                    else
                    {
                        absentCount++;
                        status = "Absent";
                    }
                }
                else
                {
                    bool isSchedulePast = s.ClassDate.Date.Add(s.EndTime) < now;
                    if (isSchedulePast)
                    {
                        absentCount++;
                        status = "Absent";
                    }
                    else
                    {
                        notCheckedCount++;
                        status = "Not Checked";
                    }
                }

                return new
                {
                    ScheduleId = s.Id,
                    ClassDate = s.ClassDate,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    TeacherFullName = s.Teacher?.FullName,
                    Room = s.Room?.Name,
                    SubTeacherFullName = s.SubTeacher?.FullName,
                    Status = status
                };
            }).ToList();

            using (var package = new ExcelPackage())
            {
                // --- Student & Course Info Sheet ---
                var infoWorksheet = package.Workbook.Worksheets.Add("Student & Course Info");

                // Info headers
                var infoHeaders = new string[] { "Metric", "Value" };
                for (int i = 0; i < infoHeaders.Length; i++)
                {
                    infoWorksheet.Cells[1, i + 1].Value = infoHeaders[i];
                    infoWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                    infoWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    infoWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    infoWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                }

                // Info data
                var infoData = new object[,]
                {
                    { "Student Name", student.FullName },
                    { "Student Email", student.Email },
                    { "Course Name", course.Name },
                    { "Subject", course.Subject?.Name },
                    { "Teacher", course.MainTeacher?.FullName },
                    { "Start Date", course.StartDate.ToString("yyyy-MM-dd") },
                    { "End Date", course.EndDate.ToString("yyyy-MM-dd") },
                    { "Total Sessions", report.Count },
                    { "Present Count", presentCount },
                    { "Absent Count", absentCount },
                    { "Not Checked Count", notCheckedCount }
                };

                for (int i = 0; i < infoData.GetLength(0); i++)
                {
                    for (int j = 0; j < infoData.GetLength(1); j++)
                    {
                        infoWorksheet.Cells[i + 2, j + 1].Value = infoData[i, j];
                        infoWorksheet.Cells[i + 2, j + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }
                }

                infoWorksheet.Cells[infoWorksheet.Dimension.Address].AutoFitColumns();

                // --- Attendance Details Sheet ---
                var detailWorksheet = package.Workbook.Worksheets.Add("Attendance Details");

                var headers = new string[]
                {
                    "Schedule ID", "Class Date", "Start Time", "End Time",
                    "Teacher", "Room", "Sub Teacher", "Status"
                };

                for (int i = 0; i < headers.Length; i++)
                {
                    detailWorksheet.Cells[1, i + 1].Value = headers[i];
                    detailWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                    detailWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    detailWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    detailWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                }

                for (int row = 0; row < report.Count; row++)
                {
                    var session = report[row];
                    var excelRow = row + 2;

                    detailWorksheet.Cells[excelRow, 1].Value = session.ScheduleId;
                    detailWorksheet.Cells[excelRow, 2].Value = session.ClassDate.ToString("yyyy-MM-dd");
                    detailWorksheet.Cells[excelRow, 3].Value = session.StartTime.ToString(@"hh\:mm");
                    detailWorksheet.Cells[excelRow, 4].Value = session.EndTime.ToString(@"hh\:mm");
                    detailWorksheet.Cells[excelRow, 5].Value = session.TeacherFullName;
                    detailWorksheet.Cells[excelRow, 6].Value = session.Room;
                    detailWorksheet.Cells[excelRow, 7].Value = session.SubTeacherFullName;
                    detailWorksheet.Cells[excelRow, 8].Value = session.Status;

                    // Color coding based on status
                    Color statusColor = Color.White;
                    switch (session.Status)
                    {
                        case "Present":
                            statusColor = Color.LightGreen;
                            break;
                        case "Absent":
                            statusColor = Color.LightCoral;
                            break;
                        case "Not Checked":
                            statusColor = Color.LightYellow;
                            break;
                    }

                    for (int col = 1; col <= headers.Length; col++)
                    {
                        detailWorksheet.Cells[excelRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        detailWorksheet.Cells[excelRow, col].Style.Fill.BackgroundColor.SetColor(statusColor);
                        detailWorksheet.Cells[excelRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }
                }

                detailWorksheet.Cells[detailWorksheet.Dimension.Address].AutoFitColumns();

                // Generate file
                var fileContents = package.GetAsByteArray();
                var fileName =
                    $"Student_Attendance_Report_{student.FullName?.Replace(" ", "_")}_{course.Name.Replace(" ", "_")}_{DateTime.UtcNow.AddHours(7):yyyyMMdd_HHmmss}.xlsx";

                return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
            }
        }

        [HttpGet("student-attendance-detail")]
        [Authorize(Roles = nameof(RoleIds.Student) + "," + nameof(RoleIds.Parent))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> ExportStudentAttendanceDetailToExcel(
            [FromQuery] long? studentId = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] long? courseId = null,
            [FromQuery] long? roomId = null)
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

                // Check authorization and determine target student ID
                long targetStudentId;
                if (userRoles.Contains(nameof(RoleIds.Student)))
                {
                    if (studentId.HasValue && studentId.Value != userId)
                        return Forbid("Access denied. Students can only export their own attendance data.");
                    targetStudentId = studentId ?? userId;
                }
                else if (userRoles.Contains(nameof(RoleIds.Parent)))
                {
                    if (!studentId.HasValue)
                        return BadRequest(new
                            { error = true, message = "Student ID is required for Academic Managers." });
                    targetStudentId = studentId.Value;
                }
                else
                {
                    return Forbid("Access denied. Only Students and Academic Managers can export attendance details.");
                }

                // Set EPPlus license context
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                // Get student information
                var student = await _userManager.FindByIdAsync(targetStudentId.ToString()) as Models.Student;
                if (student == null || student.LockoutEnabled)
                    return NotFound(new { error = true, message = "Student not found or is not active" });

                // Get all subject IDs for the student's curriculum
                var subjectIds = await _learningPathRepository.Query()
                    .Where(lp => lp.CurriculumId == student.CurriculumId)
                    .Select(lp => lp.SubjectId)
                    .ToListAsync();

                // Get all course IDs for those subjects
                var courseIds = await _courseRepository.Query()
                    .Where(c => subjectIds.Contains(c.SubjectId))
                    .Select(c => c.Id)
                    .ToListAsync();

                // Get all schedules for those courses
                var scheduleQuery = _scheduleRepository.Query()
                    .Include(s => s.Course)
                    .Include(s => s.Room)
                    .Where(s => s.IsActive && !s.IsDeleted && courseIds.Contains(s.CourseId));

                // Filter by course, room, date
                if (startDate.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.ClassDate >= startDate.Value);
                if (endDate.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.ClassDate <= endDate.Value);
                if (courseId.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.CourseId == courseId.Value);
                if (roomId.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.RoomId == roomId.Value);

                var schedules = await scheduleQuery.ToListAsync();
                var scheduleIds = schedules.Select(s => s.Id).ToList();

                // Get all attendance records for the student in these schedules
                var attendanceQuery = _stRepository.Query()
                    .Include(sa => sa.Schedule)
                    .ThenInclude(s => s.Course)
                    .Include(sa => sa.Schedule)
                    .ThenInclude(s => s.Room)
                    .Where(sa => sa.StudentId == targetStudentId && scheduleIds.Contains(sa.ScheduleId));
                var attendanceData = await attendanceQuery.ToListAsync();

                // Build a dictionary for quick lookup
                var attendanceDict = attendanceData.ToDictionary(a => a.ScheduleId, a => a);

                // Calculate statistics
                var totalSchedules = schedules.Count;
                var classesWithRecords = attendanceData.Count;
                var attended = attendanceData.Count(a => a.IsPresent);
                var absent = attendanceData.Count(a => !a.IsPresent);
                var attendanceRate = classesWithRecords > 0
                    ? Math.Round((double)attended / classesWithRecords * 100, 1)
                    : 0;
                var absentRate = classesWithRecords > 0 ? Math.Round((double)absent / classesWithRecords * 100, 1) : 0;

                using (var package = new ExcelPackage())
                {
                    // Summary worksheet
                    var summaryWorksheet = package.Workbook.Worksheets.Add("Summary");
                    var summaryHeaders = new[] { "Metric", "Value" };
                    for (int i = 0; i < summaryHeaders.Length; i++)
                    {
                        summaryWorksheet.Cells[1, i + 1].Value = summaryHeaders[i];
                        summaryWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        summaryWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        summaryWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    var summaryData = new object[,]
                    {
                        { "Student", student.FullName ?? student.UserName },
                        { "Total Schedules", totalSchedules },
                        { "Classes with Records", classesWithRecords },
                        { "Attended", attended },
                        { "Absent", absent },
                        { "Attendance Rate (%)", attendanceRate },
                        { "Absent Rate (%)", absentRate }
                    };
                    for (int i = 0; i < summaryData.GetLength(0); i++)
                    {
                        for (int j = 0; j < summaryData.GetLength(1); j++)
                        {
                            summaryWorksheet.Cells[i + 2, j + 1].Value = summaryData[i, j];
                            summaryWorksheet.Cells[i + 2, j + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    // Details worksheet
                    var detailWorksheet = package.Workbook.Worksheets.Add("Details");
                    var headers = new[] { "Date", "Course", "Time", "Room", "Schedule Status", "Present", "Method" };
                    for (int i = 0; i < headers.Length; i++)
                    {
                        detailWorksheet.Cells[1, i + 1].Value = headers[i];
                        detailWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        detailWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        detailWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        detailWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Export all schedules, join with attendance if exists
                    for (int row = 0; row < schedules.Count; row++)
                    {
                        var schedule = schedules[row];
                        StudentAttendance attendance = null;
                        attendanceDict.TryGetValue(schedule.Id, out attendance);
                        var excelRow = row + 2;
                        detailWorksheet.Cells[excelRow, 1].Value = schedule.ClassDate.ToString("yyyy-MM-dd (ddd)");
                        detailWorksheet.Cells[excelRow, 2].Value = schedule.Course?.Name ?? "N/A";
                        detailWorksheet.Cells[excelRow, 3].Value = $"{schedule.StartTime} - {schedule.EndTime}";
                        detailWorksheet.Cells[excelRow, 4].Value = schedule.Room?.Name ?? "N/A";
                        detailWorksheet.Cells[excelRow, 5].Value = schedule.Status.ToString();
                        detailWorksheet.Cells[excelRow, 6].Value =
                            attendance != null ? (attendance.IsPresent ? "Yes" : "No") : "-";
                        detailWorksheet.Cells[excelRow, 7].Value = attendance?.VerificationMethod ?? "-";

                        // Color coding (new logic)
                        Color statusColor = Color.White;
                        if (attendance == null)
                        {
                            // No attendance record, color by schedule status
                            if (schedule.Status.ToString() == "NotYet")
                                statusColor = Color.SkyBlue; // NotYet: blue
                            else if (schedule.Status.ToString() == "Started")
                                statusColor = Color.Orange; // Started: orange
                            else if (schedule.Status.ToString() == "Ended")
                                statusColor = Color.LightGreen; // Ended: light green
                        }
                        else
                        {
                            // Attendance exists
                            if (attendance.IsPresent)
                                statusColor = Color.Green; // Present: green
                            else
                                statusColor = Color.Red; // Absent: red
                        }

                        for (int col = 1; col <= headers.Length; col++)
                        {
                            detailWorksheet.Cells[excelRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            detailWorksheet.Cells[excelRow, col].Style.Fill.BackgroundColor.SetColor(statusColor);
                            detailWorksheet.Cells[excelRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    summaryWorksheet.Cells[summaryWorksheet.Dimension.Address].AutoFitColumns();
                    detailWorksheet.Cells[detailWorksheet.Dimension.Address].AutoFitColumns();
                    var fileContents = package.GetAsByteArray();
                    var studentNameForFile = (student.FullName ?? student.UserName ?? "Student").Replace(" ", "_");
                    var fileName =
                        $"Student_Attendance_Detail_{studentNameForFile}_{DateTime.UtcNow.AddHours(7):yyyyMMdd_HHmmss}.xlsx";
                    return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("students-attendance-summary")]
        [Authorize(Roles = nameof(RoleIds.Parent))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> ExportStudentsAttendanceSummaryToExcel(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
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

                List<Models.Student> students;
                if (userRoles.Contains(nameof(RoleIds.Parent)))
                {
                    students = await _userManager.Users
                        .OfType<Models.Student>()
                        .Where(s => s.ParentId == userId && !s.LockoutEnabled)
                        .ToListAsync();
                }
                else
                {
                    return Forbid(
                        "Access denied. Only Academic Managers or Parents can export students attendance summary.");
                }

                var studentIds = students.Select(s => s.Id).ToList();

                // Build schedule query with date filters
                var scheduleQuery = _scheduleRepository.Query()
                    .Where(s => s.IsActive && !s.IsDeleted);
                if (startDate.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.ClassDate >= startDate.Value);
                if (endDate.HasValue)
                    scheduleQuery = scheduleQuery.Where(s => s.ClassDate <= endDate.Value);
                var schedules = await scheduleQuery.ToListAsync();
                var scheduleIds = schedules.Select(s => s.Id).ToList();

                // Get all attendance records for the filtered schedules and students
                var attendanceRecords = await _stRepository.Query()
                    .Where(sa => scheduleIds.Contains(sa.ScheduleId) && studentIds.Contains(sa.StudentId))
                    .ToListAsync();

                // Calculate overall statistics
                var totalStudents = students.Count;
                var totalSchedules = schedules.Count;
                var totalClasses = attendanceRecords.Count;
                var attendedClasses = attendanceRecords.Count(sa => sa.IsPresent);
                var absentClasses = attendanceRecords.Count(sa => !sa.IsPresent);
                var absentRate = totalClasses > 0 ? Math.Round((double)absentClasses / totalClasses * 100, 1) : 0;

                // Calculate individual student statistics
                var studentsSummary = new List<dynamic>();
                foreach (var student in students)
                {
                    var studentAttendances = attendanceRecords.Where(sa => sa.StudentId == student.Id).ToList();
                    var studentTotalClasses = studentAttendances.Count;
                    var studentAttendedClasses = studentAttendances.Count(sa => sa.IsPresent);
                    var studentAbsentClasses = studentAttendances.Count(sa => !sa.IsPresent);
                    var studentAbsentRate = studentTotalClasses > 0
                        ? Math.Round((double)studentAbsentClasses / studentTotalClasses * 100, 1)
                        : 0;
                    var status = "Good";
                    if (studentAbsentRate >= 50)
                        status = "Critical";
                    else if (studentAbsentRate >= 20)
                        status = "Warning";

                    // Calculate studentTotalSchedules based on schedules for their enrollments
                    var studentTotalSchedules = schedules
                        .Join(_enrollmentRepository.Query().Where(e => e.StudentId == student.Id && e.IsActive),
                            s => s.CourseId, e => e.CourseId, (s, e) => s)
                        .Count();

                    studentsSummary.Add(new
                    {
                        StudentId = student.Id,
                        StudentName = student.FullName ?? "Unknown",
                        Email = student.Email ?? "Unknown",
                        TotalSchedules = studentTotalSchedules,
                        TotalClasses = studentTotalClasses,
                        AttendedClasses = studentAttendedClasses,
                        AbsentClasses = studentAbsentClasses,
                        AbsentRate = studentAbsentRate,
                        Status = status
                    });
                }

                // Sort by absent rate (highest first)
                studentsSummary = studentsSummary
                    .OrderByDescending(ss => ss.AbsentRate)
                    .ToList();

                // Create Excel package
                using (var package = new OfficeOpenXml.ExcelPackage())
                {
                    // Summary worksheet
                    var summaryWorksheet = package.Workbook.Worksheets.Add("Summary");
                    var summaryHeaders = new[] { "Metric", "Value" };
                    for (int i = 0; i < summaryHeaders.Length; i++)
                    {
                        summaryWorksheet.Cells[1, i + 1].Value = summaryHeaders[i];
                        summaryWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        summaryWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        summaryWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    var summaryData = new object[,]
                    {
                        { "Total Students", totalStudents },
                        { "Total Schedules", totalSchedules },
                        { "Total Classes", totalClasses },
                        { "Attended Classes", attendedClasses },
                        { "Absent Classes", absentClasses },
                        { "Overall Absent Rate (%)", absentRate }
                    };
                    for (int i = 0; i < summaryData.GetLength(0); i++)
                    {
                        for (int j = 0; j < summaryData.GetLength(1); j++)
                        {
                            summaryWorksheet.Cells[i + 2, j + 1].Value = summaryData[i, j];
                            summaryWorksheet.Cells[i + 2, j + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    // Students Detail worksheet
                    var detailWorksheet = package.Workbook.Worksheets.Add("Students Detail");
                    var headers = new[]
                    {
                        "Student ID", "Student Name", "Email", "Total Schedules",
                        "Total Classes", "Attended Classes", "Absent Classes", "Absent Rate (%)", "Status"
                    };
                    for (int i = 0; i < headers.Length; i++)
                    {
                        detailWorksheet.Cells[1, i + 1].Value = headers[i];
                        detailWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        detailWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        detailWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        detailWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    for (int row = 0; row < studentsSummary.Count; row++)
                    {
                        var student = studentsSummary[row];
                        var excelRow = row + 2;
                        detailWorksheet.Cells[excelRow, 1].Value = student.StudentId;
                        detailWorksheet.Cells[excelRow, 2].Value = student.StudentName;
                        detailWorksheet.Cells[excelRow, 3].Value = student.Email;
                        detailWorksheet.Cells[excelRow, 4].Value = student.TotalSchedules;
                        detailWorksheet.Cells[excelRow, 5].Value = student.TotalClasses;
                        detailWorksheet.Cells[excelRow, 6].Value = student.AttendedClasses;
                        detailWorksheet.Cells[excelRow, 7].Value = student.AbsentClasses;
                        detailWorksheet.Cells[excelRow, 8].Value = student.AbsentRate;
                        detailWorksheet.Cells[excelRow, 9].Value = student.Status;
                        // Color coding based on status
                        var statusColor = Color.White;
                        if (student.Status == "Critical") statusColor = Color.LightCoral;
                        else if (student.Status == "Warning") statusColor = Color.LightYellow;
                        else if (student.Status == "Good") statusColor = Color.LightGreen;
                        for (int col = 1; col <= headers.Length; col++)
                        {
                            detailWorksheet.Cells[excelRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            detailWorksheet.Cells[excelRow, col].Style.Fill.BackgroundColor.SetColor(statusColor);
                            detailWorksheet.Cells[excelRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    summaryWorksheet.Cells[summaryWorksheet.Dimension.Address].AutoFitColumns();
                    detailWorksheet.Cells[detailWorksheet.Dimension.Address].AutoFitColumns();
                    var fileContents = package.GetAsByteArray();
                    var fileName = $"Students_Attendance_Summary_{DateTime.UtcNow.AddHours(7):yyyyMMdd_HHmmss}.xlsx";
                    return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("student-mark-reports/{studentId}")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportStudentMarkReportToExcel(
            long studentId,
            [FromQuery] int? courseStatusFilter = null,
            [FromQuery] string? passStatusFilter = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? selectedCourses = null)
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

                if (!userRoles.Contains(nameof(RoleIds.Academic)))
                {
                    return Forbid("Access denied. Only Academic Managers can export student mark reports.");
                }

                // Set EPPlus license context
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                // Get student information
                var student = await _userRepository.Query()
                    .FirstOrDefaultAsync(u => u.Id == studentId && !u.LockoutEnabled);

                if (student == null)
                    return NotFound(new { error = true, message = "Student not found or is not active" });

                // Parse selected courses filter
                List<long> selectedCourseIds = new List<long>();
                if (!string.IsNullOrWhiteSpace(selectedCourses))
                {
                    var courseIdStrings = selectedCourses.Split(',');
                    foreach (var courseIdString in courseIdStrings)
                    {
                        if (long.TryParse(courseIdString.Trim(), out var courseId))
                        {
                            selectedCourseIds.Add(courseId);
                        }
                    }
                }

                // Build query for enrollments with course details
                var enrollmentsQuery = _enrollmentRepository.Query()
                    .Include(e => e.Course)
                        .ThenInclude(c => c.Subject)
                    .Include(e => e.Course)
                        .ThenInclude(c => c.MainTeacher)
                    .Where(e => e.StudentId == studentId && e.IsActive && !e.Course.IsDeleted);

                // Apply course status filter
                if (courseStatusFilter.HasValue)
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => (int)e.Course.Status == courseStatusFilter.Value);
                }

                // Apply date filters
                if (startDate.HasValue)
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => e.Course.EndDate >= startDate.Value);
                }

                if (endDate.HasValue)
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => e.Course.StartDate <= endDate.Value);
                }

                // Apply selected courses filter
                if (selectedCourseIds.Any())
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => selectedCourseIds.Contains(e.CourseId));
                }

                var enrollments = await enrollmentsQuery.ToListAsync();
                var courseIds = enrollments.Select(e => e.CourseId).ToList();

                // Get marks data for all courses
                var marksQuery = _markRepository.Query()
                    .Include(m => m.MarkColumn)
                        .ThenInclude(mc => mc.MarkType)
                    .Include(m => m.Course)
                    .Where(m => m.StudentId == studentId && courseIds.Contains(m.CourseId));

                var marks = await marksQuery.ToListAsync();

                // Get all mark columns for the courses
                var markColumns = await _markColumnRepository.Query()
                    .Include(mc => mc.MarkType)
                    .Where(mc => marks.Select(m => m.MarkColumnId).Contains(mc.Id))
                    .ToListAsync();

                // Process course mark details
                var courseMarkDetails = new List<dynamic>();
                int totalCourses = enrollments.Count;
                int notStartedCourses = 0;
                int inProgressCourses = 0;
                int completedCourses = 0;
                int passedCourses = 0;
                int notPassedCourses = 0;
                int pendingCourses = 0;
                double totalAverage = 0;
                int coursesWithMarks = 0;

                foreach (var enrollment in enrollments)
                {
                    var course = enrollment.Course;
                    var courseMarks = marks.Where(m => m.CourseId == course.Id && m.IsActive).ToList();
                    
                    // Calculate course statistics
                    switch ((int)course.Status)
                    {
                        case 0: notStartedCourses++; break;
                        case 1: inProgressCourses++; break;
                        case 2: completedCourses++; break;
                    }

                    // Get mark type for pass percentage
                    var courseMarkColumns = markColumns.Where(mc => courseMarks.Select(m => m.MarkColumnId).Contains(mc.Id)).ToList();
                    var markType = courseMarkColumns.FirstOrDefault()?.MarkType;

                    // Calculate attendance percentage
                    var attendancePercentage = await CalculateAttendancePercentageAsync(studentId, course.Id);

                    // Use proper CourseMarkDetail with correct status calculation
                    var markColumnsResponse = courseMarkColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList();
                    var courseMarkDetail = new CourseMarkDetail(course, courseMarks, markColumnsResponse,
                        markType?.PassPercentage, attendancePercentage);

                    bool hasActiveMarks = courseMarkDetail.HasActiveMarks;
                    if (hasActiveMarks)
                    {
                        coursesWithMarks++;
                        if (courseMarkDetail.Average.HasValue)
                        {
                            totalAverage += courseMarkDetail.Average.Value;
                        }
                    }

                    // Count by status
                    switch (courseMarkDetail.Status)
                    {
                        case "PASSED":
                            passedCourses++;
                            break;
                        case "NOT PASSED":
                            notPassedCourses++;
                            break;
                        case "N/A":
                            pendingCourses++;
                            break;
                    }

                    // Apply pass status filter
                    if (!string.IsNullOrWhiteSpace(passStatusFilter) && passStatusFilter != courseMarkDetail.Status)
                        continue;

                    courseMarkDetails.Add(new
                    {
                        CourseId = courseMarkDetail.CourseId,
                        CourseName = courseMarkDetail.CourseName,
                        SubjectName = courseMarkDetail.SubjectName,
                        TeacherName = courseMarkDetail.TeacherName,
                        CourseStatus = courseMarkDetail.CourseStatus,
                        CourseStatusName = courseMarkDetail.CourseStatusName,
                        StartDate = courseMarkDetail.StartDate,
                        EndDate = courseMarkDetail.EndDate,
                        Average = courseMarkDetail.Average,
                        Status = courseMarkDetail.Status,
                        HasActiveMarks = courseMarkDetail.HasActiveMarks,
                        MarkScores = courseMarkDetail.MarkScores.Select(ms => new
                        {
                            MarkColumnId = ms.MarkColumnId,
                            MarkColumnName = ms.MarkColumnName,
                            Weight = ms.Weight,
                            Score = ms.Score
                        }).ToList()
                    });
                }

                // Calculate overall statistics
                double overallAverage = coursesWithMarks > 0 ? totalAverage / coursesWithMarks : 0;
                double passRate = (passedCourses + notPassedCourses) > 0 ? (double)passedCourses / (passedCourses + notPassedCourses) * 100 : 0;

                // Create Excel package
                using (var package = new ExcelPackage())
                {
                    // Student Summary worksheet
                    var summaryWorksheet = package.Workbook.Worksheets.Add("Student Summary");

                    // Student Information
                    summaryWorksheet.Cells["A1:B1"].Merge = true;
                    summaryWorksheet.Cells["A1"].Value = "Student Information";
                    summaryWorksheet.Cells["A1"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A1"].Style.Font.Size = 14;
                    summaryWorksheet.Cells["A1"].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    summaryWorksheet.Cells["A1"].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    summaryWorksheet.Cells["A1"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    summaryWorksheet.Cells["A1"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B1"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    summaryWorksheet.Cells["A2"].Value = "Student Name:";
                    summaryWorksheet.Cells["B2"].Value = student.FullName ?? student.UserName;
                    summaryWorksheet.Cells["A2"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A2"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B2"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    
                    summaryWorksheet.Cells["A3"].Value = "Email:";
                    summaryWorksheet.Cells["B3"].Value = student.Email;
                    summaryWorksheet.Cells["A3"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A3"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B3"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    
                    summaryWorksheet.Cells["A4"].Value = "Phone:";
                    summaryWorksheet.Cells["B4"].Value = student.PhoneNumber;
                    summaryWorksheet.Cells["A4"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A4"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B4"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    // Overall Statistics
                    summaryWorksheet.Cells["A6:B6"].Merge = true;
                    summaryWorksheet.Cells["A6"].Value = "Overall Statistics";
                    summaryWorksheet.Cells["A6"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A6"].Style.Font.Size = 14;
                    summaryWorksheet.Cells["A6"].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    summaryWorksheet.Cells["A6"].Style.Fill.BackgroundColor.SetColor(Color.LightGreen);
                    summaryWorksheet.Cells["A6"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    summaryWorksheet.Cells["A6"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B6"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    var statsData = new object[,]
                    {
                        { "Total Courses", totalCourses },
                        { "Not Started Courses", notStartedCourses },
                        { "In Progress Courses", inProgressCourses },
                        { "Completed Courses", completedCourses },
                        { "Passed Courses", passedCourses },
                        { "Not Passed Courses", notPassedCourses },
                        { "Pending Courses", pendingCourses },
                        { "Pass Rate (%)", Math.Round(passRate, 1) },
                        { "Overall Average", Math.Round(overallAverage, 1, MidpointRounding.AwayFromZero) },
                        { "Courses with Active Marks", coursesWithMarks }
                    };

                    for (int i = 0; i < statsData.GetLength(0); i++)
                    {
                        summaryWorksheet.Cells[i + 7, 1].Value = statsData[i, 0];
                        summaryWorksheet.Cells[i + 7, 2].Value = statsData[i, 1];
                        summaryWorksheet.Cells[i + 7, 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[i + 7, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        summaryWorksheet.Cells[i + 7, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Filter Information
                    if (courseStatusFilter.HasValue || !string.IsNullOrWhiteSpace(passStatusFilter) || startDate.HasValue || endDate.HasValue || selectedCourseIds.Any())
                    {
                        var filterRow = 18;
                        summaryWorksheet.Cells[filterRow, 1].Value = "Applied Filters";
                        summaryWorksheet.Cells[filterRow, 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[filterRow, 1].Style.Font.Size = 14;
                        summaryWorksheet.Cells[filterRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        summaryWorksheet.Cells[filterRow, 1].Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                        filterRow++;

                        if (courseStatusFilter.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Course Status:";
                            summaryWorksheet.Cells[filterRow, 2].Value = courseStatusFilter switch
                            {
                                0 => "Not Started",
                                1 => "In Progress",
                                2 => "Completed",
                                _ => "Unknown"
                            };
                            filterRow++;
                        }

                        if (!string.IsNullOrWhiteSpace(passStatusFilter))
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Pass Status:";
                            summaryWorksheet.Cells[filterRow, 2].Value = passStatusFilter;
                            filterRow++;
                        }

                        if (startDate.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Start Date:";
                            summaryWorksheet.Cells[filterRow, 2].Value = startDate.Value.ToString("yyyy-MM-dd");
                            filterRow++;
                        }

                        if (endDate.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "End Date:";
                            summaryWorksheet.Cells[filterRow, 2].Value = endDate.Value.ToString("yyyy-MM-dd");
                            filterRow++;
                        }

                        if (selectedCourseIds.Any())
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Selected Courses:";
                            summaryWorksheet.Cells[filterRow, 2].Value = $"{selectedCourseIds.Count} course(s) selected";
                        }
                    }

                    // Courses Overview worksheet
                    var overviewWorksheet = package.Workbook.Worksheets.Add("Courses Overview");

                    var overviewHeaders = new string[]
                    {
                        "Course Name", "Subject", "Teacher", "Start Date", "End Date",
                        "Course Status", "Average", "Status"
                    };

                    for (int i = 0; i < overviewHeaders.Length; i++)
                    {
                        overviewWorksheet.Cells[1, i + 1].Value = overviewHeaders[i];
                        overviewWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        overviewWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        overviewWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        overviewWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    for (int row = 0; row < courseMarkDetails.Count; row++)
                    {
                        var course = courseMarkDetails[row];
                        var excelRow = row + 2;

                        overviewWorksheet.Cells[excelRow, 1].Value = course.CourseName;
                        overviewWorksheet.Cells[excelRow, 2].Value = course.SubjectName;
                        overviewWorksheet.Cells[excelRow, 3].Value = course.TeacherName;
                        overviewWorksheet.Cells[excelRow, 4].Value = course.StartDate.ToString("yyyy-MM-dd");
                        overviewWorksheet.Cells[excelRow, 5].Value = course.EndDate.ToString("yyyy-MM-dd");
                        overviewWorksheet.Cells[excelRow, 6].Value = course.CourseStatusName;
                        overviewWorksheet.Cells[excelRow, 7].Value = FormatAverage(course.Average);
                        overviewWorksheet.Cells[excelRow, 8].Value = course.Status;

                        // Color coding based on status
                        Color statusColor = Color.White;
                        switch (course.Status)
                        {
                            case "PASSED":
                                statusColor = Color.LightGreen;
                                break;
                            case "NOT PASSED":
                                statusColor = Color.LightCoral;
                                break;
                            default:
                                statusColor = Color.LightYellow;
                                break;
                        }

                        for (int col = 1; col <= overviewHeaders.Length; col++)
                        {
                            overviewWorksheet.Cells[excelRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            overviewWorksheet.Cells[excelRow, col].Style.Fill.BackgroundColor.SetColor(statusColor);
                            overviewWorksheet.Cells[excelRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    // Detailed Marks worksheet
                    var detailWorksheet = package.Workbook.Worksheets.Add("Detailed Marks");

                    int currentRow = 1;
                    foreach (var course in courseMarkDetails)
                    {
                        // Course header
                        detailWorksheet.Cells[currentRow, 1, currentRow, 4].Merge = true;
                        detailWorksheet.Cells[currentRow, 1].Value = $"Course: {course.CourseName}";
                        detailWorksheet.Cells[currentRow, 1].Style.Font.Bold = true;
                        detailWorksheet.Cells[currentRow, 1].Style.Font.Size = 12;
                        detailWorksheet.Cells[currentRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        detailWorksheet.Cells[currentRow, 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        detailWorksheet.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        detailWorksheet.Cells[currentRow, 1, currentRow, 4].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        currentRow++;

                        detailWorksheet.Cells[currentRow, 1].Value = $"Subject: {course.SubjectName}";
                        detailWorksheet.Cells[currentRow, 2].Value = $"Teacher: {course.TeacherName}";
                        detailWorksheet.Cells[currentRow, 3].Value = $"Average: {FormatAverage(course.Average)}";
                        detailWorksheet.Cells[currentRow, 4].Value = $"Status: {course.Status}";
                        
                        for (int col = 1; col <= 4; col++)
                        {
                            detailWorksheet.Cells[currentRow, col].Style.Font.Bold = true;
                            detailWorksheet.Cells[currentRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                        currentRow += 2;

                        if (course.HasActiveMarks && course.MarkScores.Count > 0)
                        {
                            // Mark columns headers
                            detailWorksheet.Cells[currentRow, 1, currentRow, 2].Merge = true;
                            detailWorksheet.Cells[currentRow, 1].Value = "Mark Column";
                            detailWorksheet.Cells[currentRow, 3].Value = "Weight (%)";
                            detailWorksheet.Cells[currentRow, 4].Value = "Score";

                            for (int col = 1; col <= 4; col++)
                            {
                                detailWorksheet.Cells[currentRow, col].Style.Font.Bold = true;
                                detailWorksheet.Cells[currentRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                                detailWorksheet.Cells[currentRow, col].Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                                detailWorksheet.Cells[currentRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            }
                            currentRow++;

                            // Mark data
                            foreach (var markScore in course.MarkScores)
                            {
                                detailWorksheet.Cells[currentRow, 1, currentRow, 2].Merge = true;
                                detailWorksheet.Cells[currentRow, 1].Value = markScore.MarkColumnName;
                                detailWorksheet.Cells[currentRow, 3].Value = markScore.Weight;
                                detailWorksheet.Cells[currentRow, 4].Value = markScore.Score?.ToString("F1") ?? "N/A";

                                for (int col = 1; col <= 4; col++)
                                {
                                    detailWorksheet.Cells[currentRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                                }
                                currentRow++;
                            }
                        }
                        else
                        {
                            detailWorksheet.Cells[currentRow, 1, currentRow, 4].Merge = true;
                            detailWorksheet.Cells[currentRow, 1].Value = "No marks available for this course";
                            detailWorksheet.Cells[currentRow, 1].Style.Font.Italic = true;
                            detailWorksheet.Cells[currentRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            detailWorksheet.Cells[currentRow, 1].Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                            detailWorksheet.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                            currentRow++;
                        }

                        currentRow += 2; // Add spacing between courses
                    }

                    // Auto-fit columns for all worksheets
                    summaryWorksheet.Cells[summaryWorksheet.Dimension.Address].AutoFitColumns();
                    overviewWorksheet.Cells[overviewWorksheet.Dimension.Address].AutoFitColumns();
                    detailWorksheet.Cells[detailWorksheet.Dimension.Address].AutoFitColumns();

                    // Generate file
                    var fileContents = package.GetAsByteArray();
                    var studentNameForFile = student.FullName?.Replace(" ", "_") ?? student.UserName?.Replace(" ", "_") ?? "Student";
                    var fileName = $"Student_Mark_Report_{studentNameForFile}_{DateTime.UtcNow.AddHours(7):yyyyMMdd_HHmmss}.xlsx";

                    return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("student-marks-report")]
        [Authorize(Roles = nameof(RoleIds.Student))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> ExportStudentMarksReportToExcel(
            [FromQuery] int? courseStatusFilter = null,
            [FromQuery] string? passStatusFilter = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? selectedCourses = null)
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

                if (!userRoles.Contains(nameof(RoleIds.Student)))
                {
                    return Forbid("Access denied. Only Students can export their mark reports.");
                }

                // Set EPPlus license context
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                // Get student information
                var student = await _userRepository.Query()
                    .FirstOrDefaultAsync(u => u.Id == userId && !u.LockoutEnabled);

                if (student == null)
                    return NotFound(new { error = true, message = "Student not found or is not active" });

                // Parse selected courses filter
                List<long> selectedCourseIds = new List<long>();
                if (!string.IsNullOrWhiteSpace(selectedCourses))
                {
                    var courseIdStrings = selectedCourses.Split(',');
                    foreach (var courseIdString in courseIdStrings)
                    {
                        if (long.TryParse(courseIdString.Trim(), out var courseId))
                        {
                            selectedCourseIds.Add(courseId);
                        }
                    }
                }

                // Build query for enrollments with course details
                var enrollmentsQuery = _enrollmentRepository.Query()
                    .Include(e => e.Course)
                        .ThenInclude(c => c.Subject)
                    .Include(e => e.Course)
                        .ThenInclude(c => c.MainTeacher)
                    .Where(e => e.StudentId == userId && e.IsActive && !e.Course.IsDeleted);

                // Apply course status filter
                if (courseStatusFilter.HasValue)
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => (int)e.Course.Status == courseStatusFilter.Value);
                }

                // Apply date filters
                if (startDate.HasValue)
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => e.Course.EndDate >= startDate.Value);
                }

                if (endDate.HasValue)
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => e.Course.StartDate <= endDate.Value);
                }

                // Apply selected courses filter
                if (selectedCourseIds.Any())
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => selectedCourseIds.Contains(e.CourseId));
                }

                var enrollments = await enrollmentsQuery.ToListAsync();
                var courseIds = enrollments.Select(e => e.CourseId).ToList();

                // Get marks data for all courses
                var marksQuery = _markRepository.Query()
                    .Include(m => m.MarkColumn)
                        .ThenInclude(mc => mc.MarkType)
                    .Include(m => m.Course)
                    .Where(m => m.StudentId == userId && courseIds.Contains(m.CourseId));

                var marks = await marksQuery.ToListAsync();

                // Get all mark columns for the courses
                var markColumns = await _markColumnRepository.Query()
                    .Include(mc => mc.MarkType)
                    .Where(mc => marks.Select(m => m.MarkColumnId).Contains(mc.Id))
                    .ToListAsync();

                // Process course mark details
                var courseMarkDetails = new List<dynamic>();
                int totalCourses = enrollments.Count;
                int notStartedCourses = 0;
                int inProgressCourses = 0;
                int completedCourses = 0;
                int passedCourses = 0;
                int notPassedCourses = 0;
                int pendingCourses = 0;
                double totalAverage = 0;
                int coursesWithMarks = 0;

                foreach (var enrollment in enrollments)
                {
                    var course = enrollment.Course;
                    var courseMarks = marks.Where(m => m.CourseId == course.Id && m.IsActive).ToList();
                    
                    // Calculate course statistics
                    switch ((int)course.Status)
                    {
                        case 0: notStartedCourses++; break;
                        case 1: inProgressCourses++; break;
                        case 2: completedCourses++; break;
                    }

                    // Get mark type for pass percentage
                    var courseMarkColumns = markColumns.Where(mc => courseMarks.Select(m => m.MarkColumnId).Contains(mc.Id)).ToList();
                    var markType = courseMarkColumns.FirstOrDefault()?.MarkType;

                    // Calculate attendance percentage
                    var attendancePercentage = await CalculateAttendancePercentageAsync(userId, course.Id);

                    // Use proper CourseMarkDetail with correct status calculation
                    var markColumnsResponse = courseMarkColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList();
                    var courseMarkDetail = new CourseMarkDetail(course, courseMarks, markColumnsResponse,
                        markType?.PassPercentage, attendancePercentage);

                    bool hasActiveMarks = courseMarkDetail.HasActiveMarks;
                    if (hasActiveMarks)
                    {
                        coursesWithMarks++;
                        if (courseMarkDetail.Average.HasValue)
                        {
                            totalAverage += courseMarkDetail.Average.Value;
                        }
                    }

                    // Count by status
                    switch (courseMarkDetail.Status)
                    {
                        case "PASSED":
                            passedCourses++;
                            break;
                        case "NOT PASSED":
                            notPassedCourses++;
                            break;
                        case "N/A":
                            pendingCourses++;
                            break;
                    }

                    // Apply pass status filter
                    if (!string.IsNullOrWhiteSpace(passStatusFilter) && passStatusFilter != courseMarkDetail.Status)
                        continue;

                    courseMarkDetails.Add(new
                    {
                        CourseId = courseMarkDetail.CourseId,
                        CourseName = courseMarkDetail.CourseName,
                        SubjectName = courseMarkDetail.SubjectName,
                        TeacherName = courseMarkDetail.TeacherName,
                        CourseStatus = courseMarkDetail.CourseStatus,
                        CourseStatusName = courseMarkDetail.CourseStatusName,
                        StartDate = courseMarkDetail.StartDate,
                        EndDate = courseMarkDetail.EndDate,
                        Average = courseMarkDetail.Average,
                        Status = courseMarkDetail.Status,
                        HasActiveMarks = courseMarkDetail.HasActiveMarks,
                        MarkScores = courseMarkDetail.MarkScores.Select(ms => new
                        {
                            MarkColumnId = ms.MarkColumnId,
                            MarkColumnName = ms.MarkColumnName,
                            Weight = ms.Weight,
                            Score = ms.Score
                        }).ToList()
                    });
                }

                // Calculate overall statistics
                double overallAverage = coursesWithMarks > 0 ? totalAverage / coursesWithMarks : 0;
                double passRate = (passedCourses + notPassedCourses) > 0 ? (double)passedCourses / (passedCourses + notPassedCourses) * 100 : 0;

                // Create Excel package
                using (var package = new ExcelPackage())
                {
                    // Student Summary worksheet
                    var summaryWorksheet = package.Workbook.Worksheets.Add("Student Summary");

                    // Student Information
                    summaryWorksheet.Cells["A1:B1"].Merge = true;
                    summaryWorksheet.Cells["A1"].Value = "Student Information";
                    summaryWorksheet.Cells["A1"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A1"].Style.Font.Size = 14;
                    summaryWorksheet.Cells["A1"].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    summaryWorksheet.Cells["A1"].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    summaryWorksheet.Cells["A1"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    summaryWorksheet.Cells["A1"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B1"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    summaryWorksheet.Cells["A2"].Value = "Student Name:";
                    summaryWorksheet.Cells["B2"].Value = student.FullName ?? student.UserName;
                    summaryWorksheet.Cells["A2"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A2"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B2"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    
                    summaryWorksheet.Cells["A3"].Value = "Email:";
                    summaryWorksheet.Cells["B3"].Value = student.Email;
                    summaryWorksheet.Cells["A3"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A3"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B3"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    
                    summaryWorksheet.Cells["A4"].Value = "Phone:";
                    summaryWorksheet.Cells["B4"].Value = student.PhoneNumber;
                    summaryWorksheet.Cells["A4"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A4"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B4"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    // Overall Statistics
                    summaryWorksheet.Cells["A6:B6"].Merge = true;
                    summaryWorksheet.Cells["A6"].Value = "Overall Statistics";
                    summaryWorksheet.Cells["A6"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A6"].Style.Font.Size = 14;
                    summaryWorksheet.Cells["A6"].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    summaryWorksheet.Cells["A6"].Style.Fill.BackgroundColor.SetColor(Color.LightGreen);
                    summaryWorksheet.Cells["A6"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    summaryWorksheet.Cells["A6"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B6"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    var statsData = new object[,]
                    {
                        { "Total Courses", totalCourses },
                        { "Not Started Courses", notStartedCourses },
                        { "In Progress Courses", inProgressCourses },
                        { "Completed Courses", completedCourses },
                        { "Passed Courses", passedCourses },
                        { "Not Passed Courses", notPassedCourses },
                        { "Pending Courses", pendingCourses },
                        { "Pass Rate (%)", Math.Round(passRate, 1) },
                        { "Overall Average", Math.Round(overallAverage, 1, MidpointRounding.AwayFromZero) },
                        { "Courses with Active Marks", coursesWithMarks }
                    };

                    for (int i = 0; i < statsData.GetLength(0); i++)
                    {
                        summaryWorksheet.Cells[i + 7, 1].Value = statsData[i, 0];
                        summaryWorksheet.Cells[i + 7, 2].Value = statsData[i, 1];
                        summaryWorksheet.Cells[i + 7, 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[i + 7, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        summaryWorksheet.Cells[i + 7, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Filter Information
                    if (courseStatusFilter.HasValue || !string.IsNullOrWhiteSpace(passStatusFilter) || startDate.HasValue || endDate.HasValue || selectedCourseIds.Any())
                    {
                        var filterRow = 18;
                        summaryWorksheet.Cells[filterRow, 1].Value = "Applied Filters";
                        summaryWorksheet.Cells[filterRow, 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[filterRow, 1].Style.Font.Size = 14;
                        summaryWorksheet.Cells[filterRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        summaryWorksheet.Cells[filterRow, 1].Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                        filterRow++;

                        if (courseStatusFilter.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Course Status:";
                            summaryWorksheet.Cells[filterRow, 2].Value = courseStatusFilter switch
                            {
                                0 => "Not Started",
                                1 => "In Progress",
                                2 => "Completed",
                                _ => "Unknown"
                            };
                            filterRow++;
                        }

                        if (!string.IsNullOrWhiteSpace(passStatusFilter))
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Pass Status:";
                            summaryWorksheet.Cells[filterRow, 2].Value = passStatusFilter;
                            filterRow++;
                        }

                        if (startDate.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Start Date:";
                            summaryWorksheet.Cells[filterRow, 2].Value = startDate.Value.ToString("yyyy-MM-dd");
                            filterRow++;
                        }

                        if (endDate.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "End Date:";
                            summaryWorksheet.Cells[filterRow, 2].Value = endDate.Value.ToString("yyyy-MM-dd");
                            filterRow++;
                        }

                        if (selectedCourseIds.Any())
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Selected Courses:";
                            summaryWorksheet.Cells[filterRow, 2].Value = $"{selectedCourseIds.Count} course(s) selected";
                        }
                    }

                    // Courses Overview worksheet
                    var overviewWorksheet = package.Workbook.Worksheets.Add("Courses Overview");

                    var overviewHeaders = new string[]
                    {
                        "Course Name", "Subject", "Teacher", "Start Date", "End Date",
                        "Course Status", "Average", "Status"
                    };

                    for (int i = 0; i < overviewHeaders.Length; i++)
                    {
                        overviewWorksheet.Cells[1, i + 1].Value = overviewHeaders[i];
                        overviewWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        overviewWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        overviewWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        overviewWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    for (int row = 0; row < courseMarkDetails.Count; row++)
                    {
                        var course = courseMarkDetails[row];
                        var excelRow = row + 2;

                        overviewWorksheet.Cells[excelRow, 1].Value = course.CourseName;
                        overviewWorksheet.Cells[excelRow, 2].Value = course.SubjectName;
                        overviewWorksheet.Cells[excelRow, 3].Value = course.TeacherName;
                        overviewWorksheet.Cells[excelRow, 4].Value = course.StartDate.ToString("yyyy-MM-dd");
                        overviewWorksheet.Cells[excelRow, 5].Value = course.EndDate.ToString("yyyy-MM-dd");
                        overviewWorksheet.Cells[excelRow, 6].Value = course.CourseStatusName;
                        overviewWorksheet.Cells[excelRow, 7].Value = FormatAverage(course.Average);
                        overviewWorksheet.Cells[excelRow, 8].Value = course.Status;

                        // Color coding based on status
                        Color statusColor = Color.White;
                        switch (course.Status)
                        {
                            case "PASSED":
                                statusColor = Color.LightGreen;
                                break;
                            case "NOT PASSED":
                                statusColor = Color.LightCoral;
                                break;
                            default:
                                statusColor = Color.LightYellow;
                                break;
                        }

                        for (int col = 1; col <= overviewHeaders.Length; col++)
                        {
                            overviewWorksheet.Cells[excelRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            overviewWorksheet.Cells[excelRow, col].Style.Fill.BackgroundColor.SetColor(statusColor);
                            overviewWorksheet.Cells[excelRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    // Detailed Marks worksheet
                    var detailWorksheet = package.Workbook.Worksheets.Add("Detailed Marks");

                    int currentRow = 1;
                    foreach (var course in courseMarkDetails)
                    {
                        // Course header
                        detailWorksheet.Cells[currentRow, 1, currentRow, 4].Merge = true;
                        detailWorksheet.Cells[currentRow, 1].Value = $"Course: {course.CourseName}";
                        detailWorksheet.Cells[currentRow, 1].Style.Font.Bold = true;
                        detailWorksheet.Cells[currentRow, 1].Style.Font.Size = 12;
                        detailWorksheet.Cells[currentRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        detailWorksheet.Cells[currentRow, 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        detailWorksheet.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        detailWorksheet.Cells[currentRow, 1, currentRow, 4].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        currentRow++;

                        detailWorksheet.Cells[currentRow, 1].Value = $"Subject: {course.SubjectName}";
                        detailWorksheet.Cells[currentRow, 2].Value = $"Teacher: {course.TeacherName}";
                        detailWorksheet.Cells[currentRow, 3].Value = $"Average: {FormatAverage(course.Average)}";
                        detailWorksheet.Cells[currentRow, 4].Value = $"Status: {course.Status}";
                        
                        for (int col = 1; col <= 4; col++)
                        {
                            detailWorksheet.Cells[currentRow, col].Style.Font.Bold = true;
                            detailWorksheet.Cells[currentRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                        currentRow += 2;

                        if (course.HasActiveMarks && course.MarkScores.Count > 0)
                        {
                            // Mark columns headers
                            detailWorksheet.Cells[currentRow, 1, currentRow, 2].Merge = true;
                            detailWorksheet.Cells[currentRow, 1].Value = "Mark Column";
                            detailWorksheet.Cells[currentRow, 3].Value = "Weight (%)";
                            detailWorksheet.Cells[currentRow, 4].Value = "Score";

                            for (int col = 1; col <= 4; col++)
                            {
                                detailWorksheet.Cells[currentRow, col].Style.Font.Bold = true;
                                detailWorksheet.Cells[currentRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                                detailWorksheet.Cells[currentRow, col].Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                                detailWorksheet.Cells[currentRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            }
                            currentRow++;

                            // Mark data
                            foreach (var markScore in course.MarkScores)
                            {
                                detailWorksheet.Cells[currentRow, 1, currentRow, 2].Merge = true;
                                detailWorksheet.Cells[currentRow, 1].Value = markScore.MarkColumnName;
                                detailWorksheet.Cells[currentRow, 3].Value = markScore.Weight;
                                detailWorksheet.Cells[currentRow, 4].Value = markScore.Score?.ToString("F1") ?? "N/A";

                                for (int col = 1; col <= 4; col++)
                                {
                                    detailWorksheet.Cells[currentRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                                }
                                currentRow++;
                            }
                        }
                        else
                        {
                            detailWorksheet.Cells[currentRow, 1, currentRow, 4].Merge = true;
                            detailWorksheet.Cells[currentRow, 1].Value = "No marks available for this course";
                            detailWorksheet.Cells[currentRow, 1].Style.Font.Italic = true;
                            detailWorksheet.Cells[currentRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            detailWorksheet.Cells[currentRow, 1].Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                            detailWorksheet.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                            currentRow++;
                        }

                        currentRow += 2; // Add spacing between courses
                    }

                    // Auto-fit columns for all worksheets
                    summaryWorksheet.Cells[summaryWorksheet.Dimension.Address].AutoFitColumns();
                    overviewWorksheet.Cells[overviewWorksheet.Dimension.Address].AutoFitColumns();
                    detailWorksheet.Cells[detailWorksheet.Dimension.Address].AutoFitColumns();

                    // Generate file
                    var fileContents = package.GetAsByteArray();
                    var studentNameForFile = student.FullName?.Replace(" ", "_") ?? student.UserName?.Replace(" ", "_") ?? "Student";
                    var fileName = $"My_Mark_Report_{studentNameForFile}_{DateTime.UtcNow.AddHours(7):yyyyMMdd_HHmmss}.xlsx";

                    return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("parent-student-marks-report/{studentId}")]
        [Authorize(Roles = nameof(RoleIds.Parent))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportParentStudentMarksReportToExcel(
            long studentId,
            [FromQuery] int? courseStatusFilter = null,
            [FromQuery] string? passStatusFilter = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? selectedCourses = null)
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

                if (!userRoles.Contains(nameof(RoleIds.Parent)))
                {
                    return Forbid("Access denied. Only Parents can export their student's mark reports.");
                }

                // Verify parent owns this student
                var parentRecord = await _parentRepository.Query()
                    .Include(p => p.Students)
                    .FirstOrDefaultAsync(p => p.Id == userId);

                if (parentRecord == null)
                    return NotFound(new { error = true, message = "Parent record not found" });

                if (!parentRecord.Students.Any(s => s.Id == studentId))
                {
                    return Forbid("Access denied. You can only export reports for your own students.");
                }

                // Set EPPlus license context
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                // Get student information
                var student = await _userRepository.Query()
                    .FirstOrDefaultAsync(u => u.Id == studentId && !u.LockoutEnabled);

                if (student == null)
                    return NotFound(new { error = true, message = "Student not found or is not active" });

                // Parse selected courses filter
                List<long> selectedCourseIds = new List<long>();
                if (!string.IsNullOrWhiteSpace(selectedCourses))
                {
                    var courseIdStrings = selectedCourses.Split(',');
                    foreach (var courseIdString in courseIdStrings)
                    {
                        if (long.TryParse(courseIdString.Trim(), out var courseId))
                        {
                            selectedCourseIds.Add(courseId);
                        }
                    }
                }

                // Build query for enrollments with course details
                var enrollmentsQuery = _enrollmentRepository.Query()
                    .Include(e => e.Course)
                        .ThenInclude(c => c.Subject)
                    .Include(e => e.Course)
                        .ThenInclude(c => c.MainTeacher)
                    .Where(e => e.StudentId == studentId && e.IsActive && !e.Course.IsDeleted);

                // Apply course status filter
                if (courseStatusFilter.HasValue)
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => (int)e.Course.Status == courseStatusFilter.Value);
                }

                // Apply date filters
                if (startDate.HasValue)
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => e.Course.EndDate >= startDate.Value);
                }

                if (endDate.HasValue)
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => e.Course.StartDate <= endDate.Value);
                }

                // Apply selected courses filter
                if (selectedCourseIds.Any())
                {
                    enrollmentsQuery = enrollmentsQuery.Where(e => selectedCourseIds.Contains(e.CourseId));
                }

                var enrollments = await enrollmentsQuery.ToListAsync();
                var courseIds = enrollments.Select(e => e.CourseId).ToList();

                // Get marks data for all courses
                var marksQuery = _markRepository.Query()
                    .Include(m => m.MarkColumn)
                        .ThenInclude(mc => mc.MarkType)
                    .Include(m => m.Course)
                    .Where(m => m.StudentId == studentId && courseIds.Contains(m.CourseId));

                var marks = await marksQuery.ToListAsync();

                // Get all mark columns for the courses
                var markColumns = await _markColumnRepository.Query()
                    .Include(mc => mc.MarkType)
                    .Where(mc => marks.Select(m => m.MarkColumnId).Contains(mc.Id))
                    .ToListAsync();

                // Process course mark details
                var courseMarkDetails = new List<dynamic>();
                int totalCourses = enrollments.Count;
                int notStartedCourses = 0;
                int inProgressCourses = 0;
                int completedCourses = 0;
                int passedCourses = 0;
                int notPassedCourses = 0;
                int pendingCourses = 0;
                double totalAverage = 0;
                int coursesWithMarks = 0;

                foreach (var enrollment in enrollments)
                {
                    var course = enrollment.Course;
                    var courseMarks = marks.Where(m => m.CourseId == course.Id && m.IsActive).ToList();
                    
                    // Calculate course statistics
                    switch ((int)course.Status)
                    {
                        case 0: notStartedCourses++; break;
                        case 1: inProgressCourses++; break;
                        case 2: completedCourses++; break;
                    }

                    // Get mark type for pass percentage
                    var courseMarkColumns = markColumns.Where(mc => courseMarks.Select(m => m.MarkColumnId).Contains(mc.Id)).ToList();
                    var markType = courseMarkColumns.FirstOrDefault()?.MarkType;

                    // Calculate attendance percentage
                    var attendancePercentage = await CalculateAttendancePercentageAsync(studentId, course.Id);

                    // Use proper CourseMarkDetail with correct status calculation
                    var markColumnsResponse = courseMarkColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList();
                    var courseMarkDetail = new CourseMarkDetail(course, courseMarks, markColumnsResponse,
                        markType?.PassPercentage, attendancePercentage);

                    bool hasActiveMarks = courseMarkDetail.HasActiveMarks;
                    if (hasActiveMarks)
                    {
                        coursesWithMarks++;
                        if (courseMarkDetail.Average.HasValue)
                        {
                            totalAverage += courseMarkDetail.Average.Value;
                        }
                    }

                    // Count by status
                    switch (courseMarkDetail.Status)
                    {
                        case "PASSED":
                            passedCourses++;
                            break;
                        case "NOT PASSED":
                            notPassedCourses++;
                            break;
                        case "N/A":
                            pendingCourses++;
                            break;
                    }

                    // Apply pass status filter
                    if (!string.IsNullOrWhiteSpace(passStatusFilter) && passStatusFilter != courseMarkDetail.Status)
                        continue;

                    courseMarkDetails.Add(new
                    {
                        CourseId = courseMarkDetail.CourseId,
                        CourseName = courseMarkDetail.CourseName,
                        SubjectName = courseMarkDetail.SubjectName,
                        TeacherName = courseMarkDetail.TeacherName,
                        CourseStatus = courseMarkDetail.CourseStatus,
                        CourseStatusName = courseMarkDetail.CourseStatusName,
                        StartDate = courseMarkDetail.StartDate,
                        EndDate = courseMarkDetail.EndDate,
                        Average = courseMarkDetail.Average,
                        Status = courseMarkDetail.Status,
                        HasActiveMarks = courseMarkDetail.HasActiveMarks,
                        MarkScores = courseMarkDetail.MarkScores.Select(ms => new
                        {
                            MarkColumnId = ms.MarkColumnId,
                            MarkColumnName = ms.MarkColumnName,
                            Weight = ms.Weight,
                            Score = ms.Score
                        }).ToList()
                    });
                }

                // Calculate overall statistics
                double overallAverage = coursesWithMarks > 0 ? totalAverage / coursesWithMarks : 0;
                double passRate = (passedCourses + notPassedCourses) > 0 ? (double)passedCourses / (passedCourses + notPassedCourses) * 100 : 0;

                // Create Excel package
                using (var package = new ExcelPackage())
                {
                    // Student Summary worksheet
                    var summaryWorksheet = package.Workbook.Worksheets.Add("Student Summary");

                    // Student Information
                    summaryWorksheet.Cells["A1:B1"].Merge = true;
                    summaryWorksheet.Cells["A1"].Value = "Student Information";
                    summaryWorksheet.Cells["A1"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A1"].Style.Font.Size = 14;
                    summaryWorksheet.Cells["A1"].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    summaryWorksheet.Cells["A1"].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    summaryWorksheet.Cells["A1"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    summaryWorksheet.Cells["A1"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B1"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    summaryWorksheet.Cells["A2"].Value = "Student Name:";
                    summaryWorksheet.Cells["B2"].Value = student.FullName ?? student.UserName;
                    summaryWorksheet.Cells["A2"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A2"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B2"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    
                    summaryWorksheet.Cells["A3"].Value = "Email:";
                    summaryWorksheet.Cells["B3"].Value = student.Email;
                    summaryWorksheet.Cells["A3"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A3"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B3"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    
                    summaryWorksheet.Cells["A4"].Value = "Phone:";
                    summaryWorksheet.Cells["B4"].Value = student.PhoneNumber;
                    summaryWorksheet.Cells["A4"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A4"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B4"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    // Overall Statistics
                    summaryWorksheet.Cells["A6:B6"].Merge = true;
                    summaryWorksheet.Cells["A6"].Value = "Overall Statistics";
                    summaryWorksheet.Cells["A6"].Style.Font.Bold = true;
                    summaryWorksheet.Cells["A6"].Style.Font.Size = 14;
                    summaryWorksheet.Cells["A6"].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    summaryWorksheet.Cells["A6"].Style.Fill.BackgroundColor.SetColor(Color.LightGreen);
                    summaryWorksheet.Cells["A6"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    summaryWorksheet.Cells["A6"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    summaryWorksheet.Cells["B6"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    var statsData = new object[,]
                    {
                        { "Total Courses", totalCourses },
                        { "Not Started Courses", notStartedCourses },
                        { "In Progress Courses", inProgressCourses },
                        { "Completed Courses", completedCourses },
                        { "Passed Courses", passedCourses },
                        { "Not Passed Courses", notPassedCourses },
                        { "Pending Courses", pendingCourses },
                        { "Pass Rate (%)", Math.Round(passRate, 1) },
                        { "Overall Average", Math.Round(overallAverage, 1, MidpointRounding.AwayFromZero) },
                        { "Courses with Active Marks", coursesWithMarks }
                    };

                    for (int i = 0; i < statsData.GetLength(0); i++)
                    {
                        summaryWorksheet.Cells[i + 7, 1].Value = statsData[i, 0];
                        summaryWorksheet.Cells[i + 7, 2].Value = statsData[i, 1];
                        summaryWorksheet.Cells[i + 7, 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[i + 7, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        summaryWorksheet.Cells[i + 7, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Filter Information
                    if (courseStatusFilter.HasValue || !string.IsNullOrWhiteSpace(passStatusFilter) || startDate.HasValue || endDate.HasValue || selectedCourseIds.Any())
                    {
                        var filterRow = 18;
                        summaryWorksheet.Cells[filterRow, 1].Value = "Applied Filters";
                        summaryWorksheet.Cells[filterRow, 1].Style.Font.Bold = true;
                        summaryWorksheet.Cells[filterRow, 1].Style.Font.Size = 14;
                        summaryWorksheet.Cells[filterRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        summaryWorksheet.Cells[filterRow, 1].Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                        filterRow++;

                        if (courseStatusFilter.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Course Status:";
                            summaryWorksheet.Cells[filterRow, 2].Value = courseStatusFilter switch
                            {
                                0 => "Not Started",
                                1 => "In Progress",
                                2 => "Completed",
                                _ => "Unknown"
                            };
                            filterRow++;
                        }

                        if (!string.IsNullOrWhiteSpace(passStatusFilter))
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Pass Status:";
                            summaryWorksheet.Cells[filterRow, 2].Value = passStatusFilter;
                            filterRow++;
                        }

                        if (startDate.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Start Date:";
                            summaryWorksheet.Cells[filterRow, 2].Value = startDate.Value.ToString("yyyy-MM-dd");
                            filterRow++;
                        }

                        if (endDate.HasValue)
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "End Date:";
                            summaryWorksheet.Cells[filterRow, 2].Value = endDate.Value.ToString("yyyy-MM-dd");
                            filterRow++;
                        }

                        if (selectedCourseIds.Any())
                        {
                            summaryWorksheet.Cells[filterRow, 1].Value = "Selected Courses:";
                            summaryWorksheet.Cells[filterRow, 2].Value = $"{selectedCourseIds.Count} course(s) selected";
                        }
                    }

                    // Courses Overview worksheet
                    var overviewWorksheet = package.Workbook.Worksheets.Add("Courses Overview");

                    var overviewHeaders = new string[]
                    {
                        "Course Name", "Subject", "Teacher", "Start Date", "End Date",
                        "Course Status", "Average", "Status"
                    };

                    for (int i = 0; i < overviewHeaders.Length; i++)
                    {
                        overviewWorksheet.Cells[1, i + 1].Value = overviewHeaders[i];
                        overviewWorksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        overviewWorksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        overviewWorksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        overviewWorksheet.Cells[1, i + 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    for (int row = 0; row < courseMarkDetails.Count; row++)
                    {
                        var course = courseMarkDetails[row];
                        var excelRow = row + 2;

                        overviewWorksheet.Cells[excelRow, 1].Value = course.CourseName;
                        overviewWorksheet.Cells[excelRow, 2].Value = course.SubjectName;
                        overviewWorksheet.Cells[excelRow, 3].Value = course.TeacherName;
                        overviewWorksheet.Cells[excelRow, 4].Value = course.StartDate.ToString("yyyy-MM-dd");
                        overviewWorksheet.Cells[excelRow, 5].Value = course.EndDate.ToString("yyyy-MM-dd");
                        overviewWorksheet.Cells[excelRow, 6].Value = course.CourseStatusName;
                        overviewWorksheet.Cells[excelRow, 7].Value = FormatAverage(course.Average);
                        overviewWorksheet.Cells[excelRow, 8].Value = course.Status;

                        // Color coding based on status
                        Color statusColor = Color.White;
                        switch (course.Status)
                        {
                            case "PASSED":
                                statusColor = Color.LightGreen;
                                break;
                            case "NOT PASSED":
                                statusColor = Color.LightCoral;
                                break;
                            default:
                                statusColor = Color.LightYellow;
                                break;
                        }

                        for (int col = 1; col <= overviewHeaders.Length; col++)
                        {
                            overviewWorksheet.Cells[excelRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            overviewWorksheet.Cells[excelRow, col].Style.Fill.BackgroundColor.SetColor(statusColor);
                            overviewWorksheet.Cells[excelRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                    }

                    // Detailed Marks worksheet
                    var detailWorksheet = package.Workbook.Worksheets.Add("Detailed Marks");

                    int currentRow = 1;
                    foreach (var course in courseMarkDetails)
                    {
                        // Course header
                        detailWorksheet.Cells[currentRow, 1, currentRow, 4].Merge = true;
                        detailWorksheet.Cells[currentRow, 1].Value = $"Course: {course.CourseName}";
                        detailWorksheet.Cells[currentRow, 1].Style.Font.Bold = true;
                        detailWorksheet.Cells[currentRow, 1].Style.Font.Size = 12;
                        detailWorksheet.Cells[currentRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        detailWorksheet.Cells[currentRow, 1].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        detailWorksheet.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        detailWorksheet.Cells[currentRow, 1, currentRow, 4].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        currentRow++;

                        detailWorksheet.Cells[currentRow, 1].Value = $"Subject: {course.SubjectName}";
                        detailWorksheet.Cells[currentRow, 2].Value = $"Teacher: {course.TeacherName}";
                        detailWorksheet.Cells[currentRow, 3].Value = $"Average: {FormatAverage(course.Average)}";
                        detailWorksheet.Cells[currentRow, 4].Value = $"Status: {course.Status}";
                        
                        for (int col = 1; col <= 4; col++)
                        {
                            detailWorksheet.Cells[currentRow, col].Style.Font.Bold = true;
                            detailWorksheet.Cells[currentRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        }
                        currentRow += 2;

                        if (course.HasActiveMarks && course.MarkScores.Count > 0)
                        {
                            // Mark columns headers
                            detailWorksheet.Cells[currentRow, 1, currentRow, 2].Merge = true;
                            detailWorksheet.Cells[currentRow, 1].Value = "Mark Column";
                            detailWorksheet.Cells[currentRow, 3].Value = "Weight (%)";
                            detailWorksheet.Cells[currentRow, 4].Value = "Score";

                            for (int col = 1; col <= 4; col++)
                            {
                                detailWorksheet.Cells[currentRow, col].Style.Font.Bold = true;
                                detailWorksheet.Cells[currentRow, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
                                detailWorksheet.Cells[currentRow, col].Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                                detailWorksheet.Cells[currentRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                            }
                            currentRow++;

                            // Mark data
                            foreach (var markScore in course.MarkScores)
                            {
                                detailWorksheet.Cells[currentRow, 1, currentRow, 2].Merge = true;
                                detailWorksheet.Cells[currentRow, 1].Value = markScore.MarkColumnName;
                                detailWorksheet.Cells[currentRow, 3].Value = markScore.Weight;
                                detailWorksheet.Cells[currentRow, 4].Value = markScore.Score?.ToString("F1") ?? "N/A";

                                for (int col = 1; col <= 4; col++)
                                {
                                    detailWorksheet.Cells[currentRow, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                                }
                                currentRow++;
                            }
                        }
                        else
                        {
                            detailWorksheet.Cells[currentRow, 1, currentRow, 4].Merge = true;
                            detailWorksheet.Cells[currentRow, 1].Value = "No marks available for this course";
                            detailWorksheet.Cells[currentRow, 1].Style.Font.Italic = true;
                            detailWorksheet.Cells[currentRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                            detailWorksheet.Cells[currentRow, 1].Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                            detailWorksheet.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                            currentRow++;
                        }

                        currentRow += 2; // Add spacing between courses
                    }

                    // Auto-fit columns for all worksheets
                    summaryWorksheet.Cells[summaryWorksheet.Dimension.Address].AutoFitColumns();
                    overviewWorksheet.Cells[overviewWorksheet.Dimension.Address].AutoFitColumns();
                    detailWorksheet.Cells[detailWorksheet.Dimension.Address].AutoFitColumns();

                    // Generate file
                    var fileContents = package.GetAsByteArray();
                    var studentNameForFile = student.FullName?.Replace(" ", "_") ?? student.UserName?.Replace(" ", "_") ?? "Student";
                    var fileName = $"Student_Mark_Report_{studentNameForFile}_{DateTime.UtcNow.AddHours(7):yyyyMMdd_HHmmss}.xlsx";

                    return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        private async Task<double?> CalculateAttendancePercentageAsync(long studentId, long courseId)
        {
            var currentDateTime = DateTime.Now;

            var schedules = await _scheduleRepository.Query()
                .Where(s => s.CourseId == courseId)
                .Select(s => new { s.ClassDate, s.StartTime })
                .ToListAsync();

            var pastSchedules = schedules
                .Where(s => currentDateTime >= s.ClassDate.Add(s.StartTime))
                .Count();

            if (pastSchedules == 0)
                return null;

            var attendedCount = await _stRepository.Query()
                .Where(sa => sa.StudentId == studentId &&
                           sa.Schedule.CourseId == courseId &&
                           sa.IsPresent)
                .CountAsync();

            return Math.Round((double)attendedCount / pastSchedules * 100, 2);
        }

        private static string FormatAverage(double? average)
        {
            return average.HasValue ? Math.Round(average.Value, 1, MidpointRounding.AwayFromZero).ToString("F1") : "N/A";
        }

        /// <summary>
        /// Export Academic course marks to Excel
        /// </summary>
        [HttpGet("academic-course-marks/{courseId}")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportAcademicCourseMarksToExcel(long courseId)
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

                if (!userRoles.Contains(nameof(RoleIds.Academic)))
                {
                    return Forbid("Access denied. Only Academic Managers can export course marks.");
                }

                // Set EPPlus license context
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                // Get course information (Academic can access any course)
                var course = await _courseRepository.Query()
                    .Include(c => c.Subject)
                    .Include(c => c.MainTeacher)
                    .FirstOrDefaultAsync(c => c.Id == courseId && c.IsActive);

                if (course == null)
                    return NotFound(new { error = true, message = "Course not found or is not accessible" });

                // Get mark type for this course's subject
                var markType = await _markColumnRepository.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                    .Select(mc => mc.MarkType)
                    .FirstOrDefaultAsync();

                // Get mark columns for this course's mark type
                var markColumns = await _markColumnRepository.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                    .OrderBy(mc => mc.DisplayOrder)
                    .ToListAsync();

                // Get all students enrolled in this course via Enrollment
                var students = await _enrollmentRepository.Query()
                    .Where(e => e.CourseId == courseId && e.IsActive)
                    .Select(e => e.Student)
                    .Where(s => s.IsActive)
                    .ToListAsync();

                // Get all marks for this course
                var marks = await _markRepository.Query()
                    .Include(m => m.Student)
                    .Include(m => m.MarkColumn)
                    .Where(m => m.CourseId == courseId)
                    .ToListAsync();

                // Create student responses with attendance and pass status
                var studentData = new List<dynamic>();
                foreach (var student in students)
                {
                    var studentMarks = marks.Where(m => m.StudentId == student.Id).ToList();
                    var attendancePercentage = await CalculateAttendancePercentageAsync(student.Id, courseId);

                    var studentDetail = new StudentMarkDetailResponse(student, studentMarks,
                        markColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList(),
                        markType?.PassPercentage, attendancePercentage);

                    // Create dynamic object for Excel export
                    var studentRow = new
                    {
                        StudentName = studentDetail.StudentName,
                        StudentCode = studentDetail.StudentCode,
                        Email = studentDetail.Email,
                        MarkScores = studentDetail.MarkScores.ToDictionary(ms => $"Column_{ms.MarkColumnId}", ms => ms.Score),
                        Average = studentDetail.Average,
                        Status = studentDetail.Status
                    };

                    studentData.Add(studentRow);
                }

                // Create Excel package
                using (var package = new ExcelPackage())
                {
                    var worksheet = package.Workbook.Worksheets.Add("Course Marks");

                    // Course Information Header
                    worksheet.Cells["A1:G1"].Merge = true;
                    worksheet.Cells["A1"].Value = "Course Marks Report";
                    worksheet.Cells["A1"].Style.Font.Bold = true;
                    worksheet.Cells["A1"].Style.Font.Size = 16;
                    worksheet.Cells["A1"].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells["A1"].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    worksheet.Cells["A1"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    worksheet.Cells["A1"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    worksheet.Cells["A2"].Value = "Course:";
                    worksheet.Cells["B2"].Value = course.Name;
                    worksheet.Cells["A3"].Value = "Subject:";
                    worksheet.Cells["B3"].Value = course.Subject?.Name ?? "";
                    worksheet.Cells["A4"].Value = "Teacher:";
                    worksheet.Cells["B4"].Value = course.MainTeacher?.FullName ?? "";
                    worksheet.Cells["A5"].Value = "Mark Type:";
                    worksheet.Cells["B5"].Value = markType?.Name ?? "";

                    // Style header info
                    for (int row = 2; row <= 5; row++)
                    {
                        worksheet.Cells[row, 1].Style.Font.Bold = true;
                        worksheet.Cells[row, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        worksheet.Cells[row, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Data table starts at row 7
                    int currentRow = 7;

                    // Headers
                    worksheet.Cells[currentRow, 1].Value = "Student Name";
                    worksheet.Cells[currentRow, 2].Value = "Student Code";
                    worksheet.Cells[currentRow, 3].Value = "Email";

                    int col = 4;
                    foreach (var markColumn in markColumns)
                    {
                        worksheet.Cells[currentRow, col].Value = $"{markColumn.Name}\n(Weight: {markColumn.Weight}% | Max: {markColumn.MaxScore})";
                        worksheet.Cells[currentRow, col].Style.WrapText = true;
                        col++;
                    }

                    worksheet.Cells[currentRow, col].Value = "Average";
                    worksheet.Cells[currentRow, col + 1].Value = "Status";

                    // Style headers
                    var headerRange = worksheet.Cells[currentRow, 1, currentRow, col + 1];
                    headerRange.Style.Font.Bold = true;
                    headerRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    headerRange.Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                    headerRange.Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    headerRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

                    currentRow++;

                    // Data rows
                    foreach (var student in studentData)
                    {
                        worksheet.Cells[currentRow, 1].Value = student.StudentName;
                        worksheet.Cells[currentRow, 2].Value = student.StudentCode;
                        worksheet.Cells[currentRow, 3].Value = student.Email;

                        col = 4;
                        foreach (var markColumn in markColumns)
                        {
                            var scoreKey = $"Column_{markColumn.Id}";
                            if (student.MarkScores.ContainsKey(scoreKey) && student.MarkScores[scoreKey] != null)
                            {
                                worksheet.Cells[currentRow, col].Value = student.MarkScores[scoreKey];
                            }
                            else
                            {
                                worksheet.Cells[currentRow, col].Value = "-";
                            }
                            col++;
                        }

                        worksheet.Cells[currentRow, col].Value = FormatAverage(student.Average) != "N/A" ? FormatAverage(student.Average) : "-";
                        worksheet.Cells[currentRow, col + 1].Value = student.Status;

                        // Style data row
                        var dataRange = worksheet.Cells[currentRow, 1, currentRow, col + 1];
                        dataRange.Style.Border.BorderAround(ExcelBorderStyle.Thin);

                        // Color code status
                        var statusCell = worksheet.Cells[currentRow, col + 1];
                        switch (student.Status)
                        {
                            case "PASSED":
                                statusCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                                statusCell.Style.Fill.BackgroundColor.SetColor(Color.LightGreen);
                                break;
                            case "NOT PASSED":
                                statusCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                                statusCell.Style.Fill.BackgroundColor.SetColor(Color.LightCoral);
                                break;
                            default:
                                statusCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                                statusCell.Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                                break;
                        }

                        currentRow++;
                    }

                    // Auto-fit columns
                    worksheet.Cells.AutoFitColumns();

                    // Generate file name
                    var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    var fileName = $"Academic_Course_Marks_{course.Name}_{timestamp}.xlsx";

                    // Return file
                    var fileContents = package.GetAsByteArray();
                    return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = "An error occurred while exporting course marks", details = ex.Message });
            }
        }

        /// <summary>
        /// Export Teacher course marks to Excel
        /// </summary>
        [HttpGet("teacher-course-marks/{courseId}")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportTeacherCourseMarksToExcel(long courseId)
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

                if (!userRoles.Contains(nameof(RoleIds.Teacher)))
                {
                    return Forbid("Access denied. Only Teachers can export their course marks.");
                }

                // Set EPPlus license context
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                // Get teacher ID
                var teacherId = userId;

                // Verify teacher owns this course
                var course = await _courseRepository.Query()
                    .Include(c => c.Subject)
                    .Include(c => c.MainTeacher)
                    .FirstOrDefaultAsync(c => c.Id == courseId && c.IsActive && c.MainTeacherId == teacherId);

                if (course == null)
                    return NotFound(new { error = true, message = "Course not found or you don't have permission to access it" });

                // Get mark type for this course's subject
                var markType = await _markColumnRepository.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                    .Select(mc => mc.MarkType)
                    .FirstOrDefaultAsync();

                // Get mark columns for this course's mark type
                var markColumns = await _markColumnRepository.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                    .OrderBy(mc => mc.DisplayOrder)
                    .ToListAsync();

                // Get all students enrolled in this course via Enrollment
                var students = await _enrollmentRepository.Query()
                    .Where(e => e.CourseId == courseId && e.IsActive)
                    .Select(e => e.Student)
                    .Where(s => s.IsActive)
                    .ToListAsync();

                // Get all marks for this course
                var marks = await _markRepository.Query()
                    .Include(m => m.Student)
                    .Include(m => m.MarkColumn)
                    .Where(m => m.CourseId == courseId)
                    .ToListAsync();

                // Create student responses with attendance and pass status
                var studentData = new List<dynamic>();
                foreach (var student in students)
                {
                    var studentMarks = marks.Where(m => m.StudentId == student.Id).ToList();
                    var attendancePercentage = await CalculateAttendancePercentageAsync(student.Id, courseId);

                    var studentDetail = new StudentMarkDetailResponse(student, studentMarks,
                        markColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList(),
                        markType?.PassPercentage, attendancePercentage);

                    // Create dynamic object for Excel export
                    var studentRow = new
                    {
                        StudentName = studentDetail.StudentName,
                        StudentCode = studentDetail.StudentCode,
                        Email = studentDetail.Email,
                        MarkScores = studentDetail.MarkScores.ToDictionary(ms => $"Column_{ms.MarkColumnId}", ms => ms.Score),
                        Average = studentDetail.Average,
                        Status = studentDetail.Status
                    };

                    studentData.Add(studentRow);
                }

                // Create Excel package
                using (var package = new ExcelPackage())
                {
                    var worksheet = package.Workbook.Worksheets.Add("Course Marks");

                    // Course Information Header
                    worksheet.Cells["A1:G1"].Merge = true;
                    worksheet.Cells["A1"].Value = "Course Marks Report";
                    worksheet.Cells["A1"].Style.Font.Bold = true;
                    worksheet.Cells["A1"].Style.Font.Size = 16;
                    worksheet.Cells["A1"].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells["A1"].Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    worksheet.Cells["A1"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    worksheet.Cells["A1"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                    worksheet.Cells["A2"].Value = "Course:";
                    worksheet.Cells["B2"].Value = course.Name;
                    worksheet.Cells["A3"].Value = "Subject:";
                    worksheet.Cells["B3"].Value = course.Subject?.Name ?? "";
                    worksheet.Cells["A4"].Value = "Teacher:";
                    worksheet.Cells["B4"].Value = course.MainTeacher?.FullName ?? "";
                    worksheet.Cells["A5"].Value = "Mark Type:";
                    worksheet.Cells["B5"].Value = markType?.Name ?? "";

                    // Style header info
                    for (int row = 2; row <= 5; row++)
                    {
                        worksheet.Cells[row, 1].Style.Font.Bold = true;
                        worksheet.Cells[row, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                        worksheet.Cells[row, 2].Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    }

                    // Data table starts at row 7
                    int currentRow = 7;

                    // Headers
                    worksheet.Cells[currentRow, 1].Value = "Student Name";
                    worksheet.Cells[currentRow, 2].Value = "Student Code";
                    worksheet.Cells[currentRow, 3].Value = "Email";

                    int col = 4;
                    foreach (var markColumn in markColumns)
                    {
                        worksheet.Cells[currentRow, col].Value = $"{markColumn.Name}\n(Weight: {markColumn.Weight}% | Max: {markColumn.MaxScore})";
                        worksheet.Cells[currentRow, col].Style.WrapText = true;
                        col++;
                    }

                    worksheet.Cells[currentRow, col].Value = "Average";
                    worksheet.Cells[currentRow, col + 1].Value = "Status";

                    // Style headers
                    var headerRange = worksheet.Cells[currentRow, 1, currentRow, col + 1];
                    headerRange.Style.Font.Bold = true;
                    headerRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    headerRange.Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                    headerRange.Style.Border.BorderAround(ExcelBorderStyle.Thin);
                    headerRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

                    currentRow++;

                    // Data rows
                    foreach (var student in studentData)
                    {
                        worksheet.Cells[currentRow, 1].Value = student.StudentName;
                        worksheet.Cells[currentRow, 2].Value = student.StudentCode;
                        worksheet.Cells[currentRow, 3].Value = student.Email;

                        col = 4;
                        foreach (var markColumn in markColumns)
                        {
                            var scoreKey = $"Column_{markColumn.Id}";
                            if (student.MarkScores.ContainsKey(scoreKey) && student.MarkScores[scoreKey] != null)
                            {
                                worksheet.Cells[currentRow, col].Value = student.MarkScores[scoreKey];
                            }
                            else
                            {
                                worksheet.Cells[currentRow, col].Value = "-";
                            }
                            col++;
                        }

                        worksheet.Cells[currentRow, col].Value = FormatAverage(student.Average) != "N/A" ? FormatAverage(student.Average) : "-";
                        worksheet.Cells[currentRow, col + 1].Value = student.Status;

                        // Style data row
                        var dataRange = worksheet.Cells[currentRow, 1, currentRow, col + 1];
                        dataRange.Style.Border.BorderAround(ExcelBorderStyle.Thin);

                        // Color code status
                        var statusCell = worksheet.Cells[currentRow, col + 1];
                        switch (student.Status)
                        {
                            case "PASSED":
                                statusCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                                statusCell.Style.Fill.BackgroundColor.SetColor(Color.LightGreen);
                                break;
                            case "NOT PASSED":
                                statusCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                                statusCell.Style.Fill.BackgroundColor.SetColor(Color.LightCoral);
                                break;
                            default:
                                statusCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                                statusCell.Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                                break;
                        }

                        currentRow++;
                    }

                    // Auto-fit columns
                    worksheet.Cells.AutoFitColumns();

                    // Generate file name
                    var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    var fileName = $"Teacher_Course_Marks_{course.Name}_{timestamp}.xlsx";

                    // Return file
                    var fileContents = package.GetAsByteArray();
                    return File(fileContents, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = "An error occurred while exporting course marks", details = ex.Message });
            }
        }

    }
}
