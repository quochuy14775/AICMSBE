using AIECMSApi.DTOs.Requests.Users;
using AIECMSApi.Models;
using Microsoft.AspNetCore.Identity;

namespace AIECMSApi.Extensions
{
    public static class UserExtensions
    {
        public static async Task<(bool Success, string? Value)> CheckUserRuleAsync(
            this UserRequest model,
            UserManager<User> userManager,
            long? excludeId = null)
        {
            // Check if username already exists
            var existingUserByUsername = await userManager.FindByNameAsync(model.UserName);
            if (existingUserByUsername != null && (!excludeId.HasValue || existingUserByUsername.Id != excludeId))
            {
                return (false, "A user with this username already exists.");
            }

            // Check if email already exists
            var existingUserByEmail = await userManager.FindByEmailAsync(model.Email);
            if (existingUserByEmail != null && (!excludeId.HasValue || existingUserByEmail.Id != excludeId))
            {
                return (false, "A user with this email already exists.");
            }

            return (true, null);
        }

        public static User GetUser(this UserRequest model)
        {
            User user;

            // Create appropriate user type based on role
            switch (model.RoleId)
            {
                case 1L: // Admin
                case 2L: // Academic
                    user = new AcademicManager();
                    break;
                case 3L: // Teacher
                    user = new Teacher();
                    break;
                case 4L: // Student
                    var student = new Student();
                    if (model.EnrollmentDate.HasValue)
                    {
                        student.EnrollmentDate = model.EnrollmentDate.Value;
                        student.CurriculumId = model.curriculumId ?? 1; // Ensure CurriculumId is set
                    }
                    user = student;
                    break;
                case 5L: // Parent
                    user = new Parent();
                    break;
                default:
                    user = new User();
                    break;
            }

            // Set common properties
            user.FullName = model.FullName;
            user.Email = model.Email;
            user.UserName = model.UserName;
            user.PhoneNumber = model.PhoneNumber;
            user.DateOfBirth = model.DateOfBirth;
            user.Address = model.Address;
            user.Gender = model.Gender;
            user.CreatedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
            user.IsActive = true;
            user.EmailConfirmed = true; // Auto-confirm for admin-created users

            return user;
        }

        public static void ToEntity(this UserRequest model, User entity)
        {
            entity.FullName = model.FullName;
            entity.Email = model.Email;
            entity.UserName = model.UserName;
            entity.PhoneNumber = model.PhoneNumber;
            entity.DateOfBirth = model.DateOfBirth;
            entity.Address = model.Address;
            entity.Gender = model.Gender;
            entity.UpdatedAt = DateTime.UtcNow;

            // Update student-specific properties if applicable
            if (entity is Student student && model.EnrollmentDate.HasValue)
            {
                student.EnrollmentDate = model.EnrollmentDate.Value;
            }
        }
    }
} 