using AIECMSApi.Models;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class CurriculumResponse
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public string Code { get; set; }
        public string Description { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsActive { get; set; }

        public CurriculumResponse(Curriculum curriculum)
        {
            Id = curriculum.Id;
            Name = curriculum.Name;
            Code = curriculum.Code;
            Description = curriculum.Description;
            CreatedAt = curriculum.CreatedAt;
            UpdatedAt = curriculum.UpdatedAt;
            IsDeleted = curriculum.IsDeleted;
            IsActive = curriculum.IsActive;
        }
    }

    public class CurriculumDetailResponse
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public string Code { get; set; }
        public string Description { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsActive { get; set; }

        // Danh sách môn học (Subject) lấy từ LearningPaths
        public ICollection<SubjectDto>? Subjects { get; set; }

        public CurriculumDetailResponse(Curriculum curriculum)
        {
            Id = curriculum.Id;
            Name = curriculum.Name;
            Code = curriculum.Code;
            Description = curriculum.Description;
            CreatedAt = curriculum.CreatedAt;
            UpdatedAt = curriculum.UpdatedAt;
            IsDeleted = curriculum.IsDeleted;
            IsActive = curriculum.IsActive;
            Subjects = curriculum.LearningPaths?
                .Where(lp => lp.Subject != null && !lp.Subject.IsDeleted && lp.Subject.IsActive)
                .Select(lp => new SubjectDto(lp.Subject))
                .DistinctBy(s => s.Id)
                .ToList();
        }
    }

}

public class SubjectDto
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public SubjectDto(Subject subject)
    {
        Id = subject.Id;
        Code = subject.Code;
        Name = subject.Name;
    }
}
