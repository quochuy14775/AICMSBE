using AIECMSApi.DTOs.Responses;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;
using AIECMSApi.DTOs.Responses.Teachers;
using AIECMSApi.Extensions;
using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Services;

namespace AIECMSApi.Controllers.Teachers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
    public class AbsenceRequestController : BaseController<TeacherAbsenceRequest>
    {
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<Teacher> _teacherRepository;
        private readonly INotificationService _notificationService;

        public AbsenceRequestController(IRepository<TeacherAbsenceRequest> teacherAbsenceRepo,
            ICurrentUser currentUser,
            IRepository<Schedule> scheduleRepository,
            IRepository<Teacher> teacherRepository,
            INotificationService notificationService
            ) : base(teacherAbsenceRepo, currentUser)
        {
            _teacherRepository = teacherRepository;
            _scheduleRepository = scheduleRepository;
            _notificationService = notificationService;
        }

        [HttpGet]
        public IActionResult Get(ODataQueryOptions<TeacherAbsenceRequest> queryOptions)
        {
            var queryable = _baseRepository.Query();
            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<AbsenceRequestResponse>
            {
                Count = count,
                Value = vm.Select(x => new AbsenceRequestResponse(x))
            };

            return Ok(response);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(long id)
        {
            var absenceRequest = await _baseRepository.Query()
                .Include(x => x.Teacher).Include(x => x.ReviewedByAcademicManager)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (absenceRequest == null) return NotFound();

            return Ok(new AbsenceRequestDetailResponse(absenceRequest));
        }

        [HttpGet("my-requests")]
        public async Task<IActionResult> GetMyRequest(ODataQueryOptions<TeacherAbsenceRequest> queryOptions)
        {
            var academicId = _currentUser.GetCurrentUserId();
            var queryable = _baseRepository.Query()
                .Include(x => x.Teacher)
                .Include(x => x.ReviewedByAcademicManager)
                .Include(x => x.Schedule)
                    .ThenInclude(s => s.Course)
                .Where(r => r.ReviewedByAcademicManagerId == academicId);
            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<AbsenceRequestResponse>
            {
                Count = count,
                Value = vm.Select(x => new AbsenceRequestResponse(x))
            };

            return Ok(response);
        }

        [HttpPut("{id}/approve")]
        public async Task<IActionResult> Approve(long id, [FromBody] ManageAbsenceRequest dto)
        {
            var entity = await _baseRepository.Query()
                .Include(x => x.Teacher)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null)
                return NotFound();

            if (!string.Equals(entity.Status, "Pending", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "Only requests with status 'Pending' can be approved." });

            entity.Comment = dto.Comment;
            entity.Status = "Approved";
            entity.UpdatedAt = DateTime.UtcNow;
            entity.ReviewedByAcademicManagerId = _currentUser.GetCurrentUserId();

            await _baseRepository.SaveChangesAsync();

            // Send notification to the teacher
            try
            {
                var message = $"Your absence request has been approved. Reason: {entity.Reason}";
                if (!string.IsNullOrEmpty(dto.Comment))
                {
                    message += $" Comment: {dto.Comment}";
                }
                message += " Please check your absence request status for more details.";

                await _notificationService.NotifyUserAsync(entity.TeacherId, message);
            }
            catch (Exception ex)
            {
                // Log the notification error but don't fail the approval process
                // You might want to log this properly in your logging system
                Console.WriteLine($"Failed to send notification for approved absence request {id}: {ex.Message}");
            }

            return NoContent();
        }



        [HttpPut("{id}/reject")]
        public async Task<IActionResult> Reject(long id, [FromBody] ManageAbsenceRequest dto)
        {
            var entity = await _baseRepository.Query()
                .Include(x => x.Teacher)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null)
                return NotFound();

            if (!string.Equals(entity.Status, "Pending", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "Only requests with status 'Pending' can be rejected." });

            entity.Comment = dto.Comment;
            entity.Status = "Rejected";
            entity.UpdatedAt = DateTime.UtcNow;
            entity.ReviewedByAcademicManagerId = _currentUser.GetCurrentUserId();

            await _baseRepository.SaveChangesAsync();

            // Send notification to the teacher
            try
            {
                var message = $"Your absence request has been rejected. Reason: {entity.Reason}";
                if (!string.IsNullOrEmpty(dto.Comment))
                {
                    message += $" Rejection comment: {dto.Comment}";
                }
                message += " Please contact the Academic Manager for further clarification if needed.";

                await _notificationService.NotifyUserAsync(entity.TeacherId, message);
            }
            catch (Exception ex)
            {
                // Log the notification error but don't fail the rejection process
                // You might want to log this properly in your logging system
                Console.WriteLine($"Failed to send notification for rejected absence request {id}: {ex.Message}");
            }

            return NoContent();
        }

        [HttpGet("available-teachers/{scheduleId}")]
        public async Task<IActionResult> GetAvailableTeachers(long scheduleId)
        {
            var schedule = await _scheduleRepository.Query()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == scheduleId && !s.IsDeleted && s.IsActive);

            if (schedule == null)
                return NotFound(new { message = "Schedule not found." });

            var classDate = schedule.ClassDate;
            var startTime = schedule.StartTime;
            var endTime = schedule.EndTime;
            var currentTeacherId = schedule.TeacherId;
            var currentSubTeacherId = schedule.SubTeacherId;

            var allTeachers = await _teacherRepository.Query()
                .Where(t => t.IsActive)
                .ToListAsync();

            var busySchedules = await _scheduleRepository.Query()
                .Where(s =>
                    s.Id != scheduleId &&
                    !s.IsDeleted &&
                    s.ClassDate == classDate &&
                    (s.StartTime < endTime && s.EndTime > startTime)
                )
                .ToListAsync();

            var busyTeacherIds = busySchedules
                .Select(s => s.TeacherId)
                .Concat(busySchedules.Where(s => s.SubTeacherId.HasValue).Select(s => s.SubTeacherId.Value))
                .Distinct()
                .ToList();

            var availableTeachers = allTeachers
                .Where(t =>
                    !busyTeacherIds.Contains(t.Id) &&
                    t.Id != currentTeacherId &&
                    (currentSubTeacherId == null || t.Id != currentSubTeacherId.Value)
                )
                .Select(t => new
                {
                    t.Id,
                    t.FullName
                })
                .ToList();

            var response = new
            {
                Count = availableTeachers.Count,
                Value = availableTeachers
            };

            return Ok(response);
        }

        [HttpPut("schedule/{id}/subteacher")]
        public async Task<IActionResult> UpdateSubTeacher(long id, [FromBody] UpdateSubTeacherRequest dto)
        {
            var schedule = await _scheduleRepository.Query()
                .Include(s => s.Course)
                .Include(s => s.Room)
                .Include(s => s.Teacher)
                .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted && s.IsActive);
            if (schedule == null)
                return NotFound(new { message = "Schedule not found." });

            // Get the new sub teacher information
            Teacher newSubTeacher = null;
            newSubTeacher = await _teacherRepository.Query()
                .FirstOrDefaultAsync(t => t.Id == dto.SubTeacherId && t.IsActive);
            if (newSubTeacher == null)
                return NotFound(new { message = "Sub teacher not found or inactive." });

            var oldSubTeacherId = schedule.SubTeacherId;
            schedule.SubTeacherId = dto.SubTeacherId;
            schedule.UpdatedAt = DateTime.UtcNow;

            await _scheduleRepository.SaveChangesAsync();

            // Send notification to the new sub teacher
            if (newSubTeacher != null)
            {
                try
                {
                    var classDateTime = schedule.ClassDate.Date + schedule.StartTime;
                    var endDateTime = schedule.ClassDate.Date + schedule.EndTime;

                    var message = $"You have been assigned as a substitute teacher for {schedule.Course.Name} " +
                                $"on {classDateTime:MMM dd, yyyy} from {classDateTime:HH:mm} to {endDateTime:HH:mm} " +
                                $"in room {schedule.Room.Name}. Primary teacher: {schedule.Teacher.FullName}. " +
                                $"Please prepare for the class and contact the Academic Manager if you have any questions.";

                    await _notificationService.NotifyUserAsync(newSubTeacher.Id, message);
                }
                catch (Exception ex)
                {
                    // Log the notification error but don't fail the assignment process
                    Console.WriteLine($"Failed to send notification to sub teacher {dto.SubTeacherId} for schedule {id}: {ex.Message}");
                }
            }

            return NoContent();
        }

    }
}
