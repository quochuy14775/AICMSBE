using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Extensions
{
    public static class LearningPathExtensions
    {
        public static async Task<(bool Success, string? Error)> ValidateLearningPathAsync(
            this LearningPathRequest request,
            IRepository<Subject> subjectRepo,
            IRepository<Curriculum> curriculumRepo,
            IRepository<LearningPath> learningPathRepo,
            long curriculumId,
            long? excludeId = null)
        {
            // Check if curriculum exists and is not deleted
            var curriculum = await curriculumRepo.Query()
                .FirstOrDefaultAsync(c => c.Id == curriculumId && !c.IsDeleted);
                
            if (curriculum == null)
                return (false, "Curriculum not found or has been deleted.");
                
            // Check if subject exists, is active, and not deleted
            var subject = await subjectRepo.Query()
                .FirstOrDefaultAsync(s => s.Id == request.SubjectId && !s.IsDeleted && s.IsActive);
                
            if (subject == null)
                return (false, "Subject not found, inactive, or has been deleted.");
                
            // Check for duplicate subject in the same curriculum
            var existingPath = await learningPathRepo.Query()
                .FirstOrDefaultAsync(lp => 
                    lp.CurriculumId == curriculumId && 
                    lp.SubjectId == request.SubjectId && 
                    (!excludeId.HasValue || lp.Id != excludeId.Value));
                    
            if (existingPath != null)
                return (false, "This subject is already included in the curriculum.");
            return (true, null);
        }
    }
}
