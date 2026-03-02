using AIECMSApi.DTOs.Requests.Teachers;
using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.DTOs.Responses.Academic;
using AIECMSApi.DTOs.Responses.Teachers;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using AIECMSApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Routing.Controllers;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using OverallStatistics = AIECMSApi.DTOs.Responses.Academic.OverallStatistics;
using TeachersAttendanceSummaryResponse = AIECMSApi.DTOs.Responses.Academic.TeachersAttendanceSummaryResponse;
using TeacherSummary = AIECMSApi.DTOs.Responses.Academic.TeacherSummary;

namespace AIECMSApi.Controllers.Academic
{
    [Route("api/[controller]")]
    [ApiController]
    public class AttendancesController : BaseController<TeacherAttendance>
    {
        private readonly UserManager<User> _userManager;
        private readonly IRepository<FaceData> _faceDataRepository;
        private readonly IRepository<TeacherAttendance> _taRepository;
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<Room> _roomRepository;
        private readonly IConfiguration _configuration;
        private readonly IAttendanceCodeService _attendanceCodeService;
        private readonly IRepository<Student> _studentRepository;
        private readonly IRepository<Enrollment> _enrollmentRepository;
        private readonly IRepository<StudentAttendance> _studentAttendanceRepository;
        private readonly INotificationService _notificationService;

        public AttendancesController(
            UserManager<User> userManager,
            IRepository<FaceData> faceDataRepository,
            IRepository<TeacherAttendance> taRepository,
            IRepository<Schedule> scheduleRepository,
            IRepository<Room> roomRepository,
            IConfiguration configuration,
            IAttendanceCodeService attendanceCodeService,
            IRepository<Student> studentRepository,
            IRepository<Enrollment> enrollmentRepository,
            IRepository<StudentAttendance> studentAttendanceRepository,
            INotificationService notificationService,
            ICurrentUser currentUser) : base(taRepository, currentUser)
        {
            _userManager = userManager;
            _faceDataRepository = faceDataRepository;
            _taRepository = taRepository;
            _scheduleRepository = scheduleRepository;
            _roomRepository = roomRepository;
            _configuration = configuration;
            _attendanceCodeService = attendanceCodeService;
            _studentRepository = studentRepository;
            _enrollmentRepository = enrollmentRepository;
            _studentAttendanceRepository = studentAttendanceRepository;
            _notificationService = notificationService;
        }

        /// <summary>
        /// Determines the effective teacher ID for a schedule. 
        /// If a sub teacher is assigned, they are responsible for attendance.
        /// Otherwise, the primary teacher is responsible.
        /// </summary>
        /// <param name="schedule">The schedule to check</param>
        /// <returns>The ID of the teacher responsible for attendance</returns>
        private static long GetEffectiveTeacherId(Schedule schedule)
        {
            return schedule.SubTeacherId ?? schedule.TeacherId;
        }

        /// <summary>
        /// Checks if the given teacher ID is authorized to take attendance for the schedule.
        /// A teacher is authorized if they are either the primary teacher (when no sub teacher assigned)
        /// or the sub teacher (when assigned).
        /// </summary>
        /// <param name="schedule">The schedule to check</param>
        /// <param name="teacherId">The teacher ID to verify</param>
        /// <returns>True if the teacher is authorized for attendance</returns>
        private static bool IsTeacherAuthorizedForAttendance(Schedule schedule, long teacherId)
        {
            return GetEffectiveTeacherId(schedule) == teacherId;
        }

