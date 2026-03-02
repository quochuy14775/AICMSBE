using AIECMSApi.Models;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class SubjectResponse
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; } = "";

        public string Code { get; set; } = "";
        public string? LearningOutcomes { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsActive { get; set; }

        public SubjectResponse(Subject subject)
        {
            Id = subject.Id;
            Name = subject.Name;
            Description = subject.Description;
            Code = subject.Code ?? "";
            LearningOutcomes = subject.LearningOutcomes;
            CreatedAt = subject.CreatedAt;
            UpdatedAt = subject.UpdatedAt;
            IsDeleted = subject.IsDeleted;
            IsActive = subject.IsActive;
        }
    }

    public class SubjectDetailResponse
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; } = "";
        public string Code { get; set; } = "";
        public string? LearningOutcomes { get; set; }
        public List<SubjectCourseResponse> Courses { get; set; } = new List<SubjectCourseResponse>();
        public List<SubjectMarkTypeResponse> MarkTypes { get; set; } = new List<SubjectMarkTypeResponse>();
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsActive { get; set; }

        public SubjectDetailResponse(Subject subject)
        {
            Id = subject.Id;
            Name = subject.Name;
            Description = subject.Description;
            Code = subject.Code ?? "";
            LearningOutcomes = subject.LearningOutcomes;
            Courses = subject.Courses?
                .Where(c => !c.IsDeleted && c.IsActive)
                .Select(c => new SubjectCourseResponse(c))
                .ToList() ?? new List<SubjectCourseResponse>();
            MarkTypes = new List<SubjectMarkTypeResponse>();
            CreatedAt = subject.CreatedAt;
            UpdatedAt = subject.UpdatedAt;
            IsDeleted = subject.IsDeleted;
            IsActive = subject.IsActive;
        }
    }

    public class SubjectCourseResponse
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; } = "";

        public SubjectCourseResponse (Course course)
        {
            Id = course.Id;
            Name = course.Name;
            Description = course.Description;
        }
    }

    public class SubjectMarkTypeResponse
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public double PassPercentage { get; set; }
        public long SubjectId { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<SubjectMarkColumnResponse> MarkColumns { get; set; } = new List<SubjectMarkColumnResponse>();

        public SubjectMarkTypeResponse(MarkType markType)
        {
            Id = markType.Id;
            Name = markType.Name;
            Description = markType.Description;
            PassPercentage = markType.PassPercentage;
            SubjectId = markType.SubjectId;
            IsActive = markType.IsActive;
            CreatedAt = markType.CreatedAt;
            UpdatedAt = markType.UpdatedAt;
            MarkColumns = markType.MarkColumns?
                .Where(mc => mc.IsActive)
                .OrderBy(mc => mc.DisplayOrder)
                .Select(mc => new SubjectMarkColumnResponse(mc))
                .ToList() ?? new List<SubjectMarkColumnResponse>();
        }
    }

    public class SubjectMarkColumnResponse
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
        public double Weight { get; set; }
        public double MaxScore { get; set; }
        public long MarkTypeId { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public SubjectMarkColumnResponse(MarkColumn markColumn)
        {
            Id = markColumn.Id;
            Name = markColumn.Name;
            Weight = markColumn.Weight;
            MaxScore = markColumn.MaxScore;
            MarkTypeId = markColumn.MarkTypeId;
            DisplayOrder = markColumn.DisplayOrder;
            IsActive = markColumn.IsActive;
            CreatedAt = markColumn.CreatedAt;
            UpdatedAt = markColumn.UpdatedAt;
        }
    }
}
