using AIECMSApi.Models;
using AIECMSApi.Models.Enums;
using AIECMSApi.DTOs.Responses.Academic;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class CourseResponse
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public CourseStatus Status { get; set; }
        public string StatusName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsDeleted { get; set; } 
        public bool IsActive { get; set; } 
        public string SubjectName { get; set; }
        public string?  MainTeacherName { get; set; }
        public long MainTeacherId { get; set; }
        
        public CourseResponse(Course course)
        {
            MainTeacherId = course.MainTeacherId;
            Description = course.Description;
            Id = course.Id;
            Name = course.Name;
            StartDate = course.StartDate;
            EndDate = course.EndDate;
            Status = course.Status;
            StatusName = nameof(course.Status);
            CreatedAt = course.CreatedAt;
            UpdatedAt = course.UpdatedAt;
            IsDeleted = course.IsDeleted;
            IsActive = course.IsActive;
            SubjectName = course.Subject != null ? course.Subject.Name : null;
            MainTeacherName = course.MainTeacher != null ? course.MainTeacher.FullName : null;
        }

    }
    
    public class CourseDetailResponse
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public long SubjectId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public CourseStatus Status { get; set; }
        public string StatusName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsDeleted { get; set; } = false;
        public bool IsActive { get; set; } = true;
        public string SubjectName { get; set; }
        public long MainTeacherId { get; set; }
        public string? MainTeacherName { get; set; }
        public CourseDetailResponse(Course course, List<Enrollment> enrollments)
        {
            Id = course.Id;
            Name = course.Name;
            Description = course.Description;
            SubjectId = course.SubjectId;
            StartDate = course.StartDate;
            EndDate = course.EndDate;
            Status = course.Status;
            StatusName = nameof(course.Status);
            CreatedAt = course.CreatedAt;
            UpdatedAt = course.UpdatedAt;
            IsDeleted = course.IsDeleted;
            IsActive = course.IsActive;
            SubjectName = course.Subject.Name;
            MainTeacherId = course.MainTeacherId;
            MainTeacherName = course.MainTeacher?.FullName;
        }
    }
}