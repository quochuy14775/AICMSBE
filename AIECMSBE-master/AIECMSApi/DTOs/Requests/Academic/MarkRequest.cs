using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class MarkRequest
    {
        [Required]
        public long StudentId { get; set; }

        [Required]
        public long CourseId { get; set; }

        [Required]
        public long MarkColumnId { get; set; }

        [Range(0, 10, ErrorMessage = "Score must be between 0 and 10")]
        public double? Score { get; set; }
    }

    public class ToggleMarkActiveRequest
    {
        [Required]
        public long CourseId { get; set; }

        [Required]
        public bool IsActive { get; set; }
    }

    public class MultipleMarksRequest
    {
        [Required]
        public long CourseId { get; set; }

        [Required]
        public List<StudentMarksRequest> Students { get; set; } = new();
    }

    public class StudentMarksRequest
    {
        [Required]
        public long StudentId { get; set; }

        [Required]
        public List<MarkScoreRequest> Marks { get; set; } = new();
    }

    public class MarkScoreRequest
    {
        [Required]
        public long MarkColumnId { get; set; }

        [Range(0, 10, ErrorMessage = "Score must be between 0 and 10")]
        public double? Score { get; set; }
    }
}
