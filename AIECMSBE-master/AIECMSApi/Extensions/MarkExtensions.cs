using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Extensions
{
    public static class MarkExtensions
    {
        public static async Task<(bool Success, string? Value)> CheckMarkRuleAsync(
            this MarkRequest model,
            IRepository<Mark> markRepo,
            IRepository<Course> courseRepo,
            IRepository<Student> studentRepo,
            IRepository<MarkColumn> markColumnRepo,
            IRepository<Enrollment> enrollmentRepo,
            long? excludeId = null)
        {
            var messages = new List<string>();

            // Check if course exists and is active
            var course = await courseRepo.Query()
                .Include(c => c.Subject)
                .FirstOrDefaultAsync(c => c.Id == model.CourseId && c.IsActive);
            if (course == null)
                messages.Add("Course not found or inactive.");

            // Check if student exists and is enrolled in the course
            var studentEnrolled = await enrollmentRepo.Query()
                .AnyAsync(e => e.StudentId == model.StudentId
                            && e.CourseId == model.CourseId
                            && e.IsActive);
            if (!studentEnrolled)
                messages.Add("Student not found or not enrolled in this course.");

            // Check if mark column exists and belongs to the course's subject mark type
            var markColumn = await markColumnRepo.Query()
                .Include(mc => mc.MarkType)
                .FirstOrDefaultAsync(mc => mc.Id == model.MarkColumnId && mc.IsActive);
            if (markColumn == null)
                messages.Add("Mark column not found or inactive.");
            else if (course != null)
            {
                // Get the mark type for this course's subject
                var subjectMarkType = await markColumnRepo.Query()
                    .Where(mc => mc.MarkType.SubjectId == course.SubjectId)
                    .Select(mc => mc.MarkType)
                    .FirstOrDefaultAsync();

                if (subjectMarkType == null || markColumn.MarkTypeId != subjectMarkType.Id)
                    messages.Add("Mark column does not belong to this course's mark type.");
            }

            // Check for duplicate mark entry
            var duplicateMark = await markRepo.Query()
                .AnyAsync(m => m.StudentId == model.StudentId
                            && m.CourseId == model.CourseId
                            && m.MarkColumnId == model.MarkColumnId
                            && (!excludeId.HasValue || m.Id != excludeId));
            if (duplicateMark)
                messages.Add("Mark already exists for this student in this course and mark column.");

            if (messages.Count > 0)
            {
                return (false, string.Join(" ", messages));
            }

            return (true, null);
        }

        public static async Task<(bool Success, string? Value)> CheckToggleActiveRuleAsync(
            this ToggleMarkActiveRequest model,
            IRepository<Mark> markRepo,
            IRepository<Course> courseRepo,
            IRepository<Enrollment> enrollmentRepo)
        {
            var messages = new List<string>();

            // Check if course exists
            var course = await courseRepo.Query()
                .Include(c => c.Subject)
                .FirstOrDefaultAsync(c => c.Id == model.CourseId && c.IsActive);
            if (course == null)
                messages.Add("Course not found or inactive.");

            if (model.IsActive && course != null)
            {
                // Get all students enrolled in the course
                var enrolledStudentIds = await enrollmentRepo.Query()
                    .Where(e => e.CourseId == model.CourseId && e.IsActive)
                    .Select(e => e.StudentId)
                    .ToListAsync();

                // Check if all students have at least one mark in any column
                foreach (var studentId in enrolledStudentIds)
                {
                    var hasAnyMark = await markRepo.Query()
                        .AnyAsync(m => m.StudentId == studentId
                                    && m.CourseId == model.CourseId
                                    && m.Score.HasValue);

                    if (!hasAnyMark)
                    {
                        var student = await enrollmentRepo.Query()
                            .Where(e => e.StudentId == studentId)
                            .Select(e => e.Student)
                            .FirstOrDefaultAsync();

                        messages.Add($"All students must have at least one mark before activation.");
                        break; // Stop checking after finding the first student without marks
                    }
                }
            }

            if (messages.Count > 0)
            {
                return (false, string.Join(" ", messages));
            }

            return (true, null);
        }

        public static Mark GetMark(this MarkRequest model)
        {
            return new Mark
            {
                StudentId = model.StudentId,
                CourseId = model.CourseId,
                MarkColumnId = model.MarkColumnId,
                Score = model.Score,
                IsActive = false, // Default to false as per requirement
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
        }

        public static void ToEntity(this MarkRequest model, Mark entity)
        {
            entity.Score = model.Score;
            entity.UpdatedAt = DateTime.UtcNow;
        }

    }
}
