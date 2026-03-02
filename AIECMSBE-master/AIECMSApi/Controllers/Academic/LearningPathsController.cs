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
    [Route("api/Curriculums/{curriculumId}/LearningPaths")]
    public class LearningPathsController : BaseController<LearningPath>
    {
        private readonly IRepository<Curriculum> _curriculumRepo;
        private readonly IRepository<Subject> _subjectRepo;

        public LearningPathsController(
            IRepository<LearningPath> learningPathRepo,
            IRepository<Curriculum> curriculumRepo,
            IRepository<Subject> subjectRepo,
            ICurrentUser currentUser)
            : base(learningPathRepo, currentUser)
        {
            _curriculumRepo = curriculumRepo;
            _subjectRepo = subjectRepo;
        }

        [HttpGet]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)},{nameof(RoleIds.Teacher)},{nameof(RoleIds.Student)}")]
        public async Task<IActionResult> Get(long curriculumId, ODataQueryOptions<LearningPath> queryOptions)
        {
            var curriculum = await _curriculumRepo.Query()
                .FirstOrDefaultAsync(c => c.Id == curriculumId && !c.IsDeleted);

            if (curriculum == null)
                return NotFound("Curriculum not found");

            var queryable = _baseRepository.Query()
                .Include(lp => lp.Subject)
                .Include(lp => lp.Curriculum)
                .Where(lp => lp.CurriculumId == curriculumId);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<LearningPathResponse>
            {
                Count = count,
                Value = vm.Select(lp => new LearningPathResponse(lp))
            };

            return Ok(response);
        }

        [HttpGet("{id}")]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)},{nameof(RoleIds.Teacher)},{nameof(RoleIds.Student)}")]
        public async Task<IActionResult> GetById(long curriculumId, long id)
        {
            var learningPath = await _baseRepository.Query()
                .Include(lp => lp.Subject)
                .Include(lp => lp.Curriculum)
                .FirstOrDefaultAsync(lp => lp.Id == id && lp.CurriculumId == curriculumId);

            if (learningPath == null)
                return NotFound();

            return Ok(new LearningPathResponse(learningPath));
        }

        [HttpPost]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
        public async Task<IActionResult> Post(long curriculumId, [FromBody] LearningPathRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var validation = await model.ValidateLearningPathAsync(
                _subjectRepo, _curriculumRepo, _baseRepository, curriculumId);

            if (!validation.Success)
                return BadRequest(validation.Error);

            var learningPath = new LearningPath
            {
                CurriculumId = curriculumId,
                SubjectId = model.SubjectId,
                Level = model.Level,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _baseRepository.Add(learningPath);
            await _baseRepository.SaveChangesAsync();

            var createdLearningPath = await _baseRepository.Query()
                .Include(lp => lp.Subject)
                .Include(lp => lp.Curriculum)
                .FirstOrDefaultAsync(lp => lp.Id == learningPath.Id);

            if (createdLearningPath == null)
                return NotFound();

            return CreatedAtAction(nameof(GetById),
                new { curriculumId, id = learningPath.Id },
                new LearningPathResponse(createdLearningPath));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
        public async Task<IActionResult> Put(long curriculumId, long id, [FromBody] LearningPathRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var learningPath = await _baseRepository.Query()
                .FirstOrDefaultAsync(lp => lp.Id == id && lp.CurriculumId == curriculumId);

            if (learningPath == null)
                return NotFound();

            var validation = await model.ValidateLearningPathAsync(
                _subjectRepo, _curriculumRepo, _baseRepository, curriculumId, id);

            if (!validation.Success)
                return BadRequest(validation.Error);

            learningPath.SubjectId = model.SubjectId;
            learningPath.Level = model.Level;
            learningPath.UpdatedAt = DateTime.UtcNow;

            await _baseRepository.SaveChangesAsync();

            var updatedLearningPath = await _baseRepository.Query()
                .Include(lp => lp.Subject)
                .Include(lp => lp.Curriculum)
                .FirstOrDefaultAsync(lp => lp.Id == id);

            if (updatedLearningPath == null)
                return NotFound();

            return Ok(new LearningPathResponse(updatedLearningPath));
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
        public async Task<IActionResult> Delete(long curriculumId, long id)
        {
            var learningPath = await _baseRepository.Query()
                .FirstOrDefaultAsync(lp => lp.Id == id && lp.CurriculumId == curriculumId);

            if (learningPath == null)
                return NotFound();

            _baseRepository.Remove(learningPath);
            await _baseRepository.SaveChangesAsync();

            return NoContent();
        }
    }
}
