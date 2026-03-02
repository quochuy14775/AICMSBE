using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class CurriculumRequest
    {
        [Required]
        [StringLength(100)]
        public required string Name { get; set; }
        [Required]
        [StringLength(50)]
        public required string Code { get; set; }

        [StringLength(500)]
        public required string Description { get; set; }

        public bool IsActive { get; set; } 

    }
} 