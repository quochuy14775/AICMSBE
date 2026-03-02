using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Extensions
{
    public static class CurriculumExtensions
    {
        public static async Task<(bool Success, string? Value)> CheckCurriculumRuleAsync(
    this CurriculumRequest model,
    IRepository<Curriculum> repository,
    long? excludeId = null)
        {
            var messages = new List<string>();

            var existingByName = await repository.Query()
                .Where(x => x.Name == model.Name && (!excludeId.HasValue || x.Id != excludeId) && !x.IsDeleted)
                .FirstOrDefaultAsync();

            if (existingByName != null)
            {
                messages.Add("A curriculum with this name already exists.");
            }

            var existingByCode = await repository.Query()
                .Where(x => x.Code == model.Code && (!excludeId.HasValue || x.Id != excludeId) && !x.IsDeleted)
                .FirstOrDefaultAsync();

            if (existingByCode != null)
            {
                messages.Add("A curriculum with this code already exists.");
            }

            if (messages.Count > 0)
            {
                return (false, string.Join(" ", messages));
            }

            return (true, null);
        }

        public static Curriculum GetCurriculum(this CurriculumRequest model)
        {
            return new Curriculum
            {
                Name = model.Name,
                Code = model.Code,
                Description = model.Description,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
        }

        public static void ToEntity(this CurriculumRequest model, Curriculum entity)
        {
            entity.Name = model.Name;
            entity.Description = model.Description;
            entity.Code = model.Code;
            entity.UpdatedAt = DateTime.UtcNow;
            entity.IsActive = model.IsActive;
        }
    }
} 