using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.EntityFrameworkCore;

namespace AIECMSApi.Extensions
{


    public static class EnrollmentExtensions
    {
        public static async Task<(bool Success, string? Message, int StatusCode)> CheckStudentExistsAsync(
            long studentId,
            IRepository<User> userRepository)
        {
            var student = await userRepository.Query()
                .Where(u => u.Id == studentId)
                .FirstOrDefaultAsync();

            if (student == null)
            {
                return (false, "Student not found", 404);
            }

            return (true, null, 200);
        }

        public static List<Enrollment> GetEnrollments(this EnrollmentRequest model)
        {
            var now = model.EnrollmentDate ?? DateTime.UtcNow;
            return model.StudentIds.Select(studentId => new Enrollment
            {
                StudentId = studentId,
                EnrollmentDate = now,
                IsActive = true
            }).ToList();
        }

        public static async Task<(bool Success, string? Message)> CheckBusinessRuleAsync(
            long courseId,
            IRepository<Schedule> scheduleRepository)
        {
            var schedules = await scheduleRepository.Query()
                .Where(s => s.CourseId == courseId && !s.IsDeleted)
                .ToListAsync();

            if (!schedules.Any())
            {
                // No schedules, allow enroll/remove
                return (true, null);
            }

            var now = DateTime.Now;
            var minDate = schedules.Min(s => s.ClassDate);

            if (now < minDate)
            {
                // Course has not started yet, allow enroll/remove
                return (true, null);
            }
            else
            {
                // Course is ongoing or has ended, do not allow
                return (false, "Cannot enroll or remove students after the course has started.");
            }
        }


    }
}