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

namespace AIECMSApi.Controllers.Academic
{
    [Route("api/subjects/{subjectId}/lessons")]
    public class LessonsController : BaseController<Lesson>
    {
        private readonly IRepository<Subject> _subjectRepository;

        public LessonsController(
            IRepository<Lesson> lessonRepository,
            IRepository<Subject> subjectRepository,
            ICurrentUser currentUser)
            : base(lessonRepository, currentUser)
        {
            _subjectRepository = subjectRepository;
        }

        [HttpGet]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)},{nameof(RoleIds.Teacher)},{nameof(RoleIds.Student)}")]
        public async Task<IActionResult> Get(
            long subjectId,
            ODataQueryOptions<Lesson> queryOptions)
        {
            var subject = await _subjectRepository.Query()
                .FirstOrDefaultAsync(s => s.Id == subjectId && !s.IsDeleted);
            
            if (subject == null)
                return NotFound("Subject not found or has been deleted.");

            var queryable = _baseRepository.Query()
                .Where(l => l.SubjectId == subjectId && !l.IsDeleted)
                .Include(l => l.Subject);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<LessonResponse>
            {
                Count = count,
                Value = vm.Select(l => new LessonResponse(l))
            };

            return Ok(response);
        }

        [HttpGet("{id}")]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)},{nameof(RoleIds.Teacher)},{nameof(RoleIds.Student)}")]
        public async Task<IActionResult> Get(long subjectId, long id)
        {
            var subject = await _subjectRepository.Query()
                .FirstOrDefaultAsync(s => s.Id == subjectId && !s.IsDeleted);
            
            if (subject == null)
                return NotFound("Subject not found or has been deleted.");

            var lesson = await _baseRepository.Query()
                .Include(l => l.Subject)
                .Include(l => l.LessonSchedules)
                    .ThenInclude(ls => ls.Schedule)
                        .ThenInclude(s => s.Course)
                .FirstOrDefaultAsync(l => l.Id == id && l.SubjectId == subjectId && !l.IsDeleted);

            if (lesson == null)
                return NotFound("Lesson not found or does not belong to this subject.");

            return Ok(new LessonDetailResponse(lesson));
        }

        [HttpPost]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Post(long subjectId, [FromBody] LessonRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var subject = await _subjectRepository.Query()
                .FirstOrDefaultAsync(s => s.Id == subjectId && !s.IsDeleted && s.IsActive);
            
            if (subject == null)
                return BadRequest("Subject not found, inactive, or has been deleted.");

            var check = await model.CheckLessonRuleAsync(_baseRepository, subjectId);
            if (!check.Success)
                return BadRequest(check.Error);

            var entity = model.GetLesson(subjectId);
            _baseRepository.Add(entity);
            await _baseRepository.SaveChangesAsync();

            entity.Subject = subject;

            return CreatedAtAction(nameof(Get), 
                new { subjectId = subjectId, id = entity.Id }, 
                new LessonResponse(entity));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Put(long subjectId, long id, [FromBody] LessonRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var subject = await _subjectRepository.Query()
                .FirstOrDefaultAsync(s => s.Id == subjectId && !s.IsDeleted);
            
            if (subject == null)
                return NotFound("Subject not found or has been deleted.");

            var entity = await _baseRepository.Query()
                .FirstOrDefaultAsync(l => l.Id == id && l.SubjectId == subjectId && !l.IsDeleted);

            if (entity == null)
                return NotFound("Lesson not found, has been deleted, or does not belong to this subject.");

            var check = await model.CheckLessonRuleAsync(_baseRepository, subjectId, id);
            if (!check.Success)
                return BadRequest(check.Error);

            model.ToEntity(entity);
            await _baseRepository.SaveChangesAsync();

            return NoContent();
        }

        [HttpPut("delete")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Delete(long subjectId, [FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Where(l => ids.Contains(l.Id) && l.SubjectId == subjectId && !l.IsDeleted)
                .ToListAsync();

            if (!entities.Any())
                return NotFound();

            foreach (var entity in entities)
                entity.IsDeleted = true;

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("disable")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Disable(long subjectId, [FromBody] List<long> ids)
        {
            var subject = await _subjectRepository.Query()
                .FirstOrDefaultAsync(s => s.Id == subjectId && !s.IsDeleted);
            
            if (subject == null)
                return NotFound("Subject not found or has been deleted.");

            var entities = await _baseRepository.Query()
                .Where(l => ids.Contains(l.Id) && l.SubjectId == subjectId && l.IsActive && !l.IsDeleted)
                .ToListAsync();

            if (entities.Any())
            {
                entities.ForEach(entity => entity.IsActive = false);
                await _baseRepository.SaveChangesAsync();
            }
            
            return Ok();
        }

        [HttpPut("enable")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Enable(long subjectId, [FromBody] List<long> ids)
        {
            var subject = await _subjectRepository.Query()
                .FirstOrDefaultAsync(s => s.Id == subjectId && !s.IsDeleted);
            
            if (subject == null)
                return NotFound("Subject not found or has been deleted.");

            var entities = await _baseRepository.Query()
                .Where(l => ids.Contains(l.Id) && l.SubjectId == subjectId && !l.IsActive && !l.IsDeleted)
                .ToListAsync();

            if (entities.Any())
            {
                entities.ForEach(entity => entity.IsActive = true);
                await _baseRepository.SaveChangesAsync();
            }
            
            return Ok();
        }
    }
}
