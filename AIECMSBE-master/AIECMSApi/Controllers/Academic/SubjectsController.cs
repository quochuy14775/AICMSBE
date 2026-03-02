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
    public class SubjectsController : BaseController<Subject>
    {
        private readonly IRepository<Curriculum> _curriculumRepo;
        private readonly IRepository<LearningPath> _learningPathRepo;
        private readonly IRepository<MarkType> _markTypeRepo;
        private readonly IRepository<MarkColumn> _markColumnRepo;
        private readonly IRepository<Mark> _markRepo;

        public SubjectsController(
            IRepository<Subject> subjectRepo,
            IRepository<Curriculum> curriculumRepo,
            IRepository<LearningPath> learningPathRepo,
            IRepository<MarkType> markTypeRepo,
            IRepository<MarkColumn> markColumnRepo,
            IRepository<Mark> markRepo,
            ICurrentUser currentUser)
            : base(subjectRepo, currentUser)
        {
            _curriculumRepo = curriculumRepo;
            _learningPathRepo = learningPathRepo;
            _markTypeRepo = markTypeRepo;
            _markColumnRepo = markColumnRepo;
            _markRepo = markRepo;
        }

        [HttpGet]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)},{nameof(RoleIds.Teacher)},{nameof(RoleIds.Student)}")]
        public IActionResult Get(
            ODataQueryOptions<Subject> queryOptions,
            long? curriculumId = null)
        {
            var queryable = _baseRepository.Query()
                .Where(x => !x.IsDeleted);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<SubjectResponse>
            {
                Count = count,
                Value = vm.Select(x => new SubjectResponse(x))
            };

            return Ok(response);
        }

        [HttpGet("{id}")]
        [Authorize(Roles = $"{nameof(RoleIds.Academic)},{nameof(RoleIds.Teacher)},{nameof(RoleIds.Student)}")]
        public async Task<IActionResult> Get(long id)
        {
            var subject = await _baseRepository.Query()
                .Include(s => s.Courses)
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (subject == null) return NotFound();

            // Get mark types with columns for this subject
            var markTypes = await _markTypeRepo.Query()
                .Where(mt => mt.SubjectId == id && mt.IsActive)
                .Include(mt => mt.MarkColumns.Where(mc => mc.IsActive))
                .OrderBy(mt => mt.CreatedAt)
                .ToListAsync();

            var response = new SubjectDetailResponse(subject);
            response.MarkTypes = markTypes.Select(mt => new SubjectMarkTypeResponse(mt)).ToList();

            return Ok(response);
        }

        [HttpPost]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Post([FromBody] SubjectRequest model)
        {
            var validationResponse = await model.CheckSubjectRuleAsync(
                _baseRepository, _curriculumRepo, _markTypeRepo, _markRepo, _markColumnRepo);
            
            if (!ModelState.IsValid)
                validationResponse.MergeModelState(ModelState);

            if (!validationResponse.IsValid)
                return BadRequest(validationResponse);

            var entity = model.GetSubject();
            _baseRepository.Add(entity);
            await _baseRepository.SaveChangesAsync();

            // Create MarkTypes if provided
            if (model.MarkTypes != null && model.MarkTypes.Count > 0)
            {
                foreach (var markTypeData in model.MarkTypes)
                {
                    var markType = new MarkType
                    {
                        Name = markTypeData.Name,
                        Description = markTypeData.Description,
                        PassPercentage = markTypeData.PassPercentage,
                        SubjectId = entity.Id,
                        IsActive = markTypeData.IsActive,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    };
                    _markTypeRepo.Add(markType);
                    await _markTypeRepo.SaveChangesAsync(); // Save to get ID

                    // Create MarkColumns if provided
                    if (markTypeData.MarkColumns != null && markTypeData.MarkColumns.Count > 0)
                    {
                        foreach (var columnData in markTypeData.MarkColumns)
                        {
                            var markColumn = new MarkColumn
                            {
                                Name = columnData.Name,
                                Weight = columnData.Weight,
                                MaxScore = columnData.MaxScore,
                                MarkTypeId = markType.Id,
                                DisplayOrder = columnData.DisplayOrder,
                                IsActive = columnData.IsActive,
                                CreatedAt = DateTime.UtcNow,
                                UpdatedAt = DateTime.UtcNow,
                            };
                            _markColumnRepo.Add(markColumn);
                        }
                        await _markColumnRepo.SaveChangesAsync();
                    }
                }
            }

            return CreatedAtAction(nameof(Get), new { id = entity.Id },
                new SubjectResponse(entity));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Put(long id, [FromBody] SubjectRequest model)
        {
            var entity = await _baseRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (entity == null)
                return NotFound();

            var validationResponse = await model.CheckSubjectRuleAsync(
                _baseRepository, _curriculumRepo, _markTypeRepo, _markRepo, _markColumnRepo, id);
            
            if (!ModelState.IsValid)
                validationResponse.MergeModelState(ModelState);

            if (!validationResponse.IsValid)
                return BadRequest(validationResponse);

            model.ToEntity(entity);
            
            // Handle MarkType sync
            await model.SyncMarkTypes(entity, _markTypeRepo, _markColumnRepo);
            
            await _baseRepository.SaveChangesAsync();

            return NoContent();
        }

        [HttpPut("delete")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Delete([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id) && !x.IsDeleted)
                .ToListAsync();

            if (!entities.Any()) return NotFound();

            foreach (var e in entities)
                e.IsDeleted = true;

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("disable")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Disable([FromBody] List<long> ids)
        {
            var list = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id) && x.IsActive)
                .ToListAsync();
            
            if (list.Any())
            {
                list.ForEach(x => x.IsActive = false);
                await _baseRepository.SaveChangesAsync();
            }
            
            return Ok();
        }

        [HttpPut("enable")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Enable([FromBody] List<long> ids)
        {
            var list = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id) && !x.IsActive)
                .ToListAsync();
            
            if (list.Any())
            {
                list.ForEach(x => x.IsActive = true);
                await _baseRepository.SaveChangesAsync();
            }
            
            return Ok();
        }
        
        [HttpGet("suggest")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> Suggest(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return Ok(new List<object>());

            var subjects = await _baseRepository.Query()
                .Where(x => !x.IsDeleted && x.IsActive && (x.Name.Contains(keyword) || x.Code.Contains(keyword)))
                .OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Name, x.Code })
                .Take(10)
                .ToListAsync();

            return Ok(subjects);
        }

        [HttpGet("search-for-learning-path")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<IActionResult> SearchForLearningPath(long curriculumId, string keyword = "")
        {
            var curriculum = await _curriculumRepo.Query()
                .FirstOrDefaultAsync(x => x.Id == curriculumId && !x.IsDeleted);
            
            if (curriculum == null)
                return BadRequest("Curriculum not found");

            var existingSubjectIds = await _learningPathRepo.Query()
                .Where(lp => lp.CurriculumId == curriculumId)
                .Select(lp => lp.SubjectId)
                .ToListAsync();

            var queryable = _baseRepository.Query()
                .Where(x => !x.IsDeleted && x.IsActive && !existingSubjectIds.Contains(x.Id));

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                queryable = queryable.Where(x => x.Name.Contains(keyword) || x.Code.Contains(keyword));
            }

            var subjects = await queryable
                .OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Name, x.Code })
                .Take(10)
                .ToListAsync();

            return Ok(subjects);
        }
    }
}
        