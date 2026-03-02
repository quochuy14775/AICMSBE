using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Collections.Generic;

namespace AIECMSApi.Models
{
    public class Curriculum
    {
        [Key]
        public long Id { get; set; }
        public required string Code { get; set; }
        public required string Name { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public bool IsDeleted { get; set; } = false;
        public bool IsActive { get; set; } = true;

        // Navigation property for LearningPaths (many-to-many with Subject)
        public ICollection<LearningPath> LearningPaths { get; set; } = new List<LearningPath>();
    }
} 