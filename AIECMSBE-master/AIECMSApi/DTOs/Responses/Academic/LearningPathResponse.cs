using AIECMSApi.Models;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class LearningPathResponse
    {
        public long Id { get; set; }
        public long CurriculumId { get; set; }
        public string CurriculumName { get; set; } = string.Empty;
        public string CurriculumCode { get; set; } = string.Empty;
        public long SubjectId { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public string SubjectCode { get; set; } = string.Empty;
        public int Level { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        
        public LearningPathResponse(LearningPath learningPath)
        {
            Id = learningPath.Id;
            CurriculumId = learningPath.CurriculumId;
            CurriculumName = learningPath.Curriculum?.Name ?? string.Empty;
            CurriculumCode = learningPath.Curriculum?.Code ?? string.Empty;
            SubjectId = learningPath.SubjectId;
            SubjectName = learningPath.Subject?.Name ?? string.Empty;
            SubjectCode = learningPath.Subject?.Code ?? string.Empty;
            Level = learningPath.Level;
            CreatedAt = learningPath.CreatedAt;
            UpdatedAt = learningPath.UpdatedAt;
        }
    }
}
