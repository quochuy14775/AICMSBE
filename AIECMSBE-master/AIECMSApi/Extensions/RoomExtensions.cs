using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Extensions
{
    public static class RoomExtensions
    {
        public static async Task<(bool Success, string? Value)> CheckRoomRuleAsync(
            this RoomRequest model,
            IRepository<Room> repository,
            long? excludeId = null)
        {
            var messages = new List<string>();

            var existingByName = await repository.Query()
                .Where(x => x.Name == model.Name && (!excludeId.HasValue || x.Id != excludeId) && !x.IsDeleted)
                .FirstOrDefaultAsync();

            if (existingByName != null)
            {
                messages.Add("A room with this name already exists.");
            }

            if (messages.Count > 0)
            {
                return (false, string.Join(" ", messages));
            }

            return (true, null);
        }

        public static Room GetRoom(this RoomRequest model)
        {
            return new Room
            {
                Name = model.Name,
                Location = model.Location,
                Capacity = model.Capacity,
                Description = model.Description,
                IsActive = model.IsActive
            };
        }

        public static void ToEntity(this RoomRequest model, Room entity)
        {
            entity.Name = model.Name;
            entity.Location = model.Location;
            entity.Capacity = model.Capacity;
            entity.Description = model.Description;
            entity.IsActive = model.IsActive;
        }
    }
}
