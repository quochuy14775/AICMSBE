using AIECMSApi.Data;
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
    [Route("api/[controller]")]
    public class CurriculumsController : BaseController<Curriculum>
    {
        public CurriculumsController(IRepository<Curriculum> curriculumRepo,
            ICurrentUser currentUser) : base(curriculumRepo, currentUser)
        {
        }

        [HttpGet]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)},{nameof(RoleIds.Teacher)},{nameof(RoleIds.Student)}")]
        public IActionResult Get(ODataQueryOptions<Curriculum> queryOptions)
        {
            var queryable = _baseRepository.Query()
                .Where(x => !x.IsDeleted);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<CurriculumResponse>
            {
                Count = count,
                Value = vm.Select(x => new CurriculumResponse(x))
            };

            return Ok(response);
        }

        [HttpGet("{id}")]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)},{nameof(RoleIds.Teacher)},{nameof(RoleIds.Student)}")]
        public async Task<IActionResult> Get(long id)
        {
            var curriculum = await _baseRepository.Query()
                .Include(x => x.LearningPaths)
                    .ThenInclude(lp => lp.Subject)
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (curriculum == null) return NotFound();

            return Ok(new CurriculumDetailResponse(curriculum));
        }



        [HttpPost]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
        public async Task<IActionResult> Post([FromBody] CurriculumRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var check = await model.CheckCurriculumRuleAsync(_baseRepository);
            if (!check.Success)
                return BadRequest(check.Value);

            var entity = model.GetCurriculum();
            entity.IsActive = true;
            _baseRepository.Add(entity);
            await _baseRepository.SaveChangesAsync();

            return CreatedAtAction(nameof(Get), new { id = entity.Id }, new CurriculumResponse(entity));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
        public async Task<IActionResult> Put(long id, [FromBody] CurriculumRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var entity = await _baseRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (entity == null)
                return NotFound();

            var check = await model.CheckCurriculumRuleAsync(_baseRepository, id);
            if (!check.Success)
                return BadRequest(check.Value);

            model.ToEntity(entity);
            await _baseRepository.SaveChangesAsync();
            return Ok(new CurriculumResponse(entity));
        }

        [HttpPut("delete")]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
        public async Task<IActionResult> Delete([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id) && !x.IsDeleted)
                .ToListAsync();

            if (!entities.Any())
                return NotFound();

            foreach (var entity in entities)
            {
                entity.IsDeleted = true;
                entity.UpdatedAt = DateTime.UtcNow;
            }

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("disable")]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
        public async Task<IActionResult> Disable([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id) )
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
        [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
        public async Task<IActionResult> Enable([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id) )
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
        [Authorize(Roles = $"{nameof(RoleIds.Academic)},{nameof(RoleIds.Teacher)},{nameof(RoleIds.Student)}")]
        public async Task<IActionResult> Suggest(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return Ok(new List<object>());

            var curriculums = await _baseRepository.Query()
                .Where(x => !x.IsDeleted && x.IsActive && (x.Name.Contains(keyword) || x.Code.Contains(keyword)))
                .OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Code, x.Name })
                .Take(10)
                .ToListAsync();

            return Ok(curriculums);
        }
    }
}