using AIECMSApi.Data;
using AIECMSApi.DTOs.Requests.Users;
using AIECMSApi.DTOs.Responses.Users;
using AIECMSApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AIECMSApi.Repositories;

namespace AIECMSApi.Controllers.Academic
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = nameof(RoleIds.Academic))]
    public class ParentsController : ControllerBase
    {
        private readonly IRepository<Parent> _parentRepository;
        private readonly IRepository<Student> _studentRepository;
        public ParentsController(IRepository<Parent> parentRepository, IRepository<Student> studentRepository)
        {
            _parentRepository = parentRepository;
            _studentRepository = studentRepository;
        }

        // POST: api/Parents/link-students
        [HttpPost("link-students")]
        public async Task<IActionResult> LinkStudents([FromBody] LinkParentStudentRequest request)
        {
            var parent = await _parentRepository.Query().Include(p => p.Students).FirstOrDefaultAsync(p => p.Id == request.ParentId);
            if (parent == null)
                return NotFound("Parent not found");

            var students = await _studentRepository.Query().Where(s => request.StudentIds.Contains(s.Id)).ToListAsync();
            if (students.Count != request.StudentIds.Count)
                return BadRequest("One or more students not found");

            // Link new students
            foreach (var student in students)
            {
                student.ParentId = parent.Id;
                student.Parent = parent;
            }

            await _studentRepository.SaveChangesAsync();
            return Ok();
        }

        [HttpPost("unlink-students")]
        public async Task<IActionResult> UnlinkStudents([FromBody] LinkParentStudentRequest request)
        {
            var parent = await _parentRepository.Query().Include(p => p.Students).FirstOrDefaultAsync(p => p.Id == request.ParentId);
            if (parent == null)
                return NotFound("Parent not found");

            foreach (var studentId in request.StudentIds)
            {
                if(!parent.Students.Where(s => s.Id == studentId).Any())
                {
                    return BadRequest($"Student with ID {studentId} is not linked to this parent.");
                }
                var student = await _studentRepository.Query().FirstOrDefaultAsync(s => s.Id == studentId);
                if (student != null)
                {
                    student.ParentId = null;
                    student.Parent = null;
                }
            }
            await _studentRepository.SaveChangesAsync();
            return Ok();
        }

        // GET: api/Parents/{parentId}/students
        [HttpGet("{parentId}/students")]
        public async Task<ActionResult<ParentWithStudentsResponse>> GetParentWithStudents(long parentId)
        {
            var parent = await _parentRepository.Query().Include(p => p.Students).FirstOrDefaultAsync(p => p.Id == parentId);
            if (parent == null)
                return NotFound();

            var response = new ParentWithStudentsResponse
            {
                ParentId = parent.Id,
                FullName = parent.FullName,
                Email = parent.Email,
                Students = parent.Students.Select(s => new ParentWithStudentsResponse.StudentInfo
                {
                    Id = s.Id,
                    FullName = s.FullName,
                    Username = s.UserName,
                    Phone = s.PhoneNumber,
                    Email = s.Email
                }).ToList()
            };
            return Ok(response);
        }

        [HttpGet("student-suggest")]
        public async Task<IActionResult> GetStudentSuggest(string keyword)
        {
            var students = await _studentRepository.Query()
                .Where(s =>
                    s.ParentId == null
                    && (s.FullName.Contains(keyword)
                    ||  s.UserName.Contains(keyword)
                    || s.Email.Contains(keyword))
                    )
                .Select(s => new
                {
                    s.Id,
                    s.FullName,
                    s.UserName,
                    s.PhoneNumber,
                    s.Email
                })
                .ToListAsync();
            return Ok(students);
        }
    }
} 