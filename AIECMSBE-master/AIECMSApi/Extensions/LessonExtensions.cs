using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Extensions
{
    public static class LessonExtensions
    {
        public static async Task<(bool Success, string? Error)> CheckLessonRuleAsync(
            this LessonRequest request,
            IRepository<Lesson> lessonRepository,
            long subjectId,
            long? excludeId = null)
        {
            // Check for duplicate title within the same subject
            var existingLesson = await lessonRepository.Query()
                .FirstOrDefaultAsync(l => 
                    l.SubjectId == subjectId && 
                    l.Title == request.Title && 
                    !l.IsDeleted &&
                    (!excludeId.HasValue || l.Id != excludeId.Value));
                    
            if (existingLesson != null)
                return (false, "A lesson with this title already exists in this subject.");
                
            return (true, null);
        }

        public static Lesson GetLesson(this LessonRequest request, long subjectId)
        {
            return new Lesson
            {
                Title = request.Title,
                Content = request.Content,
                SubjectId = subjectId,
                IsActive = true,
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
        }

        public static void ToEntity(this LessonRequest request, Lesson entity)
        {
            entity.Title = request.Title;
            entity.Content = request.Content;
            entity.UpdatedAt = DateTime.UtcNow;
        }
    }
}