        [HttpPost("validate-code")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(ValidateCodeResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> ValidateCode([FromBody] ValidateAttendanceCodeRequest request)
        {
            try
            {
                var teacherIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(teacherIdClaim) || !long.TryParse(teacherIdClaim, out var teacherId))
                    return Unauthorized(new { error = true, message = "Invalid teacher authentication" });

                if (string.IsNullOrEmpty(request.AttendanceCode))
                    return BadRequest(new { error = true, message = "Attendance code is required" });

                // Find room by attendance code
                var room = await _roomRepository.Query()
                    .FirstOrDefaultAsync(r => r.AttendanceCode == request.AttendanceCode && !r.IsDeleted && r.IsActive);
                
                if (room == null)
                    return NotFound(new { error = true, message = "Invalid or expired attendance code" });

                var today = DateTime.Today;
                var now = DateTime.UtcNow.AddHours(7);

                // Get all schedules for this teacher at this room today
                var schedules = await _scheduleRepository.Query()
                    .Include(s => s.Course)
                    .Where(s => s.TeacherId == teacherId && 
                               s.RoomId == room.Id && 
                               s.ClassDate.Date == today && 
                               s.IsActive && 
                               !s.IsDeleted)
                    .OrderBy(s => s.StartTime)
                    .ToListAsync();

                if (!schedules.Any())
                    return NotFound(new { error = true, message = "No schedules found for this teacher at this room today" });

                // Get all teacher attendances for these schedules
                var scheduleIds = schedules.Select(s => s.Id).ToList();
                var attendances = await _taRepository.Query()
                    .Where(ta => ta.TeacherId == teacherId && scheduleIds.Contains(ta.ScheduleId))
                    .ToListAsync();

                // Find current schedule (within 10 minutes of start time)
                Schedule? currentSchedule = null;
                foreach (var schedule in schedules)
                {
                    var startDateTime = schedule.ClassDate.Date + schedule.StartTime;
                    var timeDiff = Math.Abs((now - startDateTime).TotalMinutes);
                    
                    if (timeDiff <= 10)
                    {
                        currentSchedule = schedule;
                        break;
                    }
                }

                // Prepare response
                var response = new ValidateCodeResponse
                {
                    IsValid = true,
                    Message = "Code validated successfully",
                    RoomId = room.Id,
                    RoomName = room.Name,
                    CurrentSchedule = currentSchedule != null ? new ScheduleInfo
                    {
                        ScheduleId = currentSchedule.Id,
                        CourseId = currentSchedule.CourseId,
                        CourseName = currentSchedule.Course?.Name ?? "Unknown Course",
                        StartTime = currentSchedule.StartTime,
                        EndTime = currentSchedule.EndTime,
                        AttendanceStatus = attendances.FirstOrDefault(a => a.ScheduleId == currentSchedule.Id)?.Status
                    } : null,
                    RelatedSchedules = schedules
                        .Where(s => currentSchedule == null || s.Id != currentSchedule.Id)
                        .Select(s => new ScheduleInfo
                        {
                            ScheduleId = s.Id,
                            CourseId = s.CourseId,
                            CourseName = s.Course?.Name ?? "Unknown Course",
                            StartTime = s.StartTime,
                            EndTime = s.EndTime,
                            AttendanceStatus = attendances.FirstOrDefault(a => a.ScheduleId == s.Id)?.Status
                        }).ToList()
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        private async Task<(bool isValid, string? errorMessage, User? teacher, FaceData? teacherFaceData, Room? room, Schedule? schedule)> ValidateTeacherAttendanceRequest(long teacherId, TeacherAttendanceRequest request)
        {
            var teacher = await _userManager.FindByIdAsync(teacherId.ToString());
            if (teacher == null)
                return (false, "Teacher not found", null, null, null, null);
            if (string.IsNullOrEmpty(request.ImageBase64))
                return (false, "Image is required for attendance", null, null, null, null);
            if (string.IsNullOrEmpty(request.AttendanceCode))
                return (false, "Attendance code is required", null, null, null, null);
            if (request.ScheduleId <= 0)
                return (false, "ScheduleId is required", null, null, null, null);

            // Find the schedule by provided ScheduleId and verify teacher authorization
            var schedule = await _scheduleRepository.Query()
                .Where(s => s.Id == request.ScheduleId && s.IsActive && !s.IsDeleted)
                .FirstOrDefaultAsync();
            if (schedule == null)
                return (false, "No schedule found for the provided ScheduleId.", teacher, null, null, null);

            // Check if the teacher is authorized to take attendance for this schedule
            if (!IsTeacherAuthorizedForAttendance(schedule, teacherId))
                return (false, "You are not authorized to take attendance for this schedule. Please check if a substitute teacher has been assigned.", teacher, null, null, schedule);
            var room = await _roomRepository.Query().FirstOrDefaultAsync(r => r.Id == schedule.RoomId && !r.IsDeleted);
            if (room == null)
                return (false, "Room not found for the schedule.", teacher, null, null, null);
            var isCodeValid = _attendanceCodeService.ValidateAttendanceCode(request.AttendanceCode, room);
            if (!isCodeValid)
                return (false, "Invalid or expired attendance code for this room.", teacher, null, room, schedule);
            var teacherFaceData = await _faceDataRepository.Query().FirstOrDefaultAsync(f => f.UserId == teacherId);
            if (teacherFaceData == null || string.IsNullOrEmpty(teacherFaceData.EmbeddingFrontal))
                return (false, "Teacher has not registered face data. Please register face first.", teacher, null, room, schedule);
            return (true, null, teacher, teacherFaceData, room, schedule);
        }

        [HttpPost("teacher-attendance")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(List<TeacherAttendanceResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> TeacherAttendance([FromBody] TeacherAttendanceRequest request)
        {
            try
            {
                var teacherIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(teacherIdClaim) || !long.TryParse(teacherIdClaim, out var teacherId))
                    return Unauthorized(new { error = true, message = "Invalid teacher authentication" });

                // Validate request and get teacher/face/room/schedule data
                var (isValid, errorMessage, teacher, teacherFaceData, room, schedule) = await ValidateTeacherAttendanceRequest(teacherId, request);
                if (!isValid)
                    return BadRequest(new { error = true, message = errorMessage });

                var today = DateTime.Today;
                var now = DateTime.UtcNow.AddHours(7);
                if (schedule == null || room == null)
                    return NotFound(new { error = true, message = "No valid schedule or room found for attendance." });

                var responses = new List<TeacherAttendanceResponse>();
                var ta = await _taRepository.Query().FirstOrDefaultAsync(x => x.TeacherId == teacherId && x.ScheduleId == schedule.Id);
                bool isNew = false;

                // Check if teacher has already taken attendance for this schedule
                if (ta != null && !string.IsNullOrEmpty(ta.Status) && ta.Status != "NotYet")
                {
                    return BadRequest(new { error = true, message = $"Attendance already taken for this schedule. Current status: {ta.Status}" });
                }

                // Create new attendance record if it doesn't exist
                if (ta == null)
                {
                    ta = new TeacherAttendance
                    {
                        TeacherId = teacherId,
                        ScheduleId = schedule.Id,
                        CreatedAt = now,
                        Status = "NotYet",
                        IsPresent = false
                    };
                    isNew = true;
                }

                var attendanceEmbedding = await ExtractEmbeddingFromImage(request.ImageBase64);
                if (attendanceEmbedding == null)
                {
                    responses.Add(new TeacherAttendanceResponse
                    {
                        Success = false,
                        Message = "Failed to extract face from attendance image. Please ensure your face is clearly visible.",
                        TeacherId = teacherId,
                        TeacherName = teacher?.FullName ?? "Unknown",
                        AttendanceDate = today,
                        AttendanceTime = ta.CheckInTime,
                        SimilarityScore = 0,
                        Threshold = 0.6f,
                        IsMatch = false,
                        AttendanceStatus = ta.Status ?? "Failed"
                    });
                    return Ok(responses);
                }

                var registeredEmbedding = JsonSerializer.Deserialize<float[]>(teacherFaceData.EmbeddingFrontal);
                var similarity = CalculateCosineSimilarity(registeredEmbedding, attendanceEmbedding);
                var threshold = 0.6f;
                var isMatch = similarity >= threshold;

                if (!isMatch)
                {
                    responses.Add(new TeacherAttendanceResponse
                    {
                        Success = false,
                        Message = "Face verification failed. Please try again.",
                        TeacherId = teacherId,
                        TeacherName = teacher?.FullName ?? "Unknown",
                        AttendanceDate = today,
                        AttendanceTime = ta.CheckInTime,
                        SimilarityScore = similarity,
                        Threshold = threshold,
                        IsMatch = false,
                        AttendanceStatus = ta.Status ?? "Failed"
                    });
                    return Ok(responses);
                }

                // Determine attendance status based on timing
                var startDateTime = schedule.ClassDate.Date + schedule.StartTime;
                var endDateTime = schedule.ClassDate.Date + schedule.EndTime;
                
                // Set attendance time and determine status
                ta.CheckInTime = now;
                ta.VerificationMethod = "FaceRecognition";
                ta.IsPresent = true;
                ta.UpdatedAt = now;

                // Determine status based on attendance timing
                if (now <= startDateTime.AddMinutes(10))
                    ta.Status = "Attended"; // On time (within 10 minutes of start)
                else if (now <= endDateTime)
                    ta.Status = "Lated"; // Late but within class time
                else
                    ta.Status = "Absent"; // After class ended

                // Save attendance record
                if (isNew)
                    await _taRepository.AddAsync(ta);
                await _taRepository.SaveChangesAsync();

                // Re-query to get updated status
                var taUpdated = await _taRepository.Query().FirstOrDefaultAsync(x => x.TeacherId == teacherId && x.ScheduleId == schedule.Id);

                responses.Add(new TeacherAttendanceResponse
                {
                    Success = true,
                    Message = $"Attendance recorded successfully. Status: {taUpdated?.Status}",
                    TeacherId = teacherId,
                    TeacherName = teacher?.FullName ?? "Unknown",
                    AttendanceDate = today,
                    AttendanceTime = taUpdated?.CheckInTime,
                    SimilarityScore = similarity,
                    Threshold = threshold,
                    IsMatch = true,
                    AttendanceStatus = taUpdated?.Status ?? "Unknown"
                });

                return Ok(responses);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        private async Task<float[]?> ExtractEmbeddingFromImage(string imageBase64)
        {
            try
            {
                var aiUrl = $"{Environment.GetEnvironmentVariable("AIEndpoint") ?? _configuration.GetValue(typeof(string), "AIEndpoint")}/api/face/encode-single";
                var aiToken = Environment.GetEnvironmentVariable("AIToken") ?? _configuration.GetValue(typeof(string), "AIToken");
                var payload = new { image_base64 = imageBase64 };

                using var httpClient = new HttpClient();
                httpClient.Timeout = TimeSpan.FromSeconds(30);
                if (!string.IsNullOrEmpty(aiToken.ToString()))
                {
                    httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", aiToken.ToString());
                }

                var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                var response = await httpClient.PostAsync(aiUrl, content);

                if (!response.IsSuccessStatusCode)
                {
                    return null;
                }

                var responseJson = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(responseJson);

                if (!doc.RootElement.TryGetProperty("valid", out var validProp) || !validProp.GetBoolean())
                {
                    return null;
                }

                if (doc.RootElement.TryGetProperty("encoding", out var encodingProp))
                {
                    var embedding = encodingProp.EnumerateArray()
                        .Select(x => x.GetSingle())
                        .ToArray();
                    return embedding;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private static float CalculateCosineSimilarity(float[] vector1, float[] vector2)
        {
            if (vector1.Length != vector2.Length)
                throw new ArgumentException("Vectors must have the same length");

            float dotProduct = 0f;
            float magnitude1 = 0f;
            float magnitude2 = 0f;

            for (int i = 0; i < vector1.Length; i++)
            {
                dotProduct += vector1[i] * vector2[i];
                magnitude1 += vector1[i] * vector1[i];
                magnitude2 += vector2[i] * vector2[i];
            }

            magnitude1 = (float)Math.Sqrt(magnitude1);
            magnitude2 = (float)Math.Sqrt(magnitude2);

            if (magnitude1 == 0f || magnitude2 == 0f)
                return 0f;

            return dotProduct / (magnitude1 * magnitude2);
        }

        [HttpPost("student-attendance")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(List<StudentAttendanceResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> StudentAttendance([FromBody] StudentAttendanceRequest request)
        {
            try
            {
                // Validate schedule
                var schedule = await _scheduleRepository.Query()
                    .Include(s => s.Course)
                    .FirstOrDefaultAsync(s => s.Id == request.ScheduleId && s.IsActive && !s.IsDeleted);
                if (schedule == null)
                    return NotFound(new { error = true, message = "Schedule not found." });

                // Validate that attendance can only be taken on the same date as the schedule
                var today = DateTime.Today;
                if (schedule.ClassDate.Date != today)
                    return BadRequest(new { error = true, message = $"Student attendance can only be taken on the scheduled class date ({schedule.ClassDate:yyyy-MM-dd}). Today is {today:yyyy-MM-dd}." });

                // Validate room (but not attendance code)
                var room = await _roomRepository.Query().FirstOrDefaultAsync(r => r.Id == schedule.RoomId && !r.IsDeleted);
                if (room == null)
                    return NotFound(new { error = true, message = "Room not found for the schedule." });

                // Get enrolled students
                var enrollments = await _enrollmentRepository.Query()
                    .Where(e => e.CourseId == schedule.CourseId && e.IsActive)
                    .Include(e => e.Student)
                    .ToListAsync();
                var studentIds = enrollments.Select(e => e.StudentId).ToList();
                var students = enrollments.Select(e => e.Student).ToList();

                // Get face data for students
                var faceDataList = await _faceDataRepository.Query()
                    .Where(f => studentIds.Contains(f.UserId) && f.EmbeddingFrontal != null)
                    .ToListAsync();
                var studentEmbeddings = faceDataList.ToDictionary(f => f.UserId, f => System.Text.Json.JsonSerializer.Deserialize<float[]>(f.EmbeddingFrontal));

                // Call AI API to encode faces in images
                var aiUrl = $"{Environment.GetEnvironmentVariable("AIEndpoint") ?? _configuration.GetValue(typeof(string), "AIEndpoint")}/api/face/encode-many";
                var aiToken = Environment.GetEnvironmentVariable("AIToken") ?? _configuration.GetValue(typeof(string), "AIToken");
                var payload = new { images = request.Images };
                using var httpClient = new HttpClient();
                if (!string.IsNullOrEmpty(aiToken.ToString()))
                {
                    httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", aiToken.ToString());
                }
                httpClient.Timeout = TimeSpan.FromMinutes(5);
                var content = new StringContent(System.Text.Json.JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                var response = await httpClient.PostAsync(aiUrl, content);
                if (!response.IsSuccessStatusCode)
                    return StatusCode(500, new { error = true, message = "Failed to encode faces from images." });
                var responseJson = await response.Content.ReadAsStringAsync();
                using var doc = System.Text.Json.JsonDocument.Parse(responseJson);
                if (!doc.RootElement.TryGetProperty("valid", out var validProp) || !validProp.GetBoolean())
                    return StatusCode(500, new { error = true, message = "AI encoding failed." });
                if (!doc.RootElement.TryGetProperty("encodings", out var encodingsProp))
                    return StatusCode(500, new { error = true, message = "No encodings returned from AI." });
                var detectedEmbeddings = encodingsProp.EnumerateArray()
                    .Select(arr => arr.EnumerateArray().Select(x => x.GetSingle()).ToArray())
                    .ToList();

                // One-to-one matching: for each detected face, find best student (above threshold, no double attendance)
                var threshold = 0.6f;
                var matchedStudentIds = new HashSet<long>();
                var attendanceResults = new List<StudentAttendanceResponse>();
                var now = DateTime.UtcNow.AddHours(7);
                foreach (var detected in detectedEmbeddings)
                {
                    float bestScore = 0f;
                    long? bestStudentId = null;
                    foreach (var kvp in studentEmbeddings)
                    {
                        if (matchedStudentIds.Contains(kvp.Key)) continue;
                        var score = CalculateCosineSimilarity(kvp.Value, detected);
                        if (score > bestScore && score >= threshold)
                        {
                            bestScore = score;
                            bestStudentId = kvp.Key;
                        }
                    }
                    if (bestStudentId.HasValue)
                    {
                        matchedStudentIds.Add(bestStudentId.Value);
                        // Mark attendance
                        var student = students.FirstOrDefault(s => s.Id == bestStudentId.Value);
                        var sa = await _studentAttendanceRepository.Query().FirstOrDefaultAsync(a => a.StudentId == bestStudentId.Value && a.ScheduleId == schedule.Id);
                        if (sa == null)
                        {
                            sa = new StudentAttendance
                            {
                                StudentId = bestStudentId.Value,
                                ScheduleId = schedule.Id,
                                AttendanceTime = now,
                                IsPresent = true,
                                VerificationMethod = "FaceRecognition",
                                CreatedAt = now
                            };
                            await _studentAttendanceRepository.AddAsync(sa);
                        }
                        else
                        {
                            sa.AttendanceTime = now;
                            sa.IsPresent = true;
                            sa.VerificationMethod = "FaceRecognition";
                        }
                        attendanceResults.Add(new StudentAttendanceResponse
                        {
                            StudentId = bestStudentId.Value,
                            StudentName = student?.FullName ?? "Unknown",
                            IsPresent = true,
                            SimilarityScore = bestScore,
                            Message = "Attendance recorded."
                        });
                    }
                }
                // Mark absent for unmatched students
                foreach (var student in students)
                {
                    if (matchedStudentIds.Contains(student.Id)) continue;
                    attendanceResults.Add(new StudentAttendanceResponse
                    {
                        StudentId = student.Id,
                        StudentName = student.FullName,
                        IsPresent = false,
                        SimilarityScore = 0f,
                        Message = "No matching face detected."
                    });
                }
                await _studentAttendanceRepository.SaveChangesAsync();
                return Ok(attendanceResults);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("students")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(List<StudentAttendanceResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetStudentsForSchedule([FromQuery] long scheduleId)
        {
            // Get the teacher ID from the token
            var teacherIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(teacherIdClaim) || !long.TryParse(teacherIdClaim, out var teacherId))
                return Unauthorized(new { error = true, message = "Invalid teacher token." });

            var schedule = await _scheduleRepository.Query().FirstOrDefaultAsync(s => s.Id == scheduleId && s.IsActive && !s.IsDeleted);
            if (schedule == null)
                return NotFound(new { error = true, message = "Schedule not found." });

            // Check if the teacher is authorized to view students for this schedule
            if (!IsTeacherAuthorizedForAttendance(schedule, teacherId))
                return Forbid("You are not authorized to view students for this schedule. Please check if a substitute teacher has been assigned.");
            var enrollments = await _enrollmentRepository.Query()
                .Where(e => e.CourseId == schedule.CourseId && e.IsActive)
                .Include(e => e.Student)
                .ToListAsync();
            var studentIds = enrollments.Select(e => e.StudentId).ToList();
            var students = enrollments.Select(e => e.Student).ToList();
            var attendanceDict = await _studentAttendanceRepository.Query()
                .Where(a => a.ScheduleId == scheduleId)
                .ToDictionaryAsync(a => a.StudentId, a => a);
            var result = students.Select(s => new StudentAttendanceResponse
            {
                StudentId = s.Id,
                StudentName = s.FullName,
                IsPresent = attendanceDict.TryGetValue(s.Id, out var att) ? att.IsPresent : false,
                SimilarityScore = 0f,
                Message = attendanceDict.ContainsKey(s.Id) ? (att.IsPresent ? "Present" : "Absent") : "Not marked",
                IsManual = attendanceDict.TryGetValue(s.Id, out var att2) ? att2.VerificationMethod != null && att2.VerificationMethod != "FaceRecognition" : false
            }).ToList();
            return Ok(result);
        }

        [HttpPost("manual-student-attendance")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(StudentAttendanceResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ManualStudentAttendance([FromBody] ManualStudentAttendanceRequest request)
        {
            // Get the teacher ID from the token
            var teacherIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(teacherIdClaim) || !long.TryParse(teacherIdClaim, out var teacherId))
                return Unauthorized(new { error = true, message = "Invalid teacher token." });

            var schedule = await _scheduleRepository.Query().FirstOrDefaultAsync(s => s.Id == request.ScheduleId && s.IsActive && !s.IsDeleted);
            if (schedule == null)
                return NotFound(new { error = true, message = "Schedule not found." });

            // Check if the teacher is authorized to manage attendance for this schedule
            if (!IsTeacherAuthorizedForAttendance(schedule, teacherId))
                return Forbid("You are not authorized to manage attendance for this schedule. Please check if a substitute teacher has been assigned.");

            // Validate that attendance can only be taken on the same date as the schedule
            var today = DateTime.Today;
            if (schedule.ClassDate.Date != today)
                return BadRequest(new { error = true, message = $"Student attendance can only be taken on the scheduled class date ({schedule.ClassDate:yyyy-MM-dd}). Today is {today:yyyy-MM-dd}." });

            var student = await _studentRepository.Query().FirstOrDefaultAsync(s => s.Id == request.StudentId);
            if (student == null)
                return NotFound(new { error = true, message = "Student not found." });
            var sa = await _studentAttendanceRepository.Query().FirstOrDefaultAsync(a => a.StudentId == request.StudentId && a.ScheduleId == request.ScheduleId);
            var now = DateTime.UtcNow.AddHours(7);
            if (sa == null)
            {
                sa = new StudentAttendance
                {
                    StudentId = request.StudentId,
                    ScheduleId = request.ScheduleId,
                    AttendanceTime = now,
                    IsPresent = request.IsPresent,
                    VerificationMethod = "Manual",
                    CreatedAt = now
                };
                await _studentAttendanceRepository.AddAsync(sa);
            }
            else
            {
                sa.AttendanceTime = now;
                sa.IsPresent = request.IsPresent;
                sa.VerificationMethod = "Manual";
            }
            await _studentAttendanceRepository.SaveChangesAsync();
            return Ok(new StudentAttendanceResponse
            {
                StudentId = student.Id,
                StudentName = student.FullName,
                IsPresent = sa.IsPresent,
                SimilarityScore = 0f,
                Message = sa.IsPresent ? "Marked present manually." : "Marked absent manually.",
                IsManual = true
            });
        }

        [HttpGet("student-attendance-status")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(List<StudentAttendanceResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetStudentAttendanceStatus([FromQuery] long scheduleId)
        {
            // Get the teacher ID from the token
            var teacherIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(teacherIdClaim) || !long.TryParse(teacherIdClaim, out var teacherId))
                return Unauthorized(new { error = true, message = "Invalid teacher token." });

            var schedule = await _scheduleRepository.Query().FirstOrDefaultAsync(s => s.Id == scheduleId && s.IsActive && !s.IsDeleted);
            if (schedule == null)
                return NotFound(new { error = true, message = "Schedule not found." });

            // Check if the teacher is authorized to view attendance for this schedule
            if (!IsTeacherAuthorizedForAttendance(schedule, teacherId))
                return Forbid("You are not authorized to view attendance for this schedule. Please check if a substitute teacher has been assigned.");
            var enrollments = await _enrollmentRepository.Query()
                .Where(e => e.CourseId == schedule.CourseId && e.IsActive)
                .Include(e => e.Student)
                .ToListAsync();
            var students = enrollments.Select(e => e.Student).ToList();
            var attendanceDict = await _studentAttendanceRepository.Query()
                .Where(a => a.ScheduleId == scheduleId)
                .ToDictionaryAsync(a => a.StudentId, a => a);
            var result = students.Select(s => new StudentAttendanceResponse
            {
                StudentId = s.Id,
                StudentName = s.FullName,
                IsPresent = attendanceDict.TryGetValue(s.Id, out var att) ? att.IsPresent : false,
                SimilarityScore = 0f,
                Message = attendanceDict.ContainsKey(s.Id) ? (att.IsPresent ? "Present" : "Absent") : "Not marked",
                IsManual = attendanceDict.TryGetValue(s.Id, out var att2) ? att2.VerificationMethod != null && att2.VerificationMethod != "FaceRecognition" : false
            }).ToList();
            return Ok(result);
        }

        [HttpPost("notify-students")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> NotifyAbsentStudents([FromQuery] long scheduleId)
        {
            try
            {
                // Get the teacher ID from the token
                var teacherIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(teacherIdClaim) || !long.TryParse(teacherIdClaim, out var teacherId))
                    return Unauthorized(new { error = true, message = "Invalid teacher token." });

                // Verify the schedule exists and teacher is authorized
                var schedule = await _scheduleRepository.Query()
                    .FirstOrDefaultAsync(s => s.Id == scheduleId && s.IsActive && !s.IsDeleted);
                
                if (schedule == null)
                    return NotFound(new { error = true, message = "Schedule not found." });

                // Check if the teacher is authorized to manage attendance for this schedule
                if (!IsTeacherAuthorizedForAttendance(schedule, teacherId))
                    return StatusCode(403, new { error = true, message = "You are not authorized to manage attendance for this schedule. Please check if a substitute teacher has been assigned." });

                // Get all students enrolled in the course for this schedule
                var enrollments = await _enrollmentRepository.Query()
                    .Where(e => e.CourseId == schedule.CourseId && e.IsActive)
                    .Include(e => e.Student)
                        .ThenInclude(s => s.Parent)
                    .ToListAsync();

                if (!enrollments.Any())
                    return Ok(new { message = "No students enrolled in this course.", notifiedCount = 0 });

                // Get attendance records for this schedule
                var attendanceRecords = await _studentAttendanceRepository.Query()
                    .Where(a => a.ScheduleId == scheduleId)
                    .ToListAsync();

                // Create a dictionary for quick lookup of attendance status
                var attendanceDict = attendanceRecords.ToDictionary(a => a.StudentId, a => a.IsPresent);

                // Find absent students (not present or not marked at all)
                var absentStudents = enrollments
                    .Where(e => !attendanceDict.ContainsKey(e.StudentId) || !attendanceDict[e.StudentId])
                    .Select(e => e.Student)
                    .ToList();

                if (!absentStudents.Any())
                    return Ok(new { message = "All students are present. No notifications sent.", notifiedCount = 0 });

                // Get all schedules for this course to calculate absent percentage
                var allCourseSchedules = await _scheduleRepository.Query()
                    .Where(s => s.CourseId == schedule.CourseId && s.IsActive && !s.IsDeleted && s.ClassDate <= DateTime.Today)
                    .Select(s => s.Id)
                    .ToListAsync();

                // Get all attendance records for this course for absent students
                var absentStudentIds = absentStudents.Select(s => s.Id).ToList();
                var allAttendanceRecords = await _studentAttendanceRepository.Query()
                    .Where(a => allCourseSchedules.Contains(a.ScheduleId) && absentStudentIds.Contains(a.StudentId))
                    .ToListAsync();

                // Create notification message for each student with their absent percentage
                var classDateTime = schedule.ClassDate.Date + schedule.StartTime;
                var notificationData = new List<(long UserId, string Message)>();

                foreach (var student in absentStudents)
                {
                    // Calculate absent percentage for this student
                    var studentAttendances = allAttendanceRecords.Where(a => a.StudentId == student.Id).ToList();
                    var totalSchedules = allCourseSchedules.Count;
                    var absentCount = studentAttendances.Count(a => !a.IsPresent) + (totalSchedules - studentAttendances.Count); // Count unmarked as absent
                    var absentPercentage = totalSchedules > 0 ? Math.Round((double)absentCount / totalSchedules * 100, 1) : 0;

                    // Message for student
                    var studentMessage = $"You were marked absent for the class on {classDateTime:MMM dd, yyyy} at {classDateTime:HH:mm}. Your current absence rate for this course is {absentPercentage}%. Please contact your teacher if this is incorrect.";
                    notificationData.Add((student.Id, studentMessage));

                    // Message for parent (if exists)
                    if (student.ParentId.HasValue && student.Parent != null)
                    {
                        var parentMessage = $"Your child {student.FullName} was marked absent for the class on {classDateTime:MMM dd, yyyy} at {classDateTime:HH:mm}. Their current absence rate for this course is {absentPercentage}%. Please contact the teacher if this is incorrect or if you need to discuss your child's attendance.";
                        notificationData.Add((student.ParentId.Value, parentMessage));
                    }
                }

                // Send all notifications in a single batch operation to avoid DbContext threading issues
                await _notificationService.NotifyUsersWithCustomMessagesAsync(notificationData);

                // Count parents notified for response
                var parentsNotified = absentStudents.Count(s => s.ParentId.HasValue && s.Parent != null);

                return Ok(new 
                { 
                    message = $"Notifications sent to {absentStudents.Count} absent students" + (parentsNotified > 0 ? $" and {parentsNotified} parents." : "."), 
                    notifiedCount = absentStudents.Count,
                    parentsNotified = parentsNotified,
                    absentStudents = absentStudents.Select(s => new { 
                        Id = s.Id, 
                        Name = s.FullName,
                        Email = s.Email,
                        HasParent = s.ParentId.HasValue && s.Parent != null,
                        ParentName = s.Parent?.FullName,
                        ParentEmail = s.Parent?.Email
                    }).ToList()
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("teacher-attendance-report")]
        [EnableQuery(
            PageSize = 50, 
            MaxExpansionDepth = 3, 
            MaxTop = 1000,
            MaxSkip = 10000,
            MaxOrderByNodeCount = 10,
            AllowedArithmeticOperators = AllowedArithmeticOperators.All,
            AllowedFunctions = AllowedFunctions.All,
            AllowedLogicalOperators = AllowedLogicalOperators.All,
            AllowedQueryOptions = AllowedQueryOptions.All
        )]
        [Authorize(Roles = nameof(RoleIds.Teacher) + "," + nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(IQueryable<SafeTeacherAttendanceReportResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetTeacherAttendanceReport([FromQuery] long? courseId = null, [FromQuery] long? roomId = null, [FromQuery] long? teacherId = null)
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

                IQueryable<TeacherAttendance> baseQuery;

                if (userRoles.Contains(nameof(RoleIds.Academic)))
                {
                    // Academic Manager can view all teacher attendances
                    baseQuery = _baseRepository.Query()
                        .Include(ta => ta.Teacher)
                        .Include(ta => ta.Schedule)
                            .ThenInclude(s => s.Course)
                        .Include(ta => ta.Schedule)
                            .ThenInclude(s => s.Room)
                        .Where(ta => !ta.Teacher.LockoutEnabled && ta.Schedule.IsActive && !ta.Schedule.IsDeleted);
                    
                    // If teacherId is provided, filter by specific teacher (for Academic Manager viewing specific teacher details)
                    if (teacherId.HasValue)
                    {
                        baseQuery = baseQuery.Where(ta => ta.TeacherId == teacherId.Value);
                    }
                }
                else if (userRoles.Contains(nameof(RoleIds.Teacher)))
                {
                    // Teacher can only view their own attendance (teacherId parameter ignored for teachers)
                    baseQuery = _baseRepository.Query()
                        .Include(ta => ta.Teacher)
                        .Include(ta => ta.Schedule)
                            .ThenInclude(s => s.Course)
                        .Include(ta => ta.Schedule)
                            .ThenInclude(s => s.Room)
                        .Where(ta => ta.TeacherId == userId && !ta.Teacher.LockoutEnabled && ta.Schedule.IsActive && !ta.Schedule.IsDeleted);
                }
                else
                {
                    return Forbid("Access denied. Only Teachers and Academic Managers can access attendance reports.");
                }

                // Apply filters if provided (these work consistently with OData filters and statistics endpoint)
                if (courseId.HasValue)
                {
                    baseQuery = baseQuery.Where(ta => ta.Schedule.CourseId == courseId.Value);
                }

                if (roomId.HasValue)
                {
                    baseQuery = baseQuery.Where(ta => ta.Schedule.RoomId == roomId.Value);
                }

                // Project to safe response DTO to exclude sensitive information
                var safeQuery = baseQuery.Select(ta => new SafeTeacherAttendanceReportResponse
                {
                    Id = ta.Id,
                    TeacherId = ta.TeacherId,
                    ScheduleId = ta.ScheduleId,
                    CheckInTime = ta.CheckInTime,
                    IsPresent = ta.IsPresent,
                    VerificationMethod = ta.VerificationMethod,
                    CreatedAt = ta.CreatedAt,
                    UpdatedAt = ta.UpdatedAt,
                    Status = ta.Status,
                    ReportTime = ta.ReportTime,
                    ReportReason = ta.ReportReason,
                    ReportStatus = ta.ReportStatus,
                    ReviewedByAcademicManagerId = ta.ReviewedByAcademicManagerId,
                    ReviewTime = ta.ReviewTime,
                    Teacher = new SafeTeacherInfo
                    {
                        Id = ta.Teacher.Id,
                        FullName = ta.Teacher.FullName,
                        Email = ta.Teacher.Email,
                        PhoneNumber = ta.Teacher.PhoneNumber,
                        UserName = ta.Teacher.UserName
                    },
                    Schedule = new SafeScheduleInfo
                    {
                        Id = ta.Schedule.Id,
                        CourseId = ta.Schedule.CourseId,
                        TeacherId = ta.Schedule.TeacherId,
                        SubTeacherId = ta.Schedule.SubTeacherId,
                        ClassDate = ta.Schedule.ClassDate,
                        StartTime = ta.Schedule.StartTime,
                        EndTime = ta.Schedule.EndTime,
                        Status = ta.Schedule.Status.ToString(),
                        RoomId = ta.Schedule.RoomId,
                        Course = new SafeCourseInfo
                        {
                            Id = ta.Schedule.Course.Id,
                            Name = ta.Schedule.Course.Name,
                        },
                        Room = new SafeRoomInfo
                        {
                            Id = ta.Schedule.Room.Id,
                            Name = ta.Schedule.Room.Name,
                        }
                    }
                });

                return Ok(safeQuery);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("filter-options")]
        [Authorize(Roles = nameof(RoleIds.Teacher) + "," + nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(FilterOptionsResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetFilterOptions([FromQuery] long? teacherId = null)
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

                IQueryable<TeacherAttendance> attendanceQuery;

                if (userRoles.Contains(nameof(RoleIds.Academic)))
                {
                    // Academic Manager can view all teacher attendances
                    attendanceQuery = _baseRepository.Query()
                        .Include(ta => ta.Teacher)
                        .Include(ta => ta.Schedule)
                            .ThenInclude(s => s.Course)
                        .Include(ta => ta.Schedule)
                            .ThenInclude(s => s.Room)
                        .Where(ta => !ta.Teacher.LockoutEnabled && ta.Schedule.IsActive && !ta.Schedule.IsDeleted);
                    
                    // If teacherId is provided, filter by specific teacher (for Academic Manager viewing specific teacher details)
                    if (teacherId.HasValue)
                    {
                        attendanceQuery = attendanceQuery.Where(ta => ta.TeacherId == teacherId.Value);
                    }
                }
                else if (userRoles.Contains(nameof(RoleIds.Teacher)))
                {
                    // Teacher can only view their own attendance (teacherId parameter ignored for teachers)
                    attendanceQuery = _baseRepository.Query()
                        .Include(ta => ta.Teacher)
                        .Include(ta => ta.Schedule)
                            .ThenInclude(s => s.Course)
                        .Include(ta => ta.Schedule)
                            .ThenInclude(s => s.Room)
                        .Where(ta => ta.TeacherId == userId && !ta.Teacher.LockoutEnabled && ta.Schedule.IsActive && !ta.Schedule.IsDeleted);
                }
                else
                {
                    return Forbid("Access denied. Only Teachers and Academic Managers can access filter options.");
                }

                // Get distinct courses
                var courses = await attendanceQuery
                    .Select(ta => new { ta.Schedule.Course.Id, ta.Schedule.Course.Name })
                    .Where(c => c.Name != null)
                    .Distinct()
                    .OrderBy(c => c.Name)
                    .ToListAsync();

                // Get distinct rooms
                var rooms = await attendanceQuery
                    .Select(ta => new { ta.Schedule.Room.Id, ta.Schedule.Room.Name })
                    .Where(r => r.Name != null)
                    .Distinct()
                    .OrderBy(r => r.Name)
                    .ToListAsync();

                var response = new FilterOptionsResponse
                {
                    Courses = courses.Select(c => new CourseOption { Id = c.Id, Name = c.Name ?? string.Empty }).ToList(),
                    Rooms = rooms.Select(r => new RoomOption { Id = r.Id, Name = r.Name ?? string.Empty }).ToList()
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("teacher-attendance-statistics")]
        [Authorize(Roles = nameof(RoleIds.Teacher) + "," + nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(TeacherAttendanceStatisticsResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetTeacherAttendanceStatistics([FromQuery] long? courseId = null,
            [FromQuery] long? roomId = null, [FromQuery] long? teacherId = null)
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

                IQueryable<TeacherAttendance> query;
                AIECMSApi.DTOs.Responses.Teachers.TeacherInfo? teacherInfo = null;

                if (userRoles.Contains(nameof(RoleIds.Academic)))
                {
                    // Academic Manager can view all teacher attendances
                    query = _baseRepository.Query()
                        .Include(ta => ta.Teacher)
                        .Include(ta => ta.Schedule)
                        .ThenInclude(s => s.Course)
                        .Include(ta => ta.Schedule)
                        .ThenInclude(s => s.Room)
                        .Where(ta => !ta.Teacher.LockoutEnabled && ta.Schedule.IsActive && !ta.Schedule.IsDeleted);

                    // If teacherId is provided, filter by specific teacher (for Academic Manager viewing specific teacher details)
                    if (teacherId.HasValue)
                    {
                        query = query.Where(ta => ta.TeacherId == teacherId.Value);
                        // Fetch teacher info
                        var teacher = await _userManager.FindByIdAsync(teacherId.Value.ToString());
                        if (teacher != null)
                        {
                            teacherInfo = new AIECMSApi.DTOs.Responses.Teachers.TeacherInfo
                            {
                                TeacherId = teacher.Id,
                                FullName = teacher.FullName,
                                UserName = teacher.UserName,
                                Email = teacher.Email,
                                PhoneNumber = teacher.PhoneNumber
                            };
                        }
                    }
                }
                else if (userRoles.Contains(nameof(RoleIds.Teacher)))
                {
                    // Teacher can only view their own attendance (teacherId parameter ignored for teachers)
                    query = _baseRepository.Query()
                        .Include(ta => ta.Teacher)
                        .Include(ta => ta.Schedule)
                        .ThenInclude(s => s.Course)
                        .Include(ta => ta.Schedule)
                        .ThenInclude(s => s.Room)
                        .Where(ta =>
                            ta.TeacherId == userId && !ta.Teacher.LockoutEnabled && ta.Schedule.IsActive &&
                            !ta.Schedule.IsDeleted);
                    // Fetch teacher info
                    var teacher = await _userManager.FindByIdAsync(userId.ToString());
                    if (teacher != null)
                    {
                        teacherInfo = new AIECMSApi.DTOs.Responses.Teachers.TeacherInfo
                        {
                            TeacherId = teacher.Id,
                            FullName = teacher.FullName,
                            UserName = teacher.UserName,
                            Email = teacher.Email,
                            PhoneNumber = teacher.PhoneNumber
                        };
                    }
                }
                else
                {
                    return Forbid(
                        "Access denied. Only Teachers and Academic Managers can access attendance statistics.");
                }

                // Apply filters if provided
                if (courseId.HasValue)
                {
                    query = query.Where(ta => ta.Schedule.CourseId == courseId.Value);
                }

                if (roomId.HasValue)
                {
                    query = query.Where(ta => ta.Schedule.RoomId == roomId.Value);
                }

                // Get all records for accurate statistics
                var allRecords = await query.ToListAsync();

                // Get total schedules count (including those without attendance records)
                IQueryable<Schedule> scheduleQuery;
                if (userRoles.Contains(nameof(RoleIds.Academic)))
                {
                    // Academic Manager can view all schedules
                    scheduleQuery = _scheduleRepository.Query()
                        .Include(s => s.Teacher)
                        .Where(s => !s.Teacher.LockoutEnabled && s.IsActive && !s.IsDeleted);

                    // If teacherId is provided, filter by specific teacher (for Academic Manager viewing specific teacher details)
                    if (teacherId.HasValue)
                    {
                        scheduleQuery = scheduleQuery.Where(s => s.TeacherId == teacherId.Value);
                    }
                }
                else
                {
                    // Teacher can only view their own schedules (teacherId parameter ignored for teachers)
                    scheduleQuery = _scheduleRepository.Query()
                        .Include(s => s.Teacher)
                        .Where(s => s.TeacherId == userId && !s.Teacher.LockoutEnabled && s.IsActive && !s.IsDeleted);
                }

                // Apply same filters to schedule query
                if (courseId.HasValue)
                {
                    scheduleQuery = scheduleQuery.Where(s => s.CourseId == courseId.Value);
                }

                if (roomId.HasValue)
                {
                    scheduleQuery = scheduleQuery.Where(s => s.RoomId == roomId.Value);
                }

                var allSchedules = await scheduleQuery.ToListAsync();
                var totalSchedules = allSchedules.Count;

                // --- New statistics ---
                var now = DateTime.UtcNow.AddHours(7).Date;
                var attendanceDict = allRecords.ToDictionary(a => a.ScheduleId, a => a);

                // scheduleNotYet: schedules chưa có TeacherAttendance hoặc status là "NotYet"
                var scheduleNotYet = allSchedules.Count(s =>
                    !attendanceDict.ContainsKey(s.Id) || string.IsNullOrEmpty(attendanceDict[s.Id].Status) ||
                    attendanceDict[s.Id].Status == "NotYet");
                // scheduleAttend: schedules có TeacherAttendance với status là "Attended" hoặc "Lated"
                var scheduleAttend = allSchedules.Count(s =>
                    attendanceDict.ContainsKey(s.Id) && (attendanceDict[s.Id].Status == "Attended" ||
                                                         attendanceDict[s.Id].Status == "Lated"));

                // Course statistics
                var courseGroups = allSchedules.GroupBy(s => s.CourseId).ToList();
                int courseCompleted = 0, ongoingCourse = 0, courseNotYet = 0;
                foreach (var group in courseGroups)
                {
                    var schedules = group.ToList();
                    var allPast = schedules.All(s => s.ClassDate.Date < now);
                    var allFuture = schedules.All(s => s.ClassDate.Date > now);
                    if (allPast) courseCompleted++;
                    else if (allFuture) courseNotYet++;
                    else ongoingCourse++;
                }

                // Calculate statistics
                var totalClasses = allRecords.Count;
                var attendedCount = allRecords.Count(ta => ta.Status == "Attended");
                var lateCount = allRecords.Count(ta => ta.Status == "Lated");
                var absentCount = allRecords.Count(ta => ta.Status == "Absent" || string.IsNullOrEmpty(ta.Status));

                var attendanceRate = totalClasses > 0 ? Math.Round((double)attendedCount / totalClasses * 100, 1) : 0;
                var lateRate = totalClasses > 0 ? Math.Round((double)lateCount / totalClasses * 100, 1) : 0;
                var absentRate = totalClasses > 0 ? Math.Round((double)absentCount / totalClasses * 100, 1) : 0;

                // Group by status for chart data
                var statusDistribution = allRecords
                    .GroupBy(ta => string.IsNullOrEmpty(ta.Status) ? "Absent" : ta.Status)
                    .Select(g => new StatusDistribution
                    {
                        Status = g.Key,
                        Count = g.Count(),
                        Percentage = totalClasses > 0 ? Math.Round((double)g.Count() / totalClasses * 100, 1) : 0
                    })
                    .ToList();

                // Group by month for trend analysis
                var monthlyTrend = allRecords
                    .GroupBy(ta => new { ta.Schedule.ClassDate.Year, ta.Schedule.ClassDate.Month })
                    .Select(g => new MonthlyTrend
                    {
                        Year = g.Key.Year,
                        Month = g.Key.Month,
                        TotalClasses = g.Count(),
                        AttendedClasses = g.Count(ta => ta.Status == "Attended"),
                        AttendanceRate = g.Count() > 0
                            ? Math.Round((double)g.Count(ta => ta.Status == "Attended") / g.Count() * 100, 1)
                            : 0
                    })
                    .OrderBy(m => m.Year)
                    .ThenBy(m => m.Month)
                    .ToList();

                var response = new TeacherAttendanceStatisticsResponse
                {
                    TotalSchedules = totalSchedules,
                    TotalClasses = totalClasses,
                    AttendedClasses = attendedCount,
                    LateClasses = lateCount,
                    AbsentClasses = absentCount,
                    AttendanceRate = attendanceRate,
                    LateRate = lateRate,
                    AbsentRate = absentRate,
                    StatusDistribution = statusDistribution,
                    MonthlyTrend = monthlyTrend,
                    // New fields
                    ScheduleNotYet = scheduleNotYet,
                    ScheduleAttend = scheduleAttend,
                    CourseCompleted = courseCompleted,
                    OngoingCourse = ongoingCourse,
                    CourseNotYet = courseNotYet,
                    Teacher = teacherInfo // Add teacher info to response
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }
        [HttpGet("teachers-attendance-summary")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(DTOs.Responses.Academic.TeachersAttendanceSummaryResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetTeachersAttendanceSummary(
            [FromQuery] DateTime? startDate = null, 
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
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
                var attendanceRecords = await _baseRepository.Query()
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
                var absentClasses = attendanceRecords.Count(ta => ta.Status == "Absent" || string.IsNullOrEmpty(ta.Status));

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

                // Calculate individual teacher statistics
                var teachersSummary = new List<DTOs.Responses.Academic.TeacherSummary>();

                foreach (var teacher in teachers)
                {
                    var teacherSchedules = schedules.Where(s => s.TeacherId == teacher.Id).ToList();
                    var teacherAttendances = attendanceRecords.Where(ta => ta.TeacherId == teacher.Id).ToList();

                    var teacherTotalSchedules = teacherSchedules.Count;
                    var teacherTotalClasses = teacherAttendances.Count;
                    var teacherAttendedClasses = teacherAttendances.Count(ta => ta.Status == "Attended");
                    var teacherLateClasses = teacherAttendances.Count(ta => ta.Status == "Lated");
                    var teacherAbsentClasses = teacherAttendances.Count(ta => ta.Status == "Absent" || string.IsNullOrEmpty(ta.Status));

                    var teacherAttendanceRate = teacherTotalClasses > 0 ? Math.Round((double)teacherAttendedClasses / teacherTotalClasses * 100, 1) : 0;
                    var teacherLateRate = teacherTotalClasses > 0 ? Math.Round((double)teacherLateClasses / teacherTotalClasses * 100, 1) : 0;
                    var teacherAbsentRate = teacherTotalClasses > 0 ? Math.Round((double)teacherAbsentClasses / teacherTotalClasses * 100, 1) : 0;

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

                // Apply pagination to teachers list
                var totalTeachersCount = teachersSummary.Count;
                var totalPages = (int)Math.Ceiling((double)totalTeachersCount / pageSize);
                var paginatedTeachers = teachersSummary
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                var paginationMetadata = new PaginationMetadata
                {
                    CurrentPage = page,
                    PageSize = pageSize,
                    TotalItems = totalTeachersCount,
                    TotalPages = totalPages,
                    HasNextPage = page < totalPages,
                    HasPreviousPage = page > 1
                };

                var response = new TeachersAttendanceSummaryResponse
                {
                    OverallStatistics = overallStatistics,
                    TeachersSummary = paginatedTeachers,
                    Pagination = paginationMetadata
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        // API 1: Teacher creates a report for failed attendance recognition
        [HttpPost("teacher-attendance-report")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        [ProducesResponseType(typeof(TeacherAttendanceReportResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> CreateTeacherAttendanceReport([FromBody] TeacherAttendanceReportRequest request)
        {
            try
            {
                var teacherIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(teacherIdClaim) || !long.TryParse(teacherIdClaim, out var teacherId))
                    return Unauthorized(new { error = true, message = "Invalid teacher authentication" });

                if (string.IsNullOrEmpty(request.Reason))
                    return BadRequest(new { error = true, message = "Report reason is required" });

                // Find the schedule
                var schedule = await _scheduleRepository.Query()
                    .Include(s => s.Course)
                    .ThenInclude(c => c.Subject)
                    .Where(s => s.Id == request.ScheduleId && s.TeacherId == teacherId && s.IsActive && !s.IsDeleted)
                    .FirstOrDefaultAsync();

                if (schedule == null)
                    return NotFound(new { error = true, message = "Schedule not found or you don't have permission to report for this schedule" });

                // Find existing teacher attendance record
                var teacherAttendance = await _taRepository.Query()
                    .Where(ta => ta.TeacherId == teacherId && ta.ScheduleId == request.ScheduleId)
                    .FirstOrDefaultAsync();

                bool isNewRecord = false;
                var currentTime = DateTime.UtcNow.AddHours(7);
                
                if (teacherAttendance == null)
                {
                    // Create new attendance record with Reported status
                    teacherAttendance = new TeacherAttendance
                    {
                        TeacherId = teacherId,
                        ScheduleId = request.ScheduleId,
                        Status = "Reported",
                        CreatedAt = currentTime
                    };
                    isNewRecord = true;
                }
                else
                {
                    // Check if already reported
                    if (teacherAttendance.ReportStatus == "Pending")
                        return BadRequest(new { error = true, message = "A report for this attendance has already been submitted and is pending review" });

                    if (teacherAttendance.ReportStatus == "Approved" || teacherAttendance.ReportStatus == "Rejected")
                        return BadRequest(new { error = true, message = "This attendance report has already been processed" });
                }

                // Find an Academic Manager to assign to (if not specified)
                long academicManagerId;
                if (request.AcademicManagerId.HasValue)
                {
                    var specifiedManager = await _userManager.FindByIdAsync(request.AcademicManagerId.Value.ToString());
                    var roles = await _userManager.GetRolesAsync(specifiedManager);
                    if (specifiedManager == null || !roles.Contains(nameof(RoleIds.Academic)))
                        return BadRequest(new { error = true, message = "Specified Academic Manager not found or invalid" });
                    academicManagerId = request.AcademicManagerId.Value;
                }
                else
                {
                    // Find any available Academic Manager
                    var academicManagers = await _userManager.GetUsersInRoleAsync(RoleIds.Academic.ToString());
                    if (!academicManagers.Any())
                        return StatusCode(500, new { error = true, message = "No Academic Manager available to process the report" });
                    
                    academicManagerId = academicManagers.First().Id;
                }

                // Update the attendance record with report information
                teacherAttendance.ReportReason = request.Reason;
                teacherAttendance.ReportStatus = "Pending";
                teacherAttendance.ReportTime = currentTime;
                teacherAttendance.ReviewedByAcademicManagerId = academicManagerId;
                teacherAttendance.Status = "Reported";
                teacherAttendance.UpdatedAt = currentTime;

                if (isNewRecord)
                {
                    await _taRepository.AddAsync(teacherAttendance);
                }

                await _taRepository.SaveChangesAsync();

                // Get teacher and manager info for response
                var teacher = await _userManager.FindByIdAsync(teacherId.ToString());
                var academicManager = await _userManager.FindByIdAsync(academicManagerId.ToString());

                // Send notification to Academic Manager
                await _notificationService.NotifyUserAsync(
                    academicManagerId,
                    $"Teacher {teacher?.FullName} has submitted an attendance report for {schedule.Course?.Name} on {schedule.ClassDate:yyyy-MM-dd} that requires your review."
                );

                var response = new TeacherAttendanceReportResponse
                {
                    Success = true,
                    Message = "Attendance report submitted successfully",
                    TeacherAttendanceId = teacherAttendance.Id,
                    TeacherId = teacherId,
                    TeacherName = teacher?.FullName ?? "Unknown",
                    ScheduleId = schedule.Id,
                    CourseName = schedule.Course?.Name ?? "Unknown Course",
                    ClassDate = schedule.ClassDate,
                    StartTime = schedule.StartTime,
                    EndTime = schedule.EndTime,
                    ReportReason = request.Reason,
                    ReportStatus = "Pending",
                    ReportTime = currentTime,
                    ReviewedByAcademicManagerId = academicManagerId,
                    ReviewedByAcademicManagerName = academicManager?.FullName
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        // API 2: Academic Manager loads pending teacher attendance reports
        [HttpGet("pending-teacher-attendance-reports")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(List<PendingTeacherAttendanceResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetPendingTeacherAttendanceReports()
        {
            try
            {
                var academicManagerIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(academicManagerIdClaim) || !long.TryParse(academicManagerIdClaim, out var academicManagerId))
                    return Unauthorized(new { error = true, message = "Invalid academic manager authentication" });

                // Get all pending teacher attendance reports assigned to this Academic Manager
                var pendingReports = await _taRepository.Query()
                    .Include(ta => ta.Teacher)
                    .Include(ta => ta.Schedule)
                    .ThenInclude(s => s.Course)
                    .ThenInclude(c => c.Subject)
                    .Include(ta => ta.Schedule.Room)
                    .Where(ta => ta.ReportStatus == "Pending" && ta.ReviewedByAcademicManagerId == academicManagerId)
                    .OrderBy(ta => ta.ReportTime)
                    .ToListAsync();

                var response = pendingReports.Select(ta => new PendingTeacherAttendanceResponse
                {
                    Id = ta.Id,
                    TeacherId = ta.TeacherId,
                    TeacherName = ta.Teacher?.FullName ?? "Unknown",
                    TeacherEmail = ta.Teacher?.Email ?? "Unknown",
                    ScheduleId = ta.ScheduleId,
                    CourseName = ta.Schedule?.Course?.Name ?? "Unknown Course",
                    SubjectName = ta.Schedule?.Course?.Subject?.Name ?? "Unknown Subject",
                    ClassDate = ta.Schedule?.ClassDate ?? DateTime.MinValue,
                    StartTime = ta.Schedule?.StartTime ?? TimeSpan.Zero,
                    EndTime = ta.Schedule?.EndTime ?? TimeSpan.Zero,
                    RoomName = ta.Schedule?.Room?.Name ?? "Unknown Room",
                    CheckInTime = ta.CheckInTime,
                    Status = ta.Status ?? "Unknown",
                    ReportReason = ta.ReportReason ?? "No reason provided",
                    ReportStatus = ta.ReportStatus ?? "Unknown",
                    ReportTime = ta.ReportTime ?? DateTime.MinValue
                }).ToList();

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        // API 3: Academic Manager approves or rejects teacher attendance report
        [HttpPut("approve-teacher-attendance")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(TeacherAttendanceApprovalResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> ApproveTeacherAttendance([FromBody] TeacherAttendanceApprovalRequest request)
        {
            try
            {
                var academicManagerIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(academicManagerIdClaim) || !long.TryParse(academicManagerIdClaim, out var academicManagerId))
                    return Unauthorized(new { error = true, message = "Invalid academic manager authentication" });

                // Find the teacher attendance record
                var teacherAttendance = await _taRepository.Query()
                    .Include(ta => ta.Teacher)
                    .Include(ta => ta.Schedule)
                    .ThenInclude(s => s.Course)
                    .Where(ta => ta.Id == request.TeacherAttendanceId)
                    .FirstOrDefaultAsync();

                if (teacherAttendance == null)
                    return NotFound(new { error = true, message = "Teacher attendance record not found" });

                // Verify this Academic Manager is assigned to review this report
                if (teacherAttendance.ReviewedByAcademicManagerId != academicManagerId)
                    return BadRequest(new { error = true, message = "You are not assigned to review this attendance report" });

                // Check if the report is still pending
                if (teacherAttendance.ReportStatus != "Pending")
                    return BadRequest(new { error = true, message = $"This attendance report has already been {teacherAttendance.ReportStatus.ToLower()}" });

                var previousStatus = teacherAttendance.Status;
                var now = DateTime.UtcNow.AddHours(7);

                // Update the attendance record based on approval/rejection
                if (request.IsApproved)
                {
                    // Calculate the proper status based on timing
                    var startDateTime = teacherAttendance.Schedule.ClassDate.Date + teacherAttendance.Schedule.StartTime;
                    var checkInTime = teacherAttendance.CheckInTime;

                    if (checkInTime <= startDateTime.AddMinutes(10))
                        teacherAttendance.Status = "Attended";
                    else
                        teacherAttendance.Status = "Lated";

                    teacherAttendance.ReportStatus = "Approved";
                }
                else
                {
                    teacherAttendance.Status = "Absent";
                    teacherAttendance.ReportStatus = "Rejected";
                }

                teacherAttendance.ReviewTime = now;
                teacherAttendance.UpdatedAt = now;

                await _taRepository.SaveChangesAsync();

                // Get Academic Manager info for response
                var academicManager = await _userManager.FindByIdAsync(academicManagerId.ToString());

                // Send notification to the teacher
                var approvalMessage = request.IsApproved ? "approved" : "rejected";
                var notificationMessage = $"Your attendance report for {teacherAttendance.Schedule?.Course?.Name} on {teacherAttendance.Schedule?.ClassDate:yyyy-MM-dd} has been {approvalMessage}.";
                if (!string.IsNullOrEmpty(request.Comment))
                    notificationMessage += $" Comment: {request.Comment}";

                await _notificationService.NotifyUserAsync(
                    teacherAttendance.TeacherId,
                    notificationMessage
                );

                var response = new TeacherAttendanceApprovalResponse
                {
                    Success = true,
                    Message = $"Teacher attendance report {approvalMessage} successfully",
                    TeacherAttendanceId = teacherAttendance.Id,
                    TeacherId = teacherAttendance.TeacherId,
                    TeacherName = teacherAttendance.Teacher?.FullName ?? "Unknown",
                    PreviousStatus = previousStatus ?? "Unknown",
                    NewStatus = teacherAttendance.Status ?? "Unknown",
                    IsApproved = request.IsApproved,
                    ReviewedByAcademicManagerId = academicManagerId,
                    ReviewedByAcademicManagerName = academicManager?.FullName ?? "Unknown",
                    ReviewTime = now,
                    Comment = request.Comment
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = true, message = ex.Message });
            }
        }

        [HttpGet("schedule-attendance/{scheduleId}")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        [ProducesResponseType(typeof(ScheduleAttendanceDetailsResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetScheduleAttendanceDetails(long scheduleId)
        {
            try
            {
                // Get schedule details
                var schedule = await _scheduleRepository.Query()
                    .Where(s => s.Id == scheduleId && s.IsActive && !s.IsDeleted)
                    .Include(s => s.Course)
                    .Include(s => s.Teacher)
                    .Include(s => s.SubTeacher)
                    .Include(s => s.Room)
                    .FirstOrDefaultAsync();

                if (schedule == null)
                {
                    return NotFound(new { error = true, message = "Schedule not found" });
                }

                // Get teacher attendance for this schedule
                var teacherAttendances = await _taRepository.Query()
                    .Where(ta => ta.ScheduleId == scheduleId)
                    .Include(ta => ta.Teacher)
                    .Include(ta => ta.Schedule)
                        .ThenInclude(s => s.Course)
                    .ToListAsync();

                // Get student attendances for this schedule
                var studentAttendances = await _studentAttendanceRepository.Query()
                    .Where(sa => sa.ScheduleId == scheduleId)
                    .Include(sa => sa.Student)
                    .Include(sa => sa.Schedule)
                        .ThenInclude(s => s.Course)
                    .ToListAsync();

                // Get all enrolled students for this course to show who didn't attend
                var enrolledStudents = await _enrollmentRepository.Query()
                    .Where(e => e.CourseId == schedule.CourseId && e.IsActive)
                    .Include(e => e.Student)
                    .ToListAsync();

                // Calculate schedule time for attendance status evaluation
                var currentTime = DateTime.UtcNow.AddHours(7); // Vietnam time
                var scheduleDateTime = schedule.ClassDate.Date + schedule.StartTime;
                var scheduleEndTime = schedule.ClassDate.Date + schedule.EndTime;

                // Build teacher attendance response with proper status handling
                var teacherAttendanceData = new List<ScheduleTeacherAttendanceResponse>();

                // Check if primary teacher has attendance record
                var primaryTeacherAttendance = teacherAttendances.FirstOrDefault(ta => ta.TeacherId == schedule.TeacherId);
                if (primaryTeacherAttendance != null)
                {
                    teacherAttendanceData.Add(new ScheduleTeacherAttendanceResponse
                    {
                        Id = primaryTeacherAttendance.Id,
                        TeacherId = primaryTeacherAttendance.TeacherId,
                        TeacherName = primaryTeacherAttendance.Teacher?.FullName ?? schedule.Teacher?.FullName ?? "Unknown",
                        CheckInTime = primaryTeacherAttendance.CheckInTime,
                        IsPresent = primaryTeacherAttendance.IsPresent,
                        Status = primaryTeacherAttendance.Status ?? "Unknown",
                        VerificationMethod = primaryTeacherAttendance.VerificationMethod,
                        ReportTime = primaryTeacherAttendance.ReportTime,
                        ReportReason = primaryTeacherAttendance.ReportReason,
                        ReportStatus = primaryTeacherAttendance.ReportStatus,
                        ReviewedByAcademicManagerId = primaryTeacherAttendance.ReviewedByAcademicManagerId,
                        ReviewTime = primaryTeacherAttendance.ReviewTime,
                        CreatedAt = primaryTeacherAttendance.CreatedAt,
                        UpdatedAt = primaryTeacherAttendance.UpdatedAt
                    });
                }
                else
                {
                    // Primary teacher has no attendance record - determine status based on schedule time
                    string status;
                    bool isPresent = false;

                    if (currentTime < scheduleDateTime)
                    {
                        // Class hasn't started yet
                        status = "NotYet";
                    }
                    else if (currentTime > scheduleEndTime)
                    {
                        // Class has ended and teacher didn't take attendance
                        status = "Absent";
                    }
                    else
                    {
                        // Class is currently ongoing but teacher hasn't taken attendance yet
                        status = "NotYet";
                    }

                    teacherAttendanceData.Add(new ScheduleTeacherAttendanceResponse
                    {
                        Id = 0, // No actual attendance record
                        TeacherId = schedule.TeacherId,
                        TeacherName = schedule.Teacher?.FullName ?? "Unknown",
                        CheckInTime = DateTime.MinValue,
                        CheckOutTime = null,
                        IsPresent = isPresent,
                        Status = status,
                        VerificationMethod = null,
                        ReportTime = null,
                        ReportReason = null,
                        ReportStatus = null,
                        ReviewedByAcademicManagerId = null,
                        ReviewTime = null,
                        CreatedAt = DateTime.MinValue,
                        UpdatedAt = DateTime.MinValue
                    });
                }

                // Check if sub teacher has attendance record (if sub teacher exists)
                if (schedule.SubTeacherId.HasValue)
                {
                    var subTeacherAttendance = teacherAttendances.FirstOrDefault(ta => ta.TeacherId == schedule.SubTeacherId.Value);
                    if (subTeacherAttendance != null)
                    {
                        teacherAttendanceData.Add(new ScheduleTeacherAttendanceResponse
                        {
                            Id = subTeacherAttendance.Id,
                            TeacherId = subTeacherAttendance.TeacherId,
                            TeacherName = subTeacherAttendance.Teacher?.FullName ?? schedule.SubTeacher?.FullName ?? "Unknown",
                            CheckInTime = subTeacherAttendance.CheckInTime,
                            IsPresent = subTeacherAttendance.IsPresent,
                            Status = subTeacherAttendance.Status ?? "Unknown",
                            VerificationMethod = subTeacherAttendance.VerificationMethod,
                            ReportTime = subTeacherAttendance.ReportTime,
                            ReportReason = subTeacherAttendance.ReportReason,
                            ReportStatus = subTeacherAttendance.ReportStatus,
                            ReviewedByAcademicManagerId = subTeacherAttendance.ReviewedByAcademicManagerId,
                            ReviewTime = subTeacherAttendance.ReviewTime,
                            CreatedAt = subTeacherAttendance.CreatedAt,
                            UpdatedAt = subTeacherAttendance.UpdatedAt
                        });
                    }
                    else
                    {
                        // Sub teacher has no attendance record - determine status based on schedule time
                        string status;
                        bool isPresent = false;

                        if (currentTime < scheduleDateTime)
                        {
                            // Class hasn't started yet
                            status = "NotYet";
                        }
                        else if (currentTime > scheduleEndTime)
                        {
                            // Class has ended and sub teacher didn't take attendance
                            status = "Absent";
                        }
                        else
                        {
                            // Class is currently ongoing but sub teacher hasn't taken attendance yet
                            status = "NotYet";
                        }

                        teacherAttendanceData.Add(new ScheduleTeacherAttendanceResponse
                        {
                            Id = 0, // No actual attendance record
                            TeacherId = schedule.SubTeacherId.Value,
                            TeacherName = schedule.SubTeacher?.FullName ?? "Unknown",
                            CheckInTime = DateTime.MinValue,
                            CheckOutTime = null,
                            IsPresent = isPresent,
                            Status = status,
                            VerificationMethod = null,
                            ReportTime = null,
                            ReportReason = null,
                            ReportStatus = null,
                            ReviewedByAcademicManagerId = null,
                            ReviewTime = null,
                            CreatedAt = DateTime.MinValue,
                            UpdatedAt = DateTime.MinValue
                        });
                    }
                }

                // Build student attendance response with all enrolled students
                var studentAttendanceData = enrolledStudents.Select(enrollment => 
                {
                    var attendance = studentAttendances.FirstOrDefault(sa => sa.StudentId == enrollment.StudentId);
                    return new ScheduleStudentAttendanceResponse
                    {
                        StudentId = enrollment.StudentId,
                        StudentName = enrollment.Student?.FullName ?? "Unknown",
                        StudentCode = enrollment.Student?.UserName ?? "Unknown",
                        AttendanceId = attendance?.Id,
                        AttendanceTime = attendance?.AttendanceTime,
                        IsPresent = attendance?.IsPresent ?? false,
                        VerificationMethod = attendance?.VerificationMethod ?? "Not Recorded",
                        HasAttendanceRecord = attendance != null,
                        CreatedAt = attendance?.CreatedAt
                    };
                }).OrderBy(s => s.StudentName).ToList();

                var response = new ScheduleAttendanceDetailsResponse
                {
                    ScheduleId = schedule.Id,
                    CourseId = schedule.CourseId,
                    CourseName = schedule.Course?.Name ?? "Unknown",
                    ClassDate = schedule.ClassDate,
                    StartTime = schedule.StartTime,
                    EndTime = schedule.EndTime,
                    RoomName = schedule.Room?.Name ?? "Unknown",
                    Status = schedule.Status.ToString(),
                    PrimaryTeacherId = schedule.TeacherId,
                    PrimaryTeacherName = schedule.Teacher?.FullName ?? "Unknown",
                    SubTeacherId = schedule.SubTeacherId,
                    SubTeacherName = schedule.SubTeacher?.FullName,
                    TeacherAttendances = teacherAttendanceData,
                    StudentAttendances = studentAttendanceData,
                    AttendanceStatistics = new ScheduleAttendanceStatistics
                    {
                        TotalEnrolledStudents = enrolledStudents.Count,
                        PresentStudents = studentAttendanceData.Count(s => s.IsPresent),
                        AbsentStudents = studentAttendanceData.Count(s => !s.IsPresent),
                        AttendanceRate = enrolledStudents.Count > 0 
                            ? Math.Round((double)studentAttendanceData.Count(s => s.IsPresent) / enrolledStudents.Count * 100, 2) 
                            : 0,
                        TotalTeachers = teacherAttendanceData.Count,
                        PresentTeachers = teacherAttendanceData.Count(t => t.IsPresent),
                        TeacherAttendanceRate = teacherAttendanceData.Count > 0 
                            ? Math.Round((double)teacherAttendanceData.Count(t => t.IsPresent) / teacherAttendanceData.Count * 100, 2) 
                            : 0
                    }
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