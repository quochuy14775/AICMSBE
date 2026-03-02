using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class LessonRequest
    {
        [Required]
        [StringLength(200)]
        public required string Title { get; set; }

        [StringLength(2000)]
        public string? Content { get; set; }
    }
}
