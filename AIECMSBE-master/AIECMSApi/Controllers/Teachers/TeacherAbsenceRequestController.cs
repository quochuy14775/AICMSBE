using AIECMSApi.DTOs.Responses;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;
using AIECMSApi.DTOs.Responses.Teachers;
using AIECMSApi.Extensions;
using AIECMSApi.DTOs.Requests.Teachers;

namespace AIECMSApi.Controllers.Teachers
{
    [Route("api/[controller]")]
    [ApiController]
    public class TeacherAbsenceRequestController : BaseController<TeacherAbsenceRequest>
    {
        private readonly IRepository<AcademicManager> _academicManagerRepository;
        private readonly IRepository<Schedule> _scheduleRepository;

        public TeacherAbsenceRequestController(IRepository<TeacherAbsenceRequest> teacherAbsenceRepo,
            ICurrentUser currentUser,
            IRepository<AcademicManager> academicManagerRepository,
            IRepository<Schedule> scheduleRepository) : base(teacherAbsenceRepo, currentUser)
        {
            _academicManagerRepository = academicManagerRepository;
            _scheduleRepository = scheduleRepository;
        }

        [HttpGet]
        [Authorize(Roles = $"{nameof(RoleIds.Teacher)}")]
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
        [Authorize(Roles = $"{nameof(RoleIds.Teacher)}")]
        public async Task<IActionResult> GetById(long id)
        {
            var absenceRequest = await _baseRepository.Query()
                .Include(x => x.Teacher).Include(x => x.ReviewedByAcademicManager)
                .FirstOrDefaultAsync(x => x.Id == id );
            if (absenceRequest == null) return NotFound();

            return Ok(new AbsenceRequestDetailResponse(absenceRequest));
        }

        [HttpGet("my-requests")]
        [Authorize(Roles = $"{nameof(RoleIds.Teacher)}")]
        public async Task<IActionResult> GetByTeacher(ODataQueryOptions<TeacherAbsenceRequest> queryOptions)
        {
            var teacherId = _currentUser.GetCurrentUserId();
            var queryable = _baseRepository.Query().Where(x => x.TeacherId == teacherId).Include(x => x.ReviewedByAcademicManager);
            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<AbsenceRequestResponse>
            {
                Count = count,
                Value = vm.Select(x => new AbsenceRequestResponse(x))
            };

            return Ok(response);
        }

        [HttpPost]
        [Authorize(Roles = $"{nameof(RoleIds.Teacher)}")]
        public async Task<IActionResult> Create([FromBody] AbsenceRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var teacherId = _currentUser.GetCurrentUserId();

            model.Status = "Pending";

            var check = await model.CheckAbsenceRequestRuleAsync(_baseRepository, teacherId);
            if (!check.Success)
                return BadRequest(new { message = check.Value });

            var entity = model.GetAbsenceRequest();
            entity.TeacherId = teacherId;

            _baseRepository.Add(entity);
            await _baseRepository.SaveChangesAsync();

            return CreatedAtAction(nameof(Get), new { id = entity.Id }, new AbsenceRequestResponse(entity));
        }


        [HttpPut("{id}/cancel")]
        [Authorize(Roles = $"{nameof(RoleIds.Teacher)}")]
        public async Task<IActionResult> Cancel(long id)
        {
            var entity = await _baseRepository.FindAsync(id);
            if (entity == null)
                return NotFound();

            if (!string.Equals(entity.Status, "Pending", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "Only requests with status 'Pending' can be cancelled." });


            entity.Status = "Canceled";
            entity.UpdatedAt = DateTime.UtcNow;

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("getAcademic")]
        [Authorize(Roles = $"{nameof(RoleIds.Teacher)}")]
        public IActionResult GetAcademic(ODataQueryOptions<AcademicManager> queryOptions)
        {
            var queryable = _academicManagerRepository.Query().Where(x => x.IsActive);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var academics = vm.Select(a => new
            {
                a.Id,
                a.FullName
            }).ToList();

            var response = new
            {
                Count = count,
                Value = academics
            };

            return Ok(response);
        }

        [HttpGet("my-schedules")]
        [Authorize(Roles = $"{nameof(RoleIds.Teacher)}")]
        public IActionResult GetSchedulesByTeacher( ODataQueryOptions<Schedule> queryOptions)
        {
            var teacherId = _currentUser.GetCurrentUserId();
            var queryable = _scheduleRepository.Query()
                .Include(s => s.Course)
                .Include(s => s.SubTeacher)
                .Where(s => s.TeacherId == teacherId && !s.IsDeleted)
                .Where(x => !x.IsDeleted)
                .Where(x => x.IsActive);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var result = vm.Select(s => new
            {
                s.Id,
                CourseName = s.Course != null ? s.Course.Name : null,
                s.StartTime,
                s.EndTime,
                s.ClassDate,
                FullName = s.SubTeacher?.FullName
            }).ToList();

            var response = new
            {
                Count = count,
                Value = result
            };

            return Ok(response);
        }

        [HttpGet("schedule/{scheduleId}")]
        [Authorize(Roles = $"{nameof(RoleIds.Teacher)}, {nameof(RoleIds.Academic)}")]
        public async Task<IActionResult> GetScheduleById(long scheduleId)
        {
            var schedule = await _scheduleRepository.Query()
                .Include(s => s.Course)
                .Include(s => s.SubTeacher)
                .Where(s => s.Id == scheduleId && !s.IsDeleted && s.IsActive)
                .FirstOrDefaultAsync();

            if (schedule == null)
                return NotFound(new { message = "Schedule not found." });

            var result = new
            {
                schedule.Id,
                CourseName = schedule.Course != null ? schedule.Course.Name : null,
                schedule.StartTime,
                schedule.EndTime,
                FullName = schedule.SubTeacher?.FullName
            };

            return Ok(result);
        }



    }
}
