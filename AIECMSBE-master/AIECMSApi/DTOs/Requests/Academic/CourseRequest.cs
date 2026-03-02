using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Academic
{

    public class CourseRequest
    {
        [Required]
        [StringLength(100)]
        public required string Name { get; set; }

        [StringLength(500)]
        public required string Description { get; set; }
        
        [Required]
        public required long SubjectId { get; set; }
        
        [Required]
        public required DateTime StartDate { get; set; }
        
        [Required]
        public required DateTime EndDate { get; set; }
        
        public bool IsActive { get; set; } = true;
        
        [Required]
        public required long MainTeacherId { get; set; }
    }
}