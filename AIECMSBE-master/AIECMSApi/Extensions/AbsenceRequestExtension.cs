using AIECMSApi.DTOs.Requests.Teachers;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Extensions
{
    public static class AbsenceRequestExtension
    {
        public static async Task<(bool Success, string? Value)> CheckAbsenceRequestRuleAsync(
     this AbsenceRequest model,
     IRepository<TeacherAbsenceRequest> repository,
     long? excludeId = null)
        {
            var existingRequests = await repository.Query()
                .Where(x =>
                    x.ScheduleId == model.ScheduleId
                    && (!excludeId.HasValue || x.Id != excludeId)
                )
                .ToListAsync();

            if (!existingRequests.Any())
            {
                return (true, null);
            }

            var activeRequests = existingRequests
                .Where(x => !string.Equals(x.Status, "Canceled", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (activeRequests.Any())
            {
                return (false, $"A duplicate absence request exists for this teacher and schedule. Found {activeRequests.Count} active request(s).");
            }

            return (true, null);
        }


        public static TeacherAbsenceRequest GetAbsenceRequest(this AbsenceRequest model)
        {
            return new TeacherAbsenceRequest
            {
                RequestDate = model.RequestDate,
                ScheduleId = model.ScheduleId,
                ReviewedByAcademicManagerId = model.ReviewedByAcademicManagerId,
                Status = model.Status,
                Reason = model.Reason
            };
        }

        public static void ToEntity(this AbsenceRequest model, TeacherAbsenceRequest entity)
        {
            entity.ScheduleId = model.ScheduleId;
            entity.Status = model.Status;
            entity.Reason = model.Reason;
        }
    }
}
