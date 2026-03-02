using AIECMSApi.Models;

namespace AIECMSApi.DTOs.Responses.Users
{
    public class UserResponse
    {
        public long Id { get; set; }
        public string FullName { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public string? PhoneNumber { get; set; }
        public DateTime DateOfBirth { get; set; }
        public string? Address { get; set; }
        public string? Gender { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsActive { get; set; }
        public bool EmailConfirmed { get; set; }
        public bool LockoutEnabled { get; set; }
        public DateTimeOffset? LockoutEnd { get; set; }
        public string Role { get; set; }
        public DateTime? EnrollmentDate { get; set; }
        public long? CurriculumId { get; set; }
        public string? CurriculumName { get; set; }

        public UserResponse(User user, string role = "")
        {
            Id = user.Id;
            FullName = user.FullName ?? "";
            UserName = user.UserName ?? "";
            Email = user.Email ?? "";
            PhoneNumber = user.PhoneNumber;
            DateOfBirth = user.DateOfBirth;
            Address = user.Address;
            Gender = user.Gender;
            CreatedAt = user.CreatedAt;
            UpdatedAt = user.UpdatedAt;
            IsActive = user.IsActive;
            EmailConfirmed = user.EmailConfirmed;
            LockoutEnabled = user.LockoutEnabled;
            LockoutEnd = user.LockoutEnd;
            Role = role;

            if (user is Student student)
            {
                EnrollmentDate = student.EnrollmentDate;
            }
        }
    }

    public class UserInfoResponse
    {
        public string Id { get; set; }
        public string FullName { get; set; }
        public string PhoneNumber { get; set; }
        public string Email { get; set; }
        public string AvatarUrl { get; set; }
    }

    public class UpdateUserResponse
    {
        public string Message { get; set; }
    }

    public class ErrorResponse
    {
        public IEnumerable<string> Errors { get; set; }
    }
}
