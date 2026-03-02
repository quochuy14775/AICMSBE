using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.DTOs.Responses;
using AIECMSApi.DTOs.Responses.Academic;
using AIECMSApi.DTOs.Responses.Users;
using AIECMSApi.Extensions;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Controllers.Academic
{
    [Route("api/[controller]")]
    public class EnrollmentsController : BaseController<Enrollment>
    {
        private readonly IRepository<Enrollment> _enrollmentRepository;
        private readonly UserManager<User> _userManager;
        private readonly IRepository<Course> _courseRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<Curriculum> _curriculumRepository;
        private readonly IRepository<LearningPath> _learningPathRepository;

        public EnrollmentsController(
            IRepository<Enrollment> enrollmentRepository,
            IRepository<Course> courseRepository,
            IRepository<User> userRepository,
            ICurrentUser currentUser, IRepository<Curriculum> curriculumRepository, UserManager<User> userManager, IRepository<LearningPath> learningPathRepository, IRepository<Schedule> scheduleRepository) : base(enrollmentRepository, currentUser)
        {
            _enrollmentRepository = enrollmentRepository;
            _courseRepository = courseRepository;
            _userRepository = userRepository;
            _curriculumRepository = curriculumRepository;
            _userManager = userManager;
            _learningPathRepository = learningPathRepository;
            _scheduleRepository = scheduleRepository;
        }

        [HttpGet]
        [Authorize(Roles = nameof(Academic))]
        public IActionResult Get([FromQuery] long? courseId, ODataQueryOptions<Enrollment> queryOptions)
        {
            var courseExists = _courseRepository.Query().Any(x => x.Id == courseId && !x.IsDeleted);
            if (!courseExists)
                return NotFound($"Course with id {courseId} not found.");

            var queryable = _enrollmentRepository.Query()
                .Include(e => e.Student)
                .Where(x => x.CourseId == courseId && x.Student.IsActive);
            
            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<EnrollmentResponse>
            {
                Count = count,
                Value = vm.Select(x => new EnrollmentResponse(x))
            };

            return Ok(response);
        }

        [HttpGet("{courseId}/{id}")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Get(long courseId, long id)
        {
            var enrollment = await _enrollmentRepository.Query()
                .Include(e => e.Student)
                .FirstOrDefaultAsync(e => e.Id == id && e.CourseId == courseId);
            if (enrollment == null)
                return NotFound($"Enrollment with id {id} and courseId {courseId} not found.");
            return Ok(new EnrollmentResponse(enrollment));
        }

        [HttpPost]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Post([FromBody] EnrollmentRequest model, long courseId)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);
            var course = await _courseRepository.Query().FirstOrDefaultAsync(x => x.Id == courseId && !x.IsDeleted);
            if (course == null)
                return NotFound($"Course with id {courseId} not found.");

            // Check business rule: prevent enroll if course is ongoing
            var businessRule = await EnrollmentExtensions.CheckBusinessRuleAsync(courseId, _scheduleRepository);
            if (!businessRule.Success)
                return BadRequest(businessRule.Message);

            var errors = new List<string>();
            var enrollments = new List<Enrollment>();
            foreach (var studentId in model.StudentIds.Distinct())
            {
                var studentCheck = await EnrollmentExtensions.CheckStudentExistsAsync(studentId, _userRepository);
                if (!studentCheck.Success)
                {
                    errors.Add($"StudentId {studentId}: {studentCheck.Message}");
                    continue;
                }
                var exists = await _enrollmentRepository.Query().AnyAsync(e => e.CourseId == courseId && e.StudentId == studentId);
                if (exists)
                {
                    errors.Add($"StudentId {studentId} is already enrolled in this course.");
                    continue;
                }
                var enrollment = new Enrollment
                {
                    StudentId = studentId,
                    CourseId = courseId,
                    EnrollmentDate = model.EnrollmentDate ?? DateTime.UtcNow,
                    IsActive = true
                };
                enrollments.Add(enrollment);
                _enrollmentRepository.Add(enrollment);
            }
            await _enrollmentRepository.SaveChangesAsync();
            var response = enrollments.Select(e => new EnrollmentResponse(e)).ToList();
            return Ok(new {  Enrollments = response });
        }
        

        [HttpPut("{id}")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Delete( long id)
        {
            var enrollment = await _enrollmentRepository.Query().FirstOrDefaultAsync(e => e.Id == id );
            if (enrollment == null)
                return NotFound();

            // Check business rule: prevent remove if course is ongoing
            var businessRule = await EnrollmentExtensions.CheckBusinessRuleAsync(enrollment.CourseId, _scheduleRepository);
            if (!businessRule.Success)
                return BadRequest(businessRule.Message);

            await _enrollmentRepository.DeleteAsync(enrollment);
            await _enrollmentRepository.SaveChangesAsync();
            return NoContent();
        }
        [HttpPut("disable")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Disable([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Include(e => e.Course)
                .Where(x => ids.Contains(x.Id) && x.IsActive)
                .ToListAsync();

            if (!entities.Any())
                return NotFound();

            // Check business rule for each enrollment
            foreach (var entity in entities)
            {
                var businessRule = await EnrollmentExtensions.CheckBusinessRuleAsync(entity.CourseId, _scheduleRepository);
                if (!businessRule.Success)
                    return BadRequest(businessRule.Message);
            }

            foreach (var entity in entities)
            {
                entity.IsActive = false;
            }

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("enable")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Enable([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Include(e => e.Course)
                .Where(x => ids.Contains(x.Id) && !x.IsActive)
                .ToListAsync();

            if (!entities.Any())
                return NotFound();

            // Check business rule for each enrollment
            foreach (var entity in entities)
            {
                var businessRule = await EnrollmentExtensions.CheckBusinessRuleAsync(entity.CourseId, _scheduleRepository);
                if (!businessRule.Success)
                    return BadRequest(businessRule.Message);
            }

            foreach (var entity in entities)
            {
                entity.IsActive = true;
            }

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }
        
        [Authorize(Roles = nameof(RoleIds.Academic))]
        [HttpGet("get-students")]
        public async Task<IActionResult> GetStudents([FromQuery] long courseId, ODataQueryOptions<User> queryOptions)
        {
            // 1. Get the course and its subject
            var course = await _courseRepository.Query().FirstOrDefaultAsync(x => x.Id == courseId && !x.IsDeleted);
            if (course == null)
                return NotFound($"Course with id {courseId} not found.");

            // 2. Find all learning paths with this subject
            var learningPaths = await _learningPathRepository.Query()
                .Where(lp => lp.SubjectId == course.SubjectId)
                .ToListAsync();
            if (!learningPaths.Any())
                return Ok(new List<User>()); // No learning paths, return empty

            var curriculumIds = learningPaths.Select(lp => lp.CurriculumId).Distinct().ToList();

            // 3. Get student IDs already enrolled in this course
            var enrolledStudentIds = await _enrollmentRepository.Query()
                .Where(e => e.CourseId == courseId)
                .Select(e => e.StudentId)
                .ToListAsync();

            // 4. Find all students whose curriculumId matches and are not already enrolled
            var studentsQuery = _userRepository.Query()
                .OfType<Student>()
                .Where(s => curriculumIds.Contains(s.CurriculumId) && s.IsActive && !enrolledStudentIds.Contains(s.Id));

            var studentsList = await studentsQuery.ToListAsync();
            var filteredStudents = new List<Student>();

            foreach (var student in studentsList)
            {
                bool canEnroll = true;
                
                // Get learning path level for current course with student's curriculum
                var currentCourseLearningPath = await _learningPathRepository.Query()
                    .FirstOrDefaultAsync(lp => lp.SubjectId == course.SubjectId && lp.CurriculumId == student.CurriculumId);
                
                if (currentCourseLearningPath == null) continue;
                var currentCourseLevel = currentCourseLearningPath.Level;

                // Get all enrollments of this student (except current course)
                var studentEnrollments = await _enrollmentRepository.Query()
                    .Where(e => e.StudentId == student.Id && e.CourseId != courseId)
                    .ToListAsync();

                foreach (var enrollment in studentEnrollments)
                {
                    var enrolledCourse = await _courseRepository.Query()
                        .FirstOrDefaultAsync(c => c.Id == enrollment.CourseId && !c.IsDeleted && c.IsActive);
                    if (enrolledCourse == null) continue;

                    // Check if course is finished (all schedules are in the past)
                    var hasFutureSchedule = await _scheduleRepository.Query()
                        .AnyAsync(s => s.CourseId == enrolledCourse.Id && s.ClassDate >= DateTime.Now);
                    var hasAnySchedule = await _scheduleRepository.Query()
                        .AnyAsync(s => s.CourseId == enrolledCourse.Id);

                    // Skip if course is finished (has schedules but all are in the past)
                    if (hasAnySchedule && !hasFutureSchedule) continue;

                    // Get learning path level for enrolled course
                    var enrolledCourseLearningPath = await _learningPathRepository.Query()
                        .FirstOrDefaultAsync(lp => lp.SubjectId == enrolledCourse.SubjectId && lp.CurriculumId == student.CurriculumId);

                    if (enrolledCourseLearningPath != null && enrolledCourseLearningPath.Level != currentCourseLevel)
                    {
                        canEnroll = false;
                        break;
                    }
                }

                if (canEnroll)
                    filteredStudents.Add(student);
            }

            // Filter students with LockoutEnabled = false
            var finalFilteredStudents = filteredStudents.Where(s => s.IsActive).ToList();

            // 5. Apply OData query options
            var (count, students) = finalFilteredStudents.AsQueryable().AppendQueryOptions(queryOptions);

            var response = new ODataResponse<User>
            {
                Count = count,
                Value = students
            };
            return Ok(response);
        }
    }

}
