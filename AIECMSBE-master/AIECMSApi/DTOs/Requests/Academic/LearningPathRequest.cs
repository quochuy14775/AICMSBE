using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class LearningPathRequest
    {
        [Required]
        public long SubjectId { get; set; }
        
        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Level must be greater than 0")]
        public int Level { get; set; }
    }
}
