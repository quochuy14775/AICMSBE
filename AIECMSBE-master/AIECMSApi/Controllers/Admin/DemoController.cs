using AIECMSApi.Controllers.Academic;
using AIECMSApi.Data;
using AIECMSApi.DTOs.Requests;
using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.DTOs.Responses;
using AIECMSApi.DTOs.Responses.Academic;
using AIECMSApi.DTOs.Responses.Auth;
using AIECMSApi.Extensions;
using AIECMSApi.Helpers;
using AIECMSApi.Models;
using AIECMSApi.Models.Enums;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Controllers.Admin
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = nameof(RoleIds.Admin))]
    public class DemoController : ControllerBase
    {
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<Course> _courseRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<Room> _roomRepository;
        private readonly ICurrentUser _currentUser;

        public DemoController(
            IRepository<Schedule> scheduleRepository,
            IRepository<Course> courseRepository,
            IRepository<User> userRepository,
            IRepository<Room> roomRepository,
            ICurrentUser currentUser)
        {
            _scheduleRepository = scheduleRepository;
            _courseRepository = courseRepository;
            _userRepository = userRepository;
            _roomRepository = roomRepository;
            _currentUser = currentUser;
        }

        /// <summary>
        /// Creates demo schedules for a course without validation rules.
        /// This is for admin demonstration purposes only and bypasses normal business rules.
        /// </summary>
        /// <param name="courseId">The course ID to create schedules for</param>
        /// <param name="model">The schedule creation request</param>
        /// <returns>Created schedules</returns>
        [HttpPost("schedules/{courseId}")]
        [ProducesResponseType(typeof(IEnumerable<ScheduleResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> CreateDemoSchedules(long courseId, [FromBody] CreateScheduleRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Verify course exists
            var course = await _courseRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == courseId && !x.IsDeleted);
            if (course == null)
                return NotFound($"Course with id {courseId} not found.");

            try
            {
                // Create schedules without validation rules
                var createdSchedules = model.GetSchedule();
                
                // Validate that teachers exist and are active
                var teacherIds = createdSchedules.Select(s => s.TeacherId).Distinct().ToList();
                var validTeachers = await _userRepository.Query()
                    .OfType<Teacher>()
                    .Where(t => teacherIds.Contains(t.Id) && t.IsActive)
                    .Select(t => t.Id)
                    .ToListAsync();
                
                if (validTeachers.Count != teacherIds.Count)
                {
                    var invalidTeacherIds = teacherIds.Except(validTeachers).ToList();
                    return BadRequest($"Invalid or inactive teacher IDs: {string.Join(", ", invalidTeacherIds)}");
                }

                // Validate that rooms exist and are active
                var roomIds = createdSchedules.Select(s => s.RoomId).Distinct().ToList();
                var validRooms = await _roomRepository.Query()
                    .Where(r => roomIds.Contains(r.Id) && r.IsActive && !r.IsDeleted)
                    .Select(r => r.Id)
                    .ToListAsync();
                
                if (validRooms.Count != roomIds.Count)
                {
                    var invalidRoomIds = roomIds.Except(validRooms).ToList();
                    return BadRequest($"Invalid or inactive room IDs: {string.Join(", ", invalidRoomIds)}");
                }

                // Set course ID and save schedules without validation
                foreach (var schedule in createdSchedules)
                {
                    schedule.CourseId = courseId;
                    schedule.CreatedAt = DateTime.UtcNow;
                    schedule.UpdatedAt = DateTime.UtcNow;
                    schedule.IsActive = true;
                    schedule.IsDeleted = false;
                    schedule.Status = StatusHelper.GetInitialScheduleStatus(schedule.ClassDate, schedule.StartTime, schedule.EndTime);
                    _scheduleRepository.Add(schedule);
                }

                await _scheduleRepository.SaveChangesAsync();

                // Load created schedules with navigation properties for response
                var scheduleIds = createdSchedules.Select(s => s.Id).ToList();
                var schedulesWithNav = await _scheduleRepository.Query()
                    .Include(s => s.Course)
                    .Include(s => s.Teacher)
                    .Include(s => s.SubTeacher)
                    .Include(s => s.Room)
                    .Where(s => scheduleIds.Contains(s.Id))
                    .ToListAsync();

                return Ok(schedulesWithNav.Select(s => new ScheduleResponse(s)));
            }
            catch (Exception ex)
            {
                return BadRequest($"Failed to create demo schedules: {ex.Message}");
            }
        }

        /// <summary>
        /// Creates a single demo schedule without validation rules
        /// </summary>
        /// <param name="model">The demo schedule request</param>
        /// <returns>Created schedule</returns>
        [HttpPost("schedule")]
        [ProducesResponseType(typeof(ScheduleResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> CreateDemoSchedule([FromBody] CreateDemoScheduleRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Verify course exists
            var course = await _courseRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == model.CourseId && !x.IsDeleted);
            if (course == null)
                return NotFound($"Course with id {model.CourseId} not found.");

            // Verify teacher exists and is active
            var teacher = await _userRepository.Query()
                .OfType<Teacher>()
                .FirstOrDefaultAsync(t => t.Id == model.TeacherId && t.IsActive);
            if (teacher == null)
                return BadRequest($"Teacher with id {model.TeacherId} not found or inactive.");

            // Verify room exists and is active
            var room = await _roomRepository.Query()
                .FirstOrDefaultAsync(r => r.Id == model.RoomId && r.IsActive && !r.IsDeleted);
            if (room == null)
                return BadRequest($"Room with id {model.RoomId} not found or inactive.");

            // Verify sub teacher if provided
            if (model.SubTeacherId.HasValue)
            {
                var subTeacher = await _userRepository.Query()
                    .OfType<Teacher>()
                    .FirstOrDefaultAsync(t => t.Id == model.SubTeacherId.Value && t.IsActive);
                if (subTeacher == null)
                    return BadRequest($"Sub teacher with id {model.SubTeacherId} not found or inactive.");
            }

            try
            {
                var schedule = new Schedule
                {
                    CourseId = model.CourseId,
                    TeacherId = model.TeacherId,
                    SubTeacherId = model.SubTeacherId,
                    ClassDate = model.ClassDate,
                    StartTime = model.StartTime,
                    EndTime = model.EndTime,
                    RoomId = model.RoomId,
                    Status = StatusHelper.GetInitialScheduleStatus(model.ClassDate, model.StartTime, model.EndTime),
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    IsActive = true,
                    IsDeleted = false
                };

                _scheduleRepository.Add(schedule);
                await _scheduleRepository.SaveChangesAsync();

                // Load schedule with navigation properties for response
                var createdSchedule = await _scheduleRepository.Query()
                    .Include(s => s.Course)
                    .Include(s => s.Teacher)
                    .Include(s => s.SubTeacher)
                    .Include(s => s.Room)
                    .FirstOrDefaultAsync(s => s.Id == schedule.Id);

                return Ok(new ScheduleResponse(createdSchedule));
            }
            catch (Exception ex)
            {
                return BadRequest($"Failed to create demo schedule: {ex.Message}");
            }
        }

        /// <summary>
        /// Deletes demo schedules by IDs (hard delete for demo purposes)
        /// </summary>
        /// <param name="scheduleIds">List of schedule IDs to delete</param>
        /// <returns>Success message</returns>
        [HttpDelete("schedules")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DeleteDemoSchedules([FromBody] List<long> scheduleIds)
        {
            if (scheduleIds == null || !scheduleIds.Any())
                return BadRequest("Schedule IDs cannot be empty.");

            var schedules = await _scheduleRepository.Query()
                .Where(s => scheduleIds.Contains(s.Id))
                .ToListAsync();

            if (!schedules.Any())
                return NotFound("No schedules found with the provided IDs.");

            try
            {
                foreach (var schedule in schedules)
                {
                    await _scheduleRepository.DeleteAsync(schedule);
                }
                await _scheduleRepository.SaveChangesAsync();

                return Ok(new { Message = $"Successfully deleted {schedules.Count} demo schedules." });
            }
            catch (Exception ex)
            {
                return BadRequest($"Failed to delete demo schedules: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets all demo schedules for a course
        /// </summary>
        /// <param name="courseId">The course ID</param>
        /// <returns>List of schedules</returns>
        [HttpGet("schedules/{courseId}")]
        [ProducesResponseType(typeof(IEnumerable<ScheduleResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetDemoSchedules(long courseId)
        {
            var course = await _courseRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == courseId && !x.IsDeleted);
            if (course == null)
                return NotFound($"Course with id {courseId} not found.");

            var schedules = await _scheduleRepository.Query()
                .Include(s => s.Course)
                .Include(s => s.Teacher)
                .Include(s => s.SubTeacher)
                .Include(s => s.Room)
                .Where(s => s.CourseId == courseId && !s.IsDeleted)
                .OrderBy(s => s.ClassDate)
                .ThenBy(s => s.StartTime)
                .ToListAsync();

            return Ok(schedules.Select(s => new ScheduleResponse(s)));
        }

        /// <summary>
        /// Searches for courses by keyword for demo purposes
        /// </summary>
        /// <param name="keyword">Search keyword (course name or code)</param>
        /// <param name="limit">Maximum number of results (default: 10)</param>
        /// <returns>List of matching courses</returns>
        [HttpGet("search-courses")]
        [ProducesResponseType(typeof(IEnumerable<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SearchCourses([FromQuery] string? keyword, [FromQuery] int limit = 10)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return Ok(new List<object>());

            if (limit <= 0 || limit > 50)
                limit = 10;

            var courses = await _courseRepository.Query()
                .Where(c => !c.IsDeleted && 
                           (c.Name.Contains(keyword)))
                .OrderBy(c => c.Name)
                .Take(limit)
                .Select(c => new {
                    c.Id,
                    c.Name,
                    c.Description,
                    c.Status,
                    c.StartDate,
                    c.EndDate
                })
                .ToListAsync();

            return Ok(courses);
        }

        /// <summary>
        /// Searches for rooms by keyword for demo purposes
        /// </summary>
        /// <param name="keyword">Search keyword (room name or code)</param>
        /// <param name="limit">Maximum number of results (default: 10)</param>
        /// <returns>List of matching rooms</returns>
        [HttpGet("search-rooms")]
        [ProducesResponseType(typeof(IEnumerable<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SearchRooms([FromQuery] string? keyword, [FromQuery] int limit = 10)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return Ok(new List<object>());

            if (limit <= 0 || limit > 50)
                limit = 10;

            var rooms = await _roomRepository.Query()
                .Where(r => !r.IsDeleted && r.IsActive &&
                           (r.Name.Contains(keyword)))
                .OrderBy(r => r.Name)
                .Take(limit)
                .Select(r => new {
                    r.Id,
                    r.Name,
                    r.Capacity,
                    r.Location,
                    r.Description
                })
                .ToListAsync();

            return Ok(rooms);
        }

        /// <summary>
        /// Searches for teachers by keyword for demo purposes
        /// </summary>
        /// <param name="keyword">Search keyword (teacher name or email)</param>
        /// <param name="limit">Maximum number of results (default: 10)</param>
        /// <returns>List of matching teachers</returns>
        [HttpGet("search-teachers")]
        [ProducesResponseType(typeof(IEnumerable<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SearchTeachers([FromQuery] string? keyword, [FromQuery] int limit = 10)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return Ok(new List<object>());

            if (limit <= 0 || limit > 50)
                limit = 10;

            var teachers = await _userRepository.Query()
                .OfType<Teacher>()
                .Where(t => t.IsActive && 
                           (t.FullName!.Contains(keyword) || 
                            t.Email!.Contains(keyword) ||
                            t.UserName!.Contains(keyword)))
                .OrderBy(t => t.FullName)
                .Take(limit)
                .Select(t => new {
                    t.Id,
                    Name = t.FullName,
                    t.Email,
                    t.UserName,
                    t.PhoneNumber,
                    t.Gender
                })
                .ToListAsync();

            return Ok(teachers);
        }

        /// <summary>
        /// Gets all available courses for demo purposes
        /// </summary>
        /// <param name="limit">Maximum number of results (default: 20)</param>
        /// <returns>List of all active courses</returns>
        [HttpGet("courses")]
        [ProducesResponseType(typeof(IEnumerable<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAllCourses([FromQuery] int limit = 20)
        {
            if (limit <= 0 || limit > 100)
                limit = 20;

            var courses = await _courseRepository.Query()
                .Where(c => !c.IsDeleted)
                .OrderByDescending(c => c.CreatedAt)
                .Take(limit)
                .Select(c => new {
                    c.Id,
                    c.Name,
                    c.Description,
                    c.Status,
                    c.StartDate,
                    c.EndDate,
                    c.CreatedAt
                })
                .ToListAsync();

            return Ok(courses);
        }

        /// <summary>
        /// Gets all available rooms for demo purposes
        /// </summary>
        /// <param name="limit">Maximum number of results (default: 20)</param>
        /// <returns>List of all active rooms</returns>
        [HttpGet("rooms")]
        [ProducesResponseType(typeof(IEnumerable<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAllRooms([FromQuery] int limit = 20)
        {
            if (limit <= 0 || limit > 100)
                limit = 20;

            var rooms = await _roomRepository.Query()
                .Where(r => !r.IsDeleted && r.IsActive)
                .OrderBy(r => r.Name)
                .Take(limit)
                .Select(r => new {
                    r.Id,
                    r.Name,
                    r.Capacity,
                    r.Location,
                    r.Description
                })
                .ToListAsync();

            return Ok(rooms);
        }

        /// <summary>
        /// Gets all available teachers for demo purposes
        /// </summary>
        /// <param name="limit">Maximum number of results (default: 20)</param>
        /// <returns>List of all active teachers</returns>
        [HttpGet("teachers")]
        [ProducesResponseType(typeof(IEnumerable<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAllTeachers([FromQuery] int limit = 20)
        {
            if (limit <= 0 || limit > 100)
                limit = 20;

            var teachers = await _userRepository.Query()
                .OfType<Teacher>()
                .Where(t => t.IsActive)
                .OrderBy(t => t.FullName)
                .Take(limit)
                .Select(t => new {
                    t.Id,
                    Name = t.FullName,
                    t.Email,
                    t.UserName,
                    t.PhoneNumber,
                    t.Gender
                })
                .ToListAsync();

            return Ok(teachers);
        }
    }
}
