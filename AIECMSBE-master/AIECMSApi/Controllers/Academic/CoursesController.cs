using AIECMSApi.Data;
using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.DTOs.Responses;
using AIECMSApi.DTOs.Responses.Academic;
using AIECMSApi.Extensions;
using AIECMSApi.Models;
using AIECMSApi.Models.Enums;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Controllers.Academic
{
    [Route("api/[controller]")]
    [Authorize(Roles = nameof(RoleIds.Academic))]
    public class CoursesController : BaseController<Course>
    {
        private readonly IRepository<Subject> _subjectRepository;
        private readonly IRepository<Course> _courseRepository;
        private readonly IRepository<Enrollment> _enrollmentRepository;
        private readonly IRepository<Schedule> _scheduleRepository;
        public CoursesController(IRepository<Course> baseRepository, IRepository<Subject> subjectRepository, ICurrentUser currentUser, ApplicationDbContext dbContext, IRepository<Course> courseRepository, IRepository<Enrollment> enrollmentRepository, IRepository<Schedule> scheduleRepository) : base(baseRepository, currentUser)
        {
            _subjectRepository = subjectRepository;
            _courseRepository = courseRepository;
            _enrollmentRepository = enrollmentRepository;
            _scheduleRepository = scheduleRepository;
        }
        
        [HttpGet]
        public IActionResult Get(ODataQueryOptions<Course> queryOptions)
        {
            var queryable = _baseRepository.Query()
                .Where(x => !x.IsDeleted)
                .Include(x => x.Subject)
                .Include(x => x.MainTeacher); // Ensure MainTeacher is loaded

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<CourseResponse>
            {
                Count = count,
                Value = vm.Select(x => new CourseResponse(x))
            };

            return Ok(response);
        }
        
        [HttpGet("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            var course = await _courseRepository.Query()
                .Include(c => c.Subject)
                .Include(c => c.MainTeacher) // Ensure MainTeacher is loaded
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
            if (course == null)
                return NotFound();

            var enrollments = await _enrollmentRepository.Query()
                .Where(e => e.CourseId == course.Id)
                .ToListAsync();

            return Ok(new CourseDetailResponse(course, enrollments));
        }
        
        [HttpPost]
        public async Task<IActionResult> Post([FromBody] CourseRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var check = await model.CheckCourseRuleAsync(_baseRepository);
            if (!check.Success)
                return BadRequest(check.Value);

            var subject = await _subjectRepository.Query().FirstOrDefaultAsync(x => x.Id == model.SubjectId && !x.IsDeleted);
            if (subject == null)
                return BadRequest("Subject not found");

            var entity = model.GetCourse();
            entity.IsActive = model.IsActive;
            entity.AssignSubject(subject);
            _baseRepository.Add(entity);
            await _baseRepository.SaveChangesAsync();

            return CreatedAtAction(nameof(Get), new { id = entity.Id }, new CourseResponse(entity));
        }
        
        [HttpPut("{id}")]
        public async Task<IActionResult> Put(long id, [FromBody] CourseRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var entity = await _baseRepository.Query()
                .Include(x => x.Schedules) // Include schedules to check if they exist
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (entity == null)
                return NotFound();

            // Check course status and apply business rules
            if (entity.Status == CourseStatus.NotYet) {
                if (entity.Schedules != null && entity.Schedules.Any()) {
                    // If schedules exist, only allow deletion, not updates
                    return BadRequest("Cannot update the course as it has schedules");
                }
            } else if (entity.Status == CourseStatus.Started || entity.Status == CourseStatus.Ended) {
                return BadRequest("Cannot update the course as it is either ongoing or ended.");
            }

            var check = await model.CheckCourseRuleAsync(_baseRepository, id);
            if (!check.Success)
                return BadRequest(check.Value);

            var subject = await _subjectRepository.Query().FirstOrDefaultAsync(x => x.Id == model.SubjectId && !x.IsDeleted);
            if (subject == null)
                return BadRequest("Subject not found");

            model.ToEntity(entity);
            entity.AssignSubject(subject);
            await _baseRepository.SaveChangesAsync();

            return NoContent();
        }
        
        [HttpPut("delete")]
        public async Task<IActionResult> Delete([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id) && !x.IsDeleted)
                .Include(x => x.Schedules)
                .ToListAsync();

            if (!entities.Any())
                return NotFound();

            // Check business rule for each course before deleting
            foreach (var entity in entities)
            {
                var businessRule = await CourseExtensions.CheckBusinessRuleAsync(entity.Id, _baseRepository, _scheduleRepository);
                if (!businessRule.Success)
                    return BadRequest($"{businessRule.Value}");
            }

            foreach (var entity in entities)
            {
                // Allow deletion only for courses with status NotYet
                if (entity.Status == CourseStatus.Started || entity.Status == CourseStatus.Ended)
                {
                    return BadRequest($"Cannot delete the course as it is either ongoing or ended.");
                }

                entity.IsDeleted = true;
                entity.UpdatedAt = DateTime.UtcNow;
                if (entity.Schedules != null)
                {
                    foreach (var schedule in entity.Schedules)
                    {
                        schedule.IsDeleted = true;
                        schedule.UpdatedAt = DateTime.UtcNow;
                    }
                }
            }

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }
        [HttpPut("disable")]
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
        
        [HttpGet("suggest")]
        [Authorize(Roles = nameof(Academic))]
        public async Task<IActionResult> Suggest(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return Ok(new List<object>());

            var courses = await _baseRepository.Query()
                .Where(x => !x.IsDeleted && x.IsActive && x.Name.Contains(keyword))
                .OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Name })
                .Take(10)
                .ToListAsync();

            return Ok(courses);
        }
        


    }
}
