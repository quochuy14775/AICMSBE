using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Users
{
    public class UserRequest
    {
        [Required]
        [StringLength(100)]
        public required string FullName { get; set; }

        [Required]
        [EmailAddress]
        public required string Email { get; set; }

        [Required]
        [StringLength(20)]
        public required string UserName { get; set; }

        [Phone]
        public string? PhoneNumber { get; set; }

        public DateTime DateOfBirth { get; set; }

        [StringLength(200)]
        public string? Address { get; set; }

        [StringLength(10)]
        public string? Gender { get; set; }

        [Required]
        public long RoleId { get; set; }

        // Optional password - if not provided, a temporary password will be generated
        [StringLength(100, MinimumLength = 6)]
        public string? Password { get; set; }

        // For Student specific properties
        public DateTime? EnrollmentDate { get; set; }

        // For Student specific properties
        public long? curriculumId { get; set; }
    }
} 