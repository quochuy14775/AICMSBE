using AIECMSApi.Models;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class LessonResponse
    {
        public long Id { get; set; }
        public string Title { get; set; } = "";
        public string? Content { get; set; } = "";
        public long SubjectId { get; set; }
        public string? SubjectName { get; set; } = "";
        public string? SubjectCode { get; set; } = "";
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public LessonResponse(Lesson lesson)
        {
            Id = lesson.Id;
            Title = lesson.Title;
            Content = lesson.Content;
            SubjectId = lesson.SubjectId;
            SubjectName = lesson.Subject?.Name;
            SubjectCode = lesson.Subject?.Code;
            IsActive = lesson.IsActive;
            IsDeleted = lesson.IsDeleted;
            CreatedAt = lesson.CreatedAt;
            UpdatedAt = lesson.UpdatedAt;
        }
    }

    public class LessonDetailResponse
    {
        public long Id { get; set; }
        public string Title { get; set; } = "";
        public string? Content { get; set; } = "";
        public long SubjectId { get; set; }
        public SubjectDto? Subject { get; set; }
        public List<LessonScheduleDto> LessonSchedules { get; set; } = new List<LessonScheduleDto>();
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public LessonDetailResponse(Lesson lesson)
        {
            Id = lesson.Id;
            Title = lesson.Title;
            Content = lesson.Content;
            SubjectId = lesson.SubjectId;
            Subject = lesson.Subject != null ? new SubjectDto(lesson.Subject) : null;
            LessonSchedules = lesson.LessonSchedules?
                .Select(ls => new LessonScheduleDto(ls))
                .ToList() ?? new List<LessonScheduleDto>();
            IsActive = lesson.IsActive;
            IsDeleted = lesson.IsDeleted;
            CreatedAt = lesson.CreatedAt;
            UpdatedAt = lesson.UpdatedAt;
        }
    }

    public class LessonScheduleDto
    {
        public long Id { get; set; }
        public long ScheduleId { get; set; }
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string? CourseName { get; set; }

        public LessonScheduleDto(LessonSchedule lessonSchedule)
        {
            Id = lessonSchedule.Id;
            ScheduleId = lessonSchedule.ScheduleId;
            ClassDate = lessonSchedule.Schedule?.ClassDate ?? DateTime.MinValue;
            StartTime = lessonSchedule.Schedule?.StartTime ?? TimeSpan.Zero;
            EndTime = lessonSchedule.Schedule?.EndTime ?? TimeSpan.Zero;
            CourseName = lessonSchedule.Schedule?.Course?.Name;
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
}
