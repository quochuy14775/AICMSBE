using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class SubjectRequest
    {
        [Required]
        [StringLength(100)]
        public required string Name { get; set; }

        [StringLength(500)]
        public required string Description { get; set; }

        [Required]
        [StringLength(50)]
        public string Code { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? LearningOutcomes { get; set; }

        public List<MarkTypeData>? MarkTypes { get; set; } = new List<MarkTypeData>();
    }

    public class MarkTypeData
    {
        public long? Id { get; set; }

        [Required]
        [StringLength(100)]
        public required string Name { get; set; }

        [StringLength(500)]
        public string? Description { get; set; }

        [Required]
        [Range(0, 100, ErrorMessage = "Pass percentage must be between 0 and 100")]
        public double PassPercentage { get; set; }

        public bool IsActive { get; set; } = true;

        public List<MarkColumnData>? MarkColumns { get; set; } = new List<MarkColumnData>();
    }

    public class MarkColumnData
    {
        public long? Id { get; set; }
        
        [Required]
        [StringLength(100)]
        public required string Name { get; set; }

        [Required]
        [Range(0.01, 100, ErrorMessage = "Weight must be between 0.01 and 100")]
        public double Weight { get; set; }

        [Required]
        [Range(0.01, double.MaxValue, ErrorMessage = "Max score must be greater than 0")]
        public double MaxScore { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "Display order must be a positive number")]
        public int DisplayOrder { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
