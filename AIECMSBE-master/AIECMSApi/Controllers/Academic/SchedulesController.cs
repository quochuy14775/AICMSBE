using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.DTOs.Requests.Teachers;
using AIECMSApi.DTOs.Responses;
using AIECMSApi.DTOs.Responses.Academic;
using AIECMSApi.DTOs.Responses.Users;
using AIECMSApi.Extensions;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Controllers.Academic
{
    [Route("api/[controller]")]
    public class SchedulesController : BaseController<Schedule>
    {
        private readonly IRepository<Course> _courseRepository;
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<Enrollment> _enrollmentRepository;
        private readonly IRepository<Room> _roomRepository;
        private readonly IRepository<Lesson> _lessonRepository;
        private readonly IRepository<LessonSchedule> _lessonScheduleRepository;
        private readonly IRepository<AbsenceRequest> _absenceRequestRepository;
        
        public SchedulesController(
            IRepository<Schedule> scheduleRepo,
            ICurrentUser currentUser,
            IRepository<Course> courseRepository,
            IRepository<Schedule> scheduleRepository,
            IRepository<User> userRepository,
            IRepository<Enrollment> enrollmentRepository,
            IRepository<Room> roomRepository,
            IRepository<Lesson> lessonRepository,
            IRepository<LessonSchedule> lessonScheduleRepository,
            IRepository<AbsenceRequest> absenceRequestRepository
        ) : base(scheduleRepo, currentUser)
        {
            _courseRepository = courseRepository;
            _scheduleRepository = scheduleRepository;
            _userRepository = userRepository;
            _enrollmentRepository = enrollmentRepository;
            _roomRepository = roomRepository;
            _lessonRepository = lessonRepository;
            _lessonScheduleRepository = lessonScheduleRepository;
            _absenceRequestRepository = absenceRequestRepository;
        }

        /// <summary>
        /// Determines the effective teacher ID for a schedule. 
        /// If a sub teacher is assigned, they are responsible for the schedule.
        /// Otherwise, the primary teacher is responsible.
        /// </summary>
        /// <param name="schedule">The schedule to check</param>
        /// <returns>The ID of the teacher responsible for the schedule</returns>
        private static long GetEffectiveTeacherId(Schedule schedule)
        {
            return schedule.SubTeacherId ?? schedule.TeacherId;
        }

        /// <summary>
        /// Checks if the given teacher ID should see the schedule.
        /// A teacher sees the schedule if they are either:
        /// - The primary teacher when no sub teacher is assigned
        /// - The sub teacher when assigned (primary teacher does not see it)
        /// </summary>
        /// <param name="schedule">The schedule to check</param>
        /// <param name="teacherId">The teacher ID to verify</param>
        /// <returns>True if the teacher should see the schedule</returns>
        private static bool ShouldTeacherSeeSchedule(Schedule schedule, long teacherId)
        {
            return GetEffectiveTeacherId(schedule) == teacherId;
        }

        [HttpGet]
        [Authorize(Roles = nameof(Academic) )]
        public IActionResult Get([FromQuery] long? courseId, ODataQueryOptions<Schedule> queryOptions)
        {

            var courseExists = _courseRepository.Query().Any(x => x.Id == courseId && !x.IsDeleted);
            if (!courseExists)
                return NotFound($"Course with id {courseId} not found.");

            var queryable = _baseRepository.Query()
                .Include(x => x.Course)
                .Include(x => x.Teacher)
                .Include(x => x.SubTeacher)
                .Include(x => x.Room)
                .Where(x => !x.IsDeleted && x.CourseId == courseId);
            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<ScheduleResponse>
            {
                Count = count,
                Value = vm.Select(x => new ScheduleResponse(x))
            };

            return Ok(response);
        }

        [HttpGet("{courseId}/{id}")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Get(long courseId, long id)
        {
            var schedule = await _scheduleRepository.Query()
                .Include(x => x.Course)
                .Include(x => x.Teacher)
                .Include(x => x.SubTeacher)
                .Include(x => x.Room)
                .FirstOrDefaultAsync(x => x.Id == id && x.CourseId == courseId && !x.IsDeleted);
            if (schedule == null)
                return NotFound($"Schedule with id {id} and courseId {courseId} not found.");

            var classDates = new List<DateTime> { schedule.ClassDate };
            return Ok(new ScheduleDetailResponse(schedule, classDates));
        }

        [HttpPost]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Post([FromBody] CreateScheduleRequest model, long courseId)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (!_courseRepository.Query().Any(x => x.Id == courseId && !x.IsDeleted))
                return NotFound($"Course with id {courseId} not found.");
            
            

            // Check schedule creation rules
            var check = await model.CheckCreateScheduleRuleAsync(_scheduleRepository, courseId);
            if (!check.Success)
                return BadRequest(check.Value);

            var createdSchedules = model.GetSchedule();
            createdSchedules.ForEach(s => s.CourseId = courseId);
            createdSchedules.ForEach(_baseRepository.Add);
            await _baseRepository.SaveChangesAsync();

            return Ok(createdSchedules.Select(s => new ScheduleResponse(s)));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Put(long id, long courseId, [FromBody] UpdateScheduleRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Check if course exists
            var course = await _courseRepository.Query().FirstOrDefaultAsync(x => x.Id == courseId && !x.IsDeleted);
            if (course == null)
                return NotFound($"Course with id {courseId} not found.");

            // Find the schedule by id and courseId
            var schedule = await _baseRepository.Query().FirstOrDefaultAsync(x => x.Id == id && x.CourseId == courseId && !x.IsDeleted);
            if (schedule == null)
                return NotFound($"Schedule with id {id} for course id {courseId} not found.");

            // Check business rule before update
            var check = await ScheduleExtensions.CheckBusinessRuleAsync(id, _scheduleRepository);
            if (!check.Success)
                return BadRequest(check.Value);

            // Use extension method to update entity
            model.ToEntity(schedule);

            await _baseRepository.SaveChangesAsync();

            return NoContent();
        }

        [HttpPut("delete")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Delete([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id) && !x.IsDeleted)
                .ToListAsync();

            if (!entities.Any())
                return NotFound();

            foreach (var entity in entities)
            {
                // Check business rule before delete
                var check = await ScheduleExtensions.CheckBusinessRuleAsync(entity.Id, _scheduleRepository);
                if (!check.Success)
                    return BadRequest(check.Value);
                entity.IsDeleted = true;
                entity.UpdatedAt = DateTime.UtcNow;
            }

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("disable")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Disable([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id) && x.IsActive)
                .ToListAsync();

            if (!entities.Any())
                return NotFound();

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
                .Where(x => ids.Contains(x.Id) && !x.IsActive)
                .ToListAsync();

            if (!entities.Any())
                return NotFound();

            foreach (var entity in entities)
            {
                entity.IsActive = true;
            }

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }
        
        [HttpGet("suggest-teacher")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> SuggestTeacher(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return Ok(new List<object>());

            var teachers = await _userRepository.Query()
                .OfType<Models.Teacher>()
                .Where(t => t.IsActive && t.IsActive && t.FullName!.Contains(keyword))
                .OrderBy(t => t.FullName)
                .Select(t => new { t.Id, Name = t.FullName })
                .Take(10)
                .ToListAsync();

            return Ok(teachers);
        }
        
        [HttpPost("suggest-room")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> SuggestRoom([FromBody] SuggestRoomScheduleRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Keyword) || request.Schedules == null || !request.Schedules.Any())
                return Ok(new List<object>());

            // Get all rooms matching the keyword
            var rooms = await _roomRepository.Query()
                .Where(r => r.Name.Contains(request.Keyword) && r.IsActive && !r.IsDeleted)
                .OrderBy(r => r.Name)
                .ToListAsync();

            // Prepare courseId -> enrollmentCount map for all schedules
            var courseIds = request.Schedules.Where(s => s.CourseId.HasValue).Select(s => s.CourseId.Value).Distinct().ToList();
            var enrollmentCounts = new Dictionary<long, int>();
            if (courseIds.Any())
            {
                var enrollments = await _enrollmentRepository.Query()
                    .Where(e => courseIds.Contains(e.CourseId) && e.IsActive)
                    .GroupBy(e => e.CourseId)
                    .Select(g => new { CourseId = g.Key, Count = g.Count() })
                    .ToListAsync();
                enrollmentCounts = enrollments.ToDictionary(e => e.CourseId, e => e.Count);
            }

            // Get all schedules for all requested dates
            var allDates = request.Schedules.Select(s => s.ClassDate.Date).Distinct().ToList();
            var allSchedules = await _scheduleRepository.Query()
                .Where(s => allDates.Contains(s.ClassDate.Date) && s.IsActive && !s.IsDeleted)
                .ToListAsync();

            // For each room, for each schedule, calculate HasCapacityWarning and Impossible
            var result = rooms.Select(r => new {
                r.Id,
                r.Name,
                r.Capacity,
                ScheduleResults = request.Schedules.Select(s => new {
                    s.ClassDate,
                    s.StartTime,
                    s.EndTime,
                    s.CourseId,
                    HasCapacityWarning = s.CourseId.HasValue && enrollmentCounts.ContainsKey(s.CourseId.Value) && r.Capacity < enrollmentCounts[s.CourseId.Value],
                    EnrollmentCount = s.CourseId.HasValue && enrollmentCounts.ContainsKey(s.CourseId.Value) ? enrollmentCounts[s.CourseId.Value] : (int?)null,
                    Impossible = allSchedules.Any(
                        sched => sched.RoomId == r.Id && sched.ClassDate.Date == s.ClassDate.Date &&
                                 sched.StartTime <= s.EndTime && sched.EndTime >= s.StartTime
                    )
                }).ToList()
            }).Take(10).ToList();

            return Ok(result);
        }

        

        [HttpGet("student")]
        [Authorize(Roles = nameof(Student))]
        public async Task<IActionResult> GetForStudent(ODataQueryOptions<Schedule> queryOptions)
        {
            var userId = _currentUser.GetCurrentUserId();
            // Lấy các CourseId mà student đã đăng ký
            var courseIds = await _enrollmentRepository.Query()
                .Where(e => e.StudentId == userId && e.IsActive)
                .Select(e => e.CourseId)
                .ToListAsync();

            var queryable = _scheduleRepository.Query()
                .Include(x => x.Course)
                .Include(x => x.Room)
                .Include(x => x.Teacher)
                .Where(x => !x.IsDeleted && x.IsActive && courseIds.Contains(x.CourseId));

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<ScheduleTeacherAndStudentResponse>
            {
                Count = count,
                Value = vm.Select(x => new ScheduleTeacherAndStudentResponse(x))
            };

            return Ok(response);
        }

        [HttpGet("academic-weekly")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> GetSchedulesByWeek([FromQuery] DateTime? startDate, ODataQueryOptions<Schedule> queryOptions)
        {
            // If no start date provided, use current week
            var weekStart = startDate ?? DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek);
            var weekEnd = weekStart.AddDays(6).Date.AddHours(23).AddMinutes(59).AddSeconds(59);

            var queryable = _baseRepository.Query()
                .Include(x => x.Course)
                .Include(x => x.Teacher)
                .Include(x => x.SubTeacher)
                .Include(x => x.Room)
                .Where(x => !x.IsDeleted && x.IsActive && 
                           x.ClassDate >= weekStart && x.ClassDate <= weekEnd)
                .OrderBy(x => x.ClassDate)
                .ThenBy(x => x.StartTime);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<ScheduleResponse>
            {
                Count = count,
                Value = vm.Select(x => new ScheduleResponse(x))
            };

            return Ok(response);
        }

        [HttpGet("teacher")]
        [Authorize(Roles = nameof(Teacher))]
        public IActionResult GetMySchedules(ODataQueryOptions<Schedule> queryOptions)
        {
            var teacherId = _currentUser.GetCurrentUserId();
            
            // Business rule: When a sub teacher is assigned, only the sub teacher sees the schedule, not the primary teacher
            var queryable = _baseRepository.Query()
                .Include(x => x.Course)
                .Include(x => x.Teacher)
                .Include(x => x.SubTeacher)
                .Include(x => x.Room)
                .Where(x => !x.IsDeleted && x.IsActive && 
                           ((x.SubTeacherId == null && x.TeacherId == teacherId) ||  // Primary teacher when no sub assigned
                            (x.SubTeacherId == teacherId)));  // Sub teacher when assigned
            
            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<ScheduleTeacherAndStudentResponse>
            {
                Count = count,
                Value = vm.Select(x => new ScheduleTeacherAndStudentResponse(x))
            };

            return Ok(response);
        }

        [HttpGet("suggest-sub-teacher")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> SuggestSubTeacher(string keyword, DateTime classDate, TimeSpan startTime, TimeSpan endTime)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return Ok(new List<object>());

            // Get all active teachers matching the keyword
            var teachers = await _userRepository.Query()
                .OfType<Models.Teacher>()
                .Where(t => t.IsActive && t.FullName!.Contains(keyword))
                .ToListAsync();

            // Get all schedules on the given date that are active and not deleted
            var schedules = await _scheduleRepository.Query()
                .Where(s => s.ClassDate.Date == classDate.Date && s.IsActive && !s.IsDeleted)
                .ToListAsync();

            // Get teacher IDs (both TeacherId and SubTeacherId) who are busy in the given time range
            var busyTeacherIds = schedules
                .Where(s => s.StartTime < endTime && s.EndTime > startTime)
                .SelectMany(s => new[] { s.TeacherId, s.SubTeacherId })
                .Where(id => id != null)
                .Select(id => id.Value)
                .Distinct()
                .ToHashSet();
            

            // Filter out busy teachers
            var availableTeachers = teachers
                .Where(t => !busyTeacherIds.Contains(t.Id))
                .OrderBy(t => t.FullName)
                .Select(t => new { t.Id, Name = t.FullName })
                .Take(10)
                .ToList();

            

            return Ok(availableTeachers);
        }
        
        [HttpGet("suggest-lessons")]
        [Authorize(Roles = nameof(Academic))]
        public IActionResult SuggestLessons(long scheduleId, long? courseId, ODataQueryOptions<Lesson> queryOptions)
        {
            // Ưu tiên lấy courseId từ schedule nếu không truyền vào
            if (courseId == null || courseId == 0)
            {
                var schedule = _scheduleRepository.Query().FirstOrDefault(s => s.Id == scheduleId && !s.IsDeleted);
                if (schedule == null)
                    return NotFound($"Schedule with id {scheduleId} not found.");
                courseId = schedule.CourseId;
            }

            var course = _courseRepository.Query().FirstOrDefault(c => c.Id == courseId && !c.IsDeleted);
            if (course == null)
                return NotFound($"Course with id {courseId} not found.");

            var subjectId = course.SubjectId;

            // Lấy danh sách lessonId đã gán cho schedule này
            var assignedLessonIds = _lessonScheduleRepository.Query()
                .Where(ls => ls.ScheduleId == scheduleId)
                .Select(ls => ls.LessonId)
                .ToList();

            var queryable = _lessonRepository.Query()
                .Where(l => l.SubjectId == subjectId && l.IsActive && !l.IsDeleted && !assignedLessonIds.Contains(l.Id));
            var (count, lessons) = queryable.AppendQueryOptions(queryOptions);

            return Ok(new ODataResponse<Lesson>
            {
                Count = count,
                Value = lessons
            });
        }
        
        [HttpGet("{scheduleId}/lessons")]
        [Authorize(Roles = nameof(Academic) + "," + nameof(Teacher) + "," + nameof(Student))]
        public IActionResult GetLessonsByScheduleId(long scheduleId, ODataQueryOptions<Lesson> queryOptions)
        {
            // Lấy danh sách lessonId đã gán cho schedule này
            var lessonIds = _lessonScheduleRepository.Query()
                .Where(ls => ls.ScheduleId == scheduleId)
                .Select(ls => ls.LessonId)
                .ToList();

            var queryable = _lessonRepository.Query()
                .Where(l => lessonIds.Contains(l.Id) && l.IsActive && !l.IsDeleted);
            var (count, lessons) = queryable.AppendQueryOptions(queryOptions);

            return Ok(new ODataResponse<Lesson>
            {
                Count = count,
                Value = lessons
            });
        }
        

        [HttpPost("assign-lessons")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> AssignLessonsToSchedule([FromBody] LessonScheduleRequest request)
        {
            if (request == null || request.LessonIds == null || !request.LessonIds.Any())
                return BadRequest("LessonIds cannot be empty.");

            var schedule = await _scheduleRepository.Query().FirstOrDefaultAsync(s => s.Id == request.ScheduleId && !s.IsDeleted);
            if (schedule == null)
                return NotFound($"Schedule with id {request.ScheduleId} not found.");

            var validLessonIds = await _lessonRepository.Query()
                .Where(l => request.LessonIds.Contains(l.Id) && l.IsActive && !l.IsDeleted)
                .Select(l => l.Id)
                .ToListAsync();

            if (!validLessonIds.Any())
                return NotFound("No valid lessons found.");

            var existingLessonIds = await _lessonScheduleRepository.Query()
                .Where(ls => ls.ScheduleId == request.ScheduleId && validLessonIds.Contains(ls.LessonId))
                .Select(ls => ls.LessonId)
                .ToListAsync();

            var newLessonIds = validLessonIds.Except(existingLessonIds).ToList();

            foreach (var lessonId in newLessonIds)
            {
                var lessonSchedule = new LessonSchedule
                {
                    LessonId = lessonId,
                    ScheduleId = request.ScheduleId,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _lessonScheduleRepository.Add(lessonSchedule);
            }

            await _lessonScheduleRepository.SaveChangesAsync();

            return Ok(new { AssignedLessonIds = newLessonIds });
        }
        
        [HttpDelete("remove-lesson")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> RemoveLesson([FromBody] RemoveLessonRequest request)
        {
            if (request == null || request.ScheduleId <= 0 || request.LessonId <= 0)
                return BadRequest("Invalid request.");

            var lessonSchedule = await _lessonScheduleRepository.Query()
                .FirstOrDefaultAsync(ls => ls.ScheduleId == request.ScheduleId && ls.LessonId == request.LessonId);

            if (lessonSchedule == null)
                return NotFound("Lesson not found in the schedule.");

            await _lessonScheduleRepository.DeleteAsync(lessonSchedule);
            await _lessonScheduleRepository.SaveChangesAsync();

            return Ok(new { RemovedLessonId = request.LessonId });
        }
        
        [HttpGet("teacher/{id}")]
        [Authorize(Roles = nameof(Student))]
        public async Task<IActionResult> GetTeacherById(long id)
        {
            var teacher = await _userRepository.Query()
                .OfType<Teacher>()
                .FirstOrDefaultAsync(t => t.Id == id);
            if (teacher == null)
                return NotFound($"Teacher with id {id} not found.");

            var response = new TeacherProfileResponse
            {
                Id = teacher.Id.ToString(),
                FullName = teacher.FullName,
                UserName = teacher.UserName,
                Email = teacher.Email,
                PhoneNumber = teacher.PhoneNumber,
                Gender = teacher.Gender,
            };
            return Ok(response);
        }
        
        [HttpGet("student/{id}")]
        [Authorize(Roles = nameof(Teacher) + "," + nameof(Parent))]
        public async Task<IActionResult> GetStudentById(long id)
        {
            var student = await _userRepository.Query()
                .OfType<Student>()
                .FirstOrDefaultAsync(t => t.Id == id);
            if (student == null)
                return NotFound($"Student with id {id} not found.");

            var response = new TeacherProfileResponse
            {
                Id = student.Id.ToString(),
                FullName = student.FullName,
                UserName = student.UserName,
                Email = student.Email,
                PhoneNumber = student.PhoneNumber,
                Gender = student.Gender,
            };
            return Ok(response);
        }

        [HttpPost("check-busy")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> CheckTeacherBusy([FromBody] CheckBusyRequest request)
        {
            if (request.TeacherId <= 0)
                return BadRequest("Invalid teacher ID.");

            var busySchedules = await _scheduleRepository.Query()
                .Where(s => s.TeacherId == request.TeacherId &&
                            s.ClassDate.Date == request.ClassDate.Date &&
                            s.IsActive &&
                            !s.IsDeleted &&
                            s.StartTime < request.EndTime &&
                            s.EndTime > request.StartTime)
                .ToListAsync();

            if (busySchedules.Any())
            {
                return Ok(new { IsBusy = true, BusySchedules = busySchedules });
            }
            return Ok(new { IsBusy = false });
        }
        
        [HttpPost("check-busy-list")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> CheckTeacherBusyList([FromBody] CheckTeacherBusyRequest request)
        {
            if (request == null || request.Items == null || !request.Items.Any())
                return Ok(new List<object>());

            // Group by teacherId and classDate for efficient querying
            var teacherDateGroups = request.Items
                .GroupBy(i => new { i.TeacherId, Date = i.ClassDate.Date })
                .ToList();

            // Prepare a list to collect all relevant teacherIds and dates
            var teacherIds = teacherDateGroups.Select(g => g.Key.TeacherId).Distinct().ToList();
            var classDates = teacherDateGroups.Select(g => g.Key.Date).Distinct().ToList();

            // Query all schedules for these teachers and dates in one go
            var allSchedules = await _scheduleRepository.Query()
                .Where(s => teacherIds.Contains(s.TeacherId) &&
                            classDates.Contains(s.ClassDate.Date) &&
                            s.IsActive && !s.IsDeleted)
                .ToListAsync();

            // Prepare result for each item
            var results = request.Items.Select(item => {
                var busySchedules = allSchedules
                    .Where(s => s.TeacherId == item.TeacherId &&
                                s.ClassDate.Date == item.ClassDate.Date &&
                                s.StartTime < item.EndTime &&
                                s.EndTime > item.StartTime)
                    .ToList();
                return new {
                    item.ClassDate,
                    item.StartTime,
                    item.EndTime,
                    item.TeacherId,
                    IsBusy = busySchedules.Any(),
                    BusySchedules = busySchedules
                };
            }).ToList();

            return Ok(results);
        }
    }
    
    
}
