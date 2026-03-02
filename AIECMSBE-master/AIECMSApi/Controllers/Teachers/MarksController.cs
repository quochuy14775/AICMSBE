using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.DTOs.Responses;
using AIECMSApi.DTOs.Responses.Academic;
using AIECMSApi.Extensions;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Controllers.Teachers
{
    [Route("api/[controller]")]
    public class MarksController : BaseController<Mark>
    {
        private readonly IRepository<Course> _courseRepo;
        private readonly IRepository<Student> _studentRepo;
        private readonly IRepository<MarkColumn> _markColumnRepo;
        private readonly IRepository<Enrollment> _enrollmentRepo;
        private readonly IRepository<StudentAttendance> _studentAttendanceRepo;
        private readonly IRepository<Schedule> _scheduleRepo;

        public MarksController(
            IRepository<Mark> markRepo,
            IRepository<Course> courseRepo,
            IRepository<Student> studentRepo,
            IRepository<MarkColumn> markColumnRepo,
            IRepository<Enrollment> enrollmentRepo,
            IRepository<StudentAttendance> studentAttendanceRepo,
            IRepository<Schedule> scheduleRepo,
            ICurrentUser currentUser)
            : base(markRepo, currentUser)
        {
            _courseRepo = courseRepo;
            _studentRepo = studentRepo;
            _markColumnRepo = markColumnRepo;
            _enrollmentRepo = enrollmentRepo;
            _studentAttendanceRepo = studentAttendanceRepo;
            _scheduleRepo = scheduleRepo;
        }

        /// <summary>
        /// Get all courses that the current teacher is teaching
        /// </summary>
        [HttpGet("courses")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        public IActionResult GetTeacherCourses(ODataQueryOptions<Course> queryOptions)
        {
            var teacherId = GetTeacherId()!.Value;

            var queryable = _courseRepo.Query()
                .Include(c => c.Subject)
                .Where(c => c.IsActive && c.MainTeacherId == teacherId);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<CourseResponse>
            {
                Count = count,
                Value = vm.Select(c => new CourseResponse(c))
            };

            return Ok(response);
        }

        /// <summary>
        /// Get mark summary for a specific course including all students and their marks
        /// </summary>
        [HttpGet("courses/{courseId}")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        public async Task<IActionResult> GetCourseMarkSummary(long courseId)
        {
            var teacherId = GetTeacherId()!.Value;

            // Verify teacher owns this course
            var course = await _courseRepo.Query()
                .Include(c => c.Subject)
                .FirstOrDefaultAsync(c => c.Id == courseId && c.IsActive && c.MainTeacherId == teacherId);

            if (course == null)
                return NotFound("Course not found or you don't have permission to access it.");

            // Get mark type for this course's subject
            var markType = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                .Select(mc => mc.MarkType)
                .FirstOrDefaultAsync();

            // Get mark columns for this course's mark type
            var markColumns = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                .ToListAsync();

            // Get all students enrolled in this course via Enrollment
            var students = await _enrollmentRepo.Query()
                .Where(e => e.CourseId == courseId && e.IsActive)
                .Select(e => e.Student)
                .Where(s => s.IsActive)
                .ToListAsync();

            // Get all marks for this course
            var marks = await _baseRepository.Query()
                .Include(m => m.Student)
                .Include(m => m.MarkColumn)
                .Where(m => m.CourseId == courseId)
                .ToListAsync();

            // Create student responses with attendance and pass status
            var studentResponses = new List<StudentMarkDetailResponse>();
            foreach (var student in students)
            {
                var studentMarks = marks.Where(m => m.StudentId == student.Id).ToList();
                var attendancePercentage = await CalculateAttendancePercentageAsync(student.Id, courseId);

                studentResponses.Add(new StudentMarkDetailResponse(student, studentMarks,
                    markColumns.OrderBy(mc => mc.DisplayOrder).Select(mc => new SubjectMarkColumnResponse(mc)).ToList(),
                    markType?.PassPercentage, attendancePercentage));
            }

            var response = new CourseMarkSummaryResponse(course, studentResponses, markColumns, markType);

            return Ok(response);
        }

        /// <summary>
        /// Get detailed marks for a specific student in a course
        /// </summary>
        [HttpGet("courses/{courseId}/{studentId}")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        public async Task<IActionResult> GetStudentMarkDetail(long courseId, long studentId)
        {
            var teacherId = GetTeacherId()!.Value;

            // Verify teacher owns this course
            var course = await _courseRepo.Query()
                .Include(c => c.Subject)
                .FirstOrDefaultAsync(c => c.Id == courseId && c.IsActive && c.MainTeacherId == teacherId);

            if (course == null)
                return NotFound("Course not found or you don't have permission to access it.");

            // Verify student is enrolled in this course via Enrollment
            var student = await _enrollmentRepo.Query()
                .Where(e => e.StudentId == studentId && e.CourseId == courseId && e.IsActive)
                .Select(e => e.Student)
                .FirstOrDefaultAsync(s => s.IsActive);

            if (student == null)
                return NotFound("Student not found or not enrolled in this course.");

            // Get marks for this student in this course
            var marks = await _baseRepository.Query()
                .Include(m => m.MarkColumn)
                .Where(m => m.CourseId == courseId && m.StudentId == studentId)
                .ToListAsync();

            // Get mark columns for this course's mark type
            var markColumns = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                .ToListAsync();

            // Get mark type for pass percentage
            var markType = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                .Select(mc => mc.MarkType)
                .FirstOrDefaultAsync();

            // Calculate attendance percentage
            var attendancePercentage = await CalculateAttendancePercentageAsync(studentId, courseId);

            var response = new StudentMarkDetailResponse(student, marks,
                markColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList(),
                markType?.PassPercentage, attendancePercentage);

            return Ok(response);
        }

        /// <summary>
        /// Create or update marks - supports multiple mark columns per student
        /// </summary>
        [HttpPost]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        public async Task<IActionResult> CreateOrUpdateMarks([FromBody] MultipleMarksRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var teacherId = GetTeacherId()!.Value;

            // Verify teacher owns this course
            var course = await _courseRepo.Query()
                .FirstOrDefaultAsync(c => c.Id == model.CourseId && c.IsActive && c.MainTeacherId == teacherId);

            if (course == null)
                return NotFound("Course not found or you don't have permission to access it.");

            // Get all unique student IDs and mark column IDs from the request
            var studentIds = model.Students.Select(s => s.StudentId).Distinct().ToList();
            var markColumnIds = model.Students
                .SelectMany(s => s.Marks.Select(m => m.MarkColumnId))
                .Distinct()
                .ToList();

            // Get existing marks for all combinations
            var existingMarks = await _baseRepository.Query()
                .Where(m => studentIds.Contains(m.StudentId)
                          && m.CourseId == model.CourseId
                          && markColumnIds.Contains(m.MarkColumnId))
                .ToListAsync();

            // Check if any existing marks are active
            if (existingMarks.Any(m => m.IsActive))
                return BadRequest("Cannot update marks because some marks are already active.");

            var newMarks = new List<Mark>();
            var updatedMarks = new List<Mark>();
            var errors = new List<string>();

            foreach (var student in model.Students)
            {
                foreach (var markData in student.Marks)
                {
                    var existingMark = existingMarks.FirstOrDefault(m =>
                        m.StudentId == student.StudentId &&
                        m.MarkColumnId == markData.MarkColumnId);

                    if (existingMark != null)
                    {
                        // Update existing mark
                        existingMark.Score = markData.Score;
                        existingMark.UpdatedAt = DateTime.UtcNow;
                        updatedMarks.Add(existingMark);
                    }
                    else
                    {
                        // Create new mark - validate first
                        var markRequest = new MarkRequest
                        {
                            StudentId = student.StudentId,
                            CourseId = model.CourseId,
                            MarkColumnId = markData.MarkColumnId,
                            Score = markData.Score
                        };

                        var check = await markRequest.CheckMarkRuleAsync(_baseRepository, _courseRepo, _studentRepo, _markColumnRepo, _enrollmentRepo);
                        if (!check.Success)
                        {
                            errors.Add($"Student ID {student.StudentId}, Mark Column ID {markData.MarkColumnId}: {check.Value}");
                            continue;
                        }

                        newMarks.Add(markRequest.GetMark());
                    }
                }
            }

            // If there are validation errors, return them
            if (errors.Any())
                return BadRequest(new { Errors = errors });

            // Add new marks
            if (newMarks.Count > 0)
            {
                _baseRepository.AddRange(newMarks);
            }

            await _baseRepository.SaveChangesAsync();

            var allMarks = newMarks.Concat(updatedMarks).ToList();
            return Ok(new
            {
                Message = $"Successfully processed {allMarks.Count} marks for {model.Students.Count} students.",
                NewMarks = newMarks.Count,
                UpdatedMarks = updatedMarks.Count,
                Marks = allMarks.Select(m => new MarkResponse(m))
            });
        }

        /// <summary>
        /// Toggle active status for all marks in a course
        /// </summary>
        [HttpPut("courses/{courseId}/toggle-active")]
        [Authorize(Roles = nameof(RoleIds.Teacher))]
        public async Task<IActionResult> ToggleMarksActive(long courseId, [FromBody] ToggleMarkActiveRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var teacherId = GetTeacherId()!.Value;

            // Verify teacher owns this course
            var course = await _courseRepo.Query()
                .FirstOrDefaultAsync(c => c.Id == courseId && c.IsActive && c.MainTeacherId == teacherId);

            if (course == null)
                return NotFound("Course not found or you don't have permission to access it.");

            model.CourseId = courseId; // Ensure course ID matches route parameter

            var check = await model.CheckToggleActiveRuleAsync(_baseRepository, _courseRepo, _enrollmentRepo);
            if (!check.Success)
                return BadRequest(check.Value);

            // Get all marks for this course
            var marks = await _baseRepository.Query()
                .Where(m => m.CourseId == courseId)
                .ToListAsync();

            foreach (var mark in marks)
            {
                mark.IsActive = model.IsActive;
                mark.UpdatedAt = DateTime.UtcNow;
            }

            await _baseRepository.SaveChangesAsync();

            return Ok(new { Message = $"Successfully {(model.IsActive ? "activated" : "deactivated")} {marks.Count} marks.", Count = marks.Count });
        }

        /// <summary>
        /// Get course mark summary (Academic role only)
        /// </summary>
        [HttpGet("academic/{courseId}")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> GetCourseMarkSummaryAcademic(long courseId)
        {
            // Academic can access any course, so no teacher ownership check needed
            var course = await _courseRepo.Query()
                .Include(c => c.Subject)
                .Include(c => c.MainTeacher)
                .FirstOrDefaultAsync(c => c.Id == courseId && c.IsActive);

            if (course == null)
                return NotFound("Course not found.");

            // Get mark type for this course's subject
            var markType = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                .Select(mc => mc.MarkType)
                .FirstOrDefaultAsync();

            // Get mark columns for this course's mark type
            var markColumns = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                .ToListAsync();

            // Get all students enrolled in this course via Enrollment
            var students = await _enrollmentRepo.Query()
                .Where(e => e.CourseId == courseId && e.IsActive)
                .Select(e => e.Student)
                .Where(s => s.IsActive)
                .ToListAsync();

            // Get all marks for this course
            var marks = await _baseRepository.Query()
                .Include(m => m.Student)
                .Include(m => m.MarkColumn)
                .Where(m => m.CourseId == courseId)
                .ToListAsync();

            // Create student responses with attendance and pass status
            var studentResponses = new List<StudentMarkDetailResponse>();
            foreach (var student in students)
            {
                var studentMarks = marks.Where(m => m.StudentId == student.Id).ToList();
                var attendancePercentage = await CalculateAttendancePercentageAsync(student.Id, courseId);

                studentResponses.Add(new StudentMarkDetailResponse(student, studentMarks,
                    markColumns.OrderBy(mc => mc.DisplayOrder).Select(mc => new SubjectMarkColumnResponse(mc)).ToList(),
                    markType?.PassPercentage, attendancePercentage));
            }

            var response = new CourseMarkSummaryResponse(course, studentResponses, markColumns, markType);

            return Ok(response);
        }

        /// <summary>
        /// Get student mark detail (Academic role only)
        /// </summary>
        [HttpGet("academic/{courseId}/{studentId}")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> GetStudentMarkDetailAcademic(long courseId, long studentId)
        {
            // Academic can access any course, so no teacher ownership check needed
            var course = await _courseRepo.Query()
                .Include(c => c.Subject)
                .Include(c => c.MainTeacher)
                .FirstOrDefaultAsync(c => c.Id == courseId && c.IsActive);

            if (course == null)
                return NotFound("Course not found.");

            // Verify student is enrolled in this course via Enrollment
            var student = await _enrollmentRepo.Query()
                .Where(e => e.StudentId == studentId && e.CourseId == courseId && e.IsActive)
                .Select(e => e.Student)
                .FirstOrDefaultAsync(s => s.IsActive);

            if (student == null)
                return NotFound("Student not found or not enrolled in this course.");

            // Get marks for this student in this course
            var marks = await _baseRepository.Query()
                .Include(m => m.MarkColumn)
                .Where(m => m.CourseId == courseId && m.StudentId == studentId)
                .ToListAsync();

            // Get mark columns for this course's mark type
            var markColumns = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                .ToListAsync();

            // Get mark type for pass percentage
            var markType = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                .Select(mc => mc.MarkType)
                .FirstOrDefaultAsync();

            // Calculate attendance percentage
            var attendancePercentage = await CalculateAttendancePercentageAsync(studentId, courseId);

            var response = new StudentMarkDetailResponse(student, marks,
                markColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList(),
                markType?.PassPercentage, attendancePercentage);

            return Ok(response);
        }

        /// <summary>
        /// Get students with search optimization (Academic role only)
        /// Optimized for search-based queries with automatic result limiting
        /// </summary>
        [HttpGet("academic/students")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public IActionResult GetAcademicStudents(ODataQueryOptions<Student> queryOptions, string? keyword = null)
        {
            var queryable = _studentRepo.Query()
                .Where(s => s.IsActive);

            // If keyword is provided, apply search filter and limit results
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                queryable = queryable.Where(s =>
                    (s.FullName != null && s.FullName.ToLower().Contains(keyword.ToLower())) ||
                    (s.UserName != null && s.UserName.ToLower().Contains(keyword.ToLower())) ||
                    (s.Email != null && s.Email.ToLower().Contains(keyword.ToLower())))
                    .OrderBy(s => s.FullName)
                    .Take(10);

                var searchResults = queryable.Select(s => new
                {
                    value = s.Id,
                    label = s.FullName,
                    studentId = s.Id,
                    studentName = s.FullName,
                    studentCode = s.UserName,
                    email = s.Email
                }).ToList();

                return Ok(searchResults);
            }

            // Apply OData options for non-search queries
            var (count, students) = queryable.AppendQueryOptions(queryOptions);

            // For search-like OData filters, limit to 10 results
            var isSearchQuery = queryOptions.Filter?.RawValue?.Contains("contains") == true;
            if (isSearchQuery)
            {
                students = students.Take(10);
            }

            var response = students.Select(s => new
            {
                value = s.Id,
                label = s.FullName,
                studentId = s.Id,
                studentName = s.FullName,
                studentCode = s.UserName,
                email = s.Email
            });

            return Ok(response);
        }

        /// <summary>
        /// Get comprehensive marks report for any student (Academic role only)
        /// </summary>
        [HttpGet("academic/student/{studentId}/report")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> GetAcademicStudentMarkReport(long studentId, ODataQueryOptions<Course> queryOptions)
        {
            // Academic can access any student, so no ownership check needed
            var student = await _studentRepo.Query()
                .FirstOrDefaultAsync(s => s.Id == studentId && s.IsActive);

            if (student == null)
                return NotFound("Student not found.");

            // Get all courses the student is enrolled in with OData filtering support
            var coursesQuery = _enrollmentRepo.Query()
                .Where(e => e.StudentId == studentId && e.IsActive)
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .Where(e => e.Course.IsActive)
                .Select(e => e.Course);

            // Apply OData query options for filtering
            var (count, filteredCourses) = coursesQuery.AppendQueryOptions(queryOptions);
            var courses = filteredCourses.ToList();

            var courseMarks = new List<CourseMarkDetail>();

            foreach (var course in courses)
            {
                // Get mark type for this course's subject
                var markType = await _markColumnRepo.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                    .Select(mc => mc.MarkType)
                    .FirstOrDefaultAsync();

                // Get mark columns for this course's mark type
                var markColumns = await _markColumnRepo.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                    .OrderBy(mc => mc.DisplayOrder)
                    .ToListAsync();

                // Get marks for this student in this course (only active marks)
                var marks = await _baseRepository.Query()
                    .Include(m => m.MarkColumn)
                    .Where(m => m.CourseId == course.Id &&
                               m.StudentId == studentId &&
                               m.IsActive)
                    .ToListAsync();

                // Calculate attendance percentage
                var attendancePercentage = await CalculateAttendancePercentageAsync(studentId, course.Id);

                // Create course mark detail
                var markColumnsResponse = markColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList();
                var courseMarkDetail = new CourseMarkDetail(course, marks, markColumnsResponse,
                    markType?.PassPercentage, attendancePercentage);

                courseMarks.Add(courseMarkDetail);
            }

            var response = new StudentMarkReportResponse(student, courseMarks);
            return Ok(response);
        }

        /// <summary>
        /// Get all available courses for course selection for any student (Academic role only)
        /// </summary>
        [HttpGet("academic/student/{studentId}/courses-for-selection")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public IActionResult GetAcademicStudentCoursesForSelection(long studentId, ODataQueryOptions<Course> queryOptions)
        {
            // Academic can access any student, so no ownership check needed
            var studentExists = _studentRepo.Query()
                .Any(s => s.Id == studentId && s.IsActive);

            if (!studentExists)
                return NotFound("Student not found.");

            var queryable = _enrollmentRepo.Query()
                .Where(e => e.StudentId == studentId && e.IsActive)
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .Where(e => e.Course.IsActive)
                .Select(e => e.Course);

            var (count, courses) = queryable.AppendQueryOptions(queryOptions);

            var response = courses.Select(c => new
            {
                value = c.Id,
                label = $"{c.Name} - {c.Subject.Name} ({c.MainTeacher.FullName})"
            });

            return Ok(response);
        }



        /// <summary>
        /// Get all courses that the current student is enrolled in
        /// </summary>
        [HttpGet("student")]
        [Authorize(Roles = nameof(RoleIds.Student))]
        public IActionResult GetStudentCourses(ODataQueryOptions<Course> queryOptions)
        {
            var studentId = GetStudentId();

            var queryable = _enrollmentRepo.Query()
                .Where(e => e.StudentId == studentId && e.IsActive)
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .Where(e => e.Course.IsActive)
                .Select(e => e.Course);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<CourseResponse>
            {
                Count = count,
                Value = vm.Select(c => new CourseResponse(c))
            };

            return Ok(response);
        }

        /// <summary>
        /// Get all available courses for course selection (for filtering purposes)
        /// </summary>
        [HttpGet("student/courses-for-selection")]
        [Authorize(Roles = nameof(RoleIds.Student))]
        public IActionResult GetStudentCoursesForSelection(ODataQueryOptions<Course> queryOptions)
        {
            var studentId = GetStudentId();

            var queryable = _enrollmentRepo.Query()
                .Where(e => e.StudentId == studentId && e.IsActive)
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .Where(e => e.Course.IsActive)
                .Select(e => e.Course);

            var (count, courses) = queryable.AppendQueryOptions(queryOptions);

            var response = courses.Select(c => new
            {
                value = c.Id,
                label = $"{c.Name} - {c.Subject.Name} ({c.MainTeacher.FullName})"
            });

            return Ok(response);
        }

        /// <summary>
        /// Get comprehensive marks report for the current student (following attendance page pattern)
        /// </summary>
        [HttpGet("student/report")]
        [Authorize(Roles = nameof(RoleIds.Student))]
        public async Task<IActionResult> GetStudentMarkReport(ODataQueryOptions<Course> queryOptions)
        {
            var studentId = GetStudentId();

            // Get student info
            var student = await _studentRepo.Query()
                .FirstOrDefaultAsync(s => s.Id == studentId && s.IsActive);

            if (student == null)
                return NotFound("Student not found.");

            // Get all courses the student is enrolled in with OData filtering support
            var coursesQuery = _enrollmentRepo.Query()
                .Where(e => e.StudentId == studentId && e.IsActive)
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .Where(e => e.Course.IsActive)
                .Select(e => e.Course);

            // Apply OData query options for filtering
            var (count, filteredCourses) = coursesQuery.AppendQueryOptions(queryOptions);
            var courses = filteredCourses.ToList();

            var courseMarks = new List<CourseMarkDetail>();

            foreach (var course in courses)
            {
                // Get mark type for this course's subject
                var markType = await _markColumnRepo.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                    .Select(mc => mc.MarkType)
                    .FirstOrDefaultAsync();

                // Get mark columns for this course's mark type
                var markColumns = await _markColumnRepo.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                    .OrderBy(mc => mc.DisplayOrder)
                    .ToListAsync();

                // Get marks for this student in this course (only active marks)
                var marks = await _baseRepository.Query()
                    .Include(m => m.MarkColumn)
                    .Where(m => m.CourseId == course.Id &&
                               m.StudentId == studentId &&
                               m.IsActive)
                    .ToListAsync();

                // Calculate attendance percentage
                var attendancePercentage = await CalculateAttendancePercentageAsync(studentId, course.Id);

                // Create course mark detail
                var markColumnsResponse = markColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList();
                var courseMarkDetail = new CourseMarkDetail(course, marks, markColumnsResponse,
                    markType?.PassPercentage, attendancePercentage);

                courseMarks.Add(courseMarkDetail);
            }

            var response = new StudentMarkReportResponse(student, courseMarks);
            return Ok(response);
        }

        /// <summary>
        /// Get mark summary for a specific course for the current student (only active marks)
        /// </summary>
        [HttpGet("student/{courseId}")]
        [Authorize(Roles = nameof(RoleIds.Student))]
        public async Task<IActionResult> GetStudentCourseMarkSummary(long courseId)
        {
            var studentId = GetStudentId();

            // Verify student is enrolled in this course
            var enrollment = await _enrollmentRepo.Query()
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .FirstOrDefaultAsync(e => e.StudentId == studentId &&
                                        e.CourseId == courseId &&
                                        e.IsActive &&
                                        e.Course.IsActive);

            if (enrollment == null)
                return NotFound("Course not found or you are not enrolled in this course.");

            var course = enrollment.Course;

            // Get mark type for this course's subject
            var markType = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                .Select(mc => mc.MarkType)
                .FirstOrDefaultAsync();

            // Get mark columns for this course's mark type
            var markColumns = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                .ToListAsync();

            // Get only ACTIVE marks for this student in this course
            var marks = await _baseRepository.Query()
                .Include(m => m.MarkColumn)
                .Where(m => m.CourseId == courseId &&
                           m.StudentId == studentId &&
                           m.IsActive)
                .ToListAsync();

            // Check if there are any marks for this student in this course (regardless of active status)
            var hasAnyMarks = await _baseRepository.Query()
                .AnyAsync(m => m.CourseId == courseId && m.StudentId == studentId);

            // If there are marks but none are active, return empty response
            if (hasAnyMarks && !marks.Any())
            {
                return Ok(new { Message = "Marks are not yet available for viewing." });
            }

            // Calculate attendance percentage
            var attendancePercentage = await CalculateAttendancePercentageAsync(studentId, courseId);

            // Get student info
            var student = await _studentRepo.Query()
                .FirstOrDefaultAsync(s => s.Id == studentId);

            if (student == null)
                return NotFound("Student not found.");

            var response = new StudentMarkDetailResponse(student, marks,
                markColumns.OrderBy(mc => mc.DisplayOrder).Select(mc => new SubjectMarkColumnResponse(mc)).ToList(),
                markType?.PassPercentage, attendancePercentage);

            return Ok(response);
        }

        /// <summary>
        /// Get all students that belong to the current parent
        /// </summary>
        [HttpGet("parent/students")]
        [Authorize(Roles = nameof(RoleIds.Parent))]
        public IActionResult GetParentStudents()
        {
            var parentId = GetParentId();

            var students = _studentRepo.Query()
                .Where(s => s.ParentId == parentId && s.IsActive)
                .Select(s => new
                {
                    value = s.Id,
                    label = s.FullName,
                    studentId = s.Id,
                    studentName = s.FullName,
                    studentCode = s.UserName,
                    email = s.Email
                })
                .ToList();

            return Ok(students);
        }

        /// <summary>
        /// Get all available courses for course selection for a specific student (parent access)
        /// </summary>
        [HttpGet("parent/{studentId}/courses-for-selection")]
        [Authorize(Roles = nameof(RoleIds.Parent))]
        public IActionResult GetParentStudentCoursesForSelection(long studentId, ODataQueryOptions<Course> queryOptions)
        {
            var parentId = GetParentId();

            // Verify the student belongs to this parent
            var studentExists = _studentRepo.Query()
                .Any(s => s.Id == studentId && s.ParentId == parentId && s.IsActive);

            if (!studentExists)
                return NotFound("Student not found or you don't have access to this student.");

            var queryable = _enrollmentRepo.Query()
                .Where(e => e.StudentId == studentId && e.IsActive)
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .Where(e => e.Course.IsActive)
                .Select(e => e.Course);

            var (count, courses) = queryable.AppendQueryOptions(queryOptions);

            var response = courses.Select(c => new
            {
                value = c.Id,
                label = $"{c.Name} - {c.Subject.Name} ({c.MainTeacher.FullName})"
            });

            return Ok(response);
        }

        /// <summary>
        /// Get comprehensive marks report for a specific student (parent access, only active marks)
        /// Supports OData filtering for course selection, status filtering, and date ranges
        /// </summary>
        [HttpGet("parent/{studentId}/report")]
        [Authorize(Roles = nameof(RoleIds.Parent))]
        public async Task<IActionResult> GetParentStudentMarkReport(long studentId, ODataQueryOptions<Course> queryOptions)
        {
            var parentId = GetParentId();

            // Verify the student belongs to this parent
            var student = await _studentRepo.Query()
                .FirstOrDefaultAsync(s => s.Id == studentId && s.ParentId == parentId && s.IsActive);

            if (student == null)
                return NotFound("Student not found or you don't have access to this student.");

            // Get all courses the student is enrolled in with OData filtering support
            var coursesQuery = _enrollmentRepo.Query()
                .Where(e => e.StudentId == studentId && e.IsActive)
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .Where(e => e.Course.IsActive)
                .Select(e => e.Course);

            // Apply OData query options for filtering
            var (count, filteredCourses) = coursesQuery.AppendQueryOptions(queryOptions);
            var courses = filteredCourses.ToList();

            var courseMarks = new List<CourseMarkDetail>();

            foreach (var course in courses)
            {
                // Get mark type for this course's subject
                var markType = await _markColumnRepo.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                    .Select(mc => mc.MarkType)
                    .FirstOrDefaultAsync();

                // Get mark columns for this course's mark type
                var markColumns = await _markColumnRepo.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                    .OrderBy(mc => mc.DisplayOrder)
                    .ToListAsync();

                // Get marks for this student in this course (only active marks)
                var marks = await _baseRepository.Query()
                    .Include(m => m.MarkColumn)
                    .Where(m => m.CourseId == course.Id &&
                               m.StudentId == studentId &&
                               m.IsActive)
                    .ToListAsync();

                // Calculate attendance percentage
                var attendancePercentage = await CalculateAttendancePercentageAsync(studentId, course.Id);

                // Create course mark detail
                var markColumnsResponse = markColumns.Select(mc => new SubjectMarkColumnResponse(mc)).ToList();
                var courseMarkDetail = new CourseMarkDetail(course, marks, markColumnsResponse,
                    markType?.PassPercentage, attendancePercentage);

                courseMarks.Add(courseMarkDetail);
            }

            var response = new StudentMarkReportResponse(student, courseMarks);
            return Ok(response);
        }

        /// <summary>
        /// Get all courses of all students that belong to the current parent
        /// </summary>
        [HttpGet("parent")]
        [Authorize(Roles = nameof(RoleIds.Parent))]
        public IActionResult GetParentStudentCourses(ODataQueryOptions<Enrollment> queryOptions)
        {
            var parentId = GetParentId();

            // Get all students of this parent
            var studentIds = _studentRepo.Query()
                .Where(s => s.ParentId == parentId && s.IsActive)
                .Select(s => s.Id);

            if (!studentIds.Any())
                return Ok(new ODataResponse<object> { Count = 0, Value = new List<object>() });

            // Get all enrollments for all students
            var queryable = _enrollmentRepo.Query()
                .Where(e => studentIds.Contains(e.StudentId) && e.IsActive)
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .Include(e => e.Student)
                .Where(e => e.Course.IsActive);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<ParentStudentCourseResponse>
            {
                Count = count,
                Value = vm.Select(e => new ParentStudentCourseResponse(e.Student, e.Course))
            };

            return Ok(response);
        }

        /// <summary>
        /// Get mark summary for a specific course for a student (parent access, only active marks)
        /// </summary>
        [HttpGet("parent/{studentId}/{courseId}")]
        [Authorize(Roles = nameof(RoleIds.Parent))]
        public async Task<IActionResult> GetParentStudentCourseMarkSummary(long studentId, long courseId)
        {
            var parentId = GetParentId();

            // Verify the student belongs to this parent
            var student = await _studentRepo.Query()
                .FirstOrDefaultAsync(s => s.Id == studentId && s.ParentId == parentId && s.IsActive);

            if (student == null)
                return NotFound("Student not found or you don't have access to this student.");

            // Verify student is enrolled in this course
            var enrollment = await _enrollmentRepo.Query()
                .Include(e => e.Course)
                    .ThenInclude(c => c.Subject)
                .Include(e => e.Course)
                    .ThenInclude(c => c.MainTeacher)
                .FirstOrDefaultAsync(e => e.StudentId == studentId &&
                                        e.CourseId == courseId &&
                                        e.IsActive &&
                                        e.Course.IsActive);

            if (enrollment == null)
                return NotFound("Course not found or student is not enrolled in this course.");

            var course = enrollment.Course;

            // Get mark type for this course's subject
            var markType = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                .Select(mc => mc.MarkType)
                .FirstOrDefaultAsync();

            // Get mark columns for this course's mark type
            var markColumns = await _markColumnRepo.Query()
                .Where(mc => mc.MarkType.SubjectId == course.SubjectId && mc.IsActive)
                .ToListAsync();

            // Get only ACTIVE marks for this student in this course
            var marks = await _baseRepository.Query()
                .Include(m => m.MarkColumn)
                .Where(m => m.CourseId == courseId &&
                           m.StudentId == studentId &&
                           m.IsActive) // Only active marks
                .ToListAsync();

            // Check if there are any marks for this student in this course (regardless of active status)
            var hasAnyMarks = await _baseRepository.Query()
                .AnyAsync(m => m.CourseId == courseId && m.StudentId == studentId);

            // If there are marks but none are active, return empty response
            if (hasAnyMarks && !marks.Any())
            {
                return Ok(new { Message = "Marks are not yet available for viewing." });
            }

            // Calculate attendance percentage
            var attendancePercentage = await CalculateAttendancePercentageAsync(studentId, courseId);

            var response = new StudentMarkDetailResponse(student, marks,
                markColumns.OrderBy(mc => mc.DisplayOrder).Select(mc => new SubjectMarkColumnResponse(mc)).ToList(),
                markType?.PassPercentage, attendancePercentage);

            return Ok(response);
        }

        private long? GetTeacherId()
        {
            var user = _currentUser.GetCurrentUser();
            if (user is Teacher teacher)
            {
                return teacher.Id;
            }
            return null;
        }

        private long GetStudentId()
        {
            var user = _currentUser.GetCurrentUser();
            return ((Student)user).Id;
        }

        private long GetParentId()
        {
            var user = _currentUser.GetCurrentUser();
            return ((Parent)user).Id;
        }

        private async Task<double?> CalculateAttendancePercentageAsync(long studentId, long courseId)
        {
            var currentDateTime = DateTime.Now;

            // Get all schedules for this course and filter in memory for complex date operations
            var schedules = await _scheduleRepo.Query()
                .Where(s => s.CourseId == courseId)
                .Select(s => new { s.ClassDate, s.StartTime })
                .ToListAsync();

            // Filter schedules that have already occurred (in memory)
            var pastSchedules = schedules
                .Where(s => currentDateTime >= s.ClassDate.Add(s.StartTime))
                .Count();

            if (pastSchedules == 0)
                return null; // No schedules yet, treat as no attendance data

            // Get student's attendance records for this course
            var attendedCount = await _studentAttendanceRepo.Query()
                .Where(sa => sa.StudentId == studentId &&
                           sa.Schedule.CourseId == courseId &&
                           sa.IsPresent)
                .CountAsync();

            return Math.Round((double)attendedCount / pastSchedules * 100, 2);
        }
    }
}
