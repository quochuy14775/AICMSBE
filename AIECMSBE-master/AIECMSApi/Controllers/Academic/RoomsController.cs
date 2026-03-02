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
    [Authorize(Roles = $"{nameof(RoleIds.Academic)}")]
    public class RoomsController : BaseController<Room>
    {
        public RoomsController(IRepository<Room> roomRepo, ICurrentUser currentUser)
            : base(roomRepo, currentUser)
        {
        }

        [HttpGet]
        public IActionResult Get(ODataQueryOptions<Room> queryOptions)
        {
            var queryable = _baseRepository.Query().Where(x => !x.IsDeleted);

            var (count, vm) = queryable.AppendQueryOptions(queryOptions);

            var response = new ODataResponse<RoomResponse>
            {
                Count = count,
                Value = vm.Select(x => new RoomResponse(x))
            };

            return Ok(response);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            var room = await _baseRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (room == null) return NotFound();

            return Ok(new RoomDetailResponse(room));
        }

        [HttpPost("{id}/generate-code")]
        public async Task<IActionResult> GenerateAttendanceCode(long id)
        {
            var room = await _baseRepository.Query().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (room == null)
                return NotFound(new { message = "Room not found" });

            // Generate a unique code (8-char alphanumeric, not used by any room)
            string code;
            var rnd = new Random();
            do
            {
                code = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
            } while (await _baseRepository.Query().AnyAsync(x => x.AttendanceCode == code));

            room.AttendanceCode = code;
            await _baseRepository.SaveChangesAsync();
            return Ok(new { roomId = room.Id, attendanceCode = code });
        }

        [HttpPost]
        public async Task<IActionResult> Post([FromBody] RoomRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var check = await model.CheckRoomRuleAsync(_baseRepository);
            if (!check.Success)
                return BadRequest(new { message = check.Value });

            var entity = model.GetRoom();
            // Set or generate unique attendance code
            if (!string.IsNullOrWhiteSpace(model.AttendanceCode))
            {
                // Ensure code is unique
                var exists = await _baseRepository.Query().AnyAsync(x => x.AttendanceCode == model.AttendanceCode);
                if (exists)
                    return BadRequest(new { message = "Attendance code already exists." });
                entity.AttendanceCode = model.AttendanceCode;
            }
            else
            {
                string code;
                do
                {
                    code = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
                } while (await _baseRepository.Query().AnyAsync(x => x.AttendanceCode == code));
                entity.AttendanceCode = code;
            }
            _baseRepository.Add(entity);
            await _baseRepository.SaveChangesAsync();

            return CreatedAtAction(nameof(Get), new { id = entity.Id }, new RoomDetailResponse(entity));
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Put(long id, [FromBody] RoomRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var entity = await _baseRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (entity == null)
                return NotFound();

            var check = await model.CheckRoomRuleAsync(_baseRepository, id);
            if (!check.Success)
                return BadRequest(new { message = check.Value });

            model.ToEntity(entity);
            // Set or update attendance code if provided
            if (!string.IsNullOrWhiteSpace(model.AttendanceCode))
            {
                var exists = await _baseRepository.Query().AnyAsync(x => x.AttendanceCode == model.AttendanceCode && x.Id != id);
                if (exists)
                    return BadRequest(new { message = "Attendance code already exists." });
                entity.AttendanceCode = model.AttendanceCode;
            }
            await _baseRepository.SaveChangesAsync();
            return Ok(new RoomDetailResponse(entity));
        }

        [HttpPut("delete")]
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
            }

            await _baseRepository.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("disable")]
        public async Task<IActionResult> Disable([FromBody] List<long> ids)
        {
            var entities = await _baseRepository.Query()
                .Where(x => ids.Contains(x.Id))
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
                .Where(x => ids.Contains(x.Id))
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
    }
}
