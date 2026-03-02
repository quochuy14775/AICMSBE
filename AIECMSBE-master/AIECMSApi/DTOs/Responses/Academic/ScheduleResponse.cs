using AIECMSApi.Models;
using AIECMSApi.Models.Enums;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class ScheduleResponse
    {
        public long Id { get; set; }
        public long CourseId { get; set; }
        public string CourseName { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; }
        public long? SubTeacherId { get; set; }
        public string SubTeacherName { get; set; }
        public string? RoomName { get; set; }
        public long RoomId { get; set; }
        public string ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public ScheduleStatus Status { get; set; }
        public string StatusName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsActive { get; set; }

        public ScheduleResponse(Schedule schedule)
        {
            RoomId = schedule.RoomId;
            RoomName = schedule.Room?.Name ?? string.Empty;
            CourseName = schedule.Course?.Name ?? string.Empty;
            TeacherName = schedule.Teacher?.FullName ?? string.Empty;
            SubTeacherName = schedule.SubTeacher?.FullName ?? string.Empty;
            Id = schedule.Id;
            SubTeacherId = schedule.SubTeacherId;
            CourseId = schedule.CourseId;
            TeacherId = schedule.TeacherId;
            ClassDate = schedule.ClassDate.ToString("yyyy-MM-dd");
            StartTime = schedule.StartTime;
            EndTime = schedule.EndTime;
            Status = schedule.Status;
            StatusName = nameof(schedule.Status);
            CreatedAt = schedule.CreatedAt;
            UpdatedAt = schedule.UpdatedAt;
            IsDeleted = schedule.IsDeleted;
            IsActive = schedule.IsActive;
        }

    }

    public class ScheduleDetailResponse
    {
        public long Id { get; set; }
        public long CourseId { get; set; }
        public string CourseName { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; }
        public long? SubTeacherId { get; set; }
        public string SubTeacherName { get; set; }
        public List<DateTime> ClassDates { get; set; }
        public DateTime ClassDate { get; set; }
        public long RoomId { get; set; }
        public string RoomName { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public ScheduleStatus Status { get; set; }
        public string StatusName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsActive { get; set; }

        public ScheduleDetailResponse(Schedule schedule, List<DateTime> classDates)
        {
            CourseName = schedule.Course?.Name ?? string.Empty;
            TeacherName = schedule.Teacher?.FullName ?? string.Empty;
            SubTeacherName = schedule.SubTeacher?.FullName ?? string.Empty;
            Id = schedule.Id;
            SubTeacherId = schedule.SubTeacherId;
            CourseId = schedule.CourseId;
            TeacherId = schedule.TeacherId;
            ClassDates = classDates;
            ClassDate = schedule.ClassDate;
            RoomId = schedule.RoomId;
            RoomName = schedule.Room?.Name ?? string.Empty;
            StartTime = schedule.StartTime;
            EndTime = schedule.EndTime;
            Status = schedule.Status;
            StatusName = nameof(schedule.Status);
            CreatedAt = schedule.CreatedAt;
            UpdatedAt = schedule.UpdatedAt;
            IsDeleted = schedule.IsDeleted;
            IsActive = schedule.IsActive;
        }
        
        
    }
    public class ScheduleTeacherAndStudentResponse
    {
        public long Id { get; set; }
        public long CourseId { get; set; }
        public string CourseName { get; set; } 
        public long TeacherId { get; set; } 
        public string TeacherName { get; set; }
        public long SubTeacherId { get; set; } 
        public string SubTeacherName { get; set; } 
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public long RoomId { get; set; }
        public string RoomName { get; set; }
        public ScheduleStatus Status { get; set; }
        public string StatusName { get; set; }
        public bool IsActive { get; set; }

        public ScheduleTeacherAndStudentResponse(Schedule schedule, List<string>? lessons = null)
        {
            CourseName = schedule.Course?.Name ?? string.Empty;
            TeacherName = schedule.Teacher?.FullName ?? string.Empty;
            SubTeacherName = schedule.SubTeacher?.FullName ?? string.Empty;
            RoomName = schedule.Room?.Name ?? string.Empty;
            Id = schedule.Id;
            SubTeacherId = schedule.TeacherId;
            CourseId = schedule.CourseId;
            TeacherId = schedule.TeacherId;
            ClassDate = schedule.ClassDate;
            StartTime = schedule.StartTime;
            EndTime = schedule.EndTime;
            RoomId = schedule.RoomId;
            Status = schedule.Status;
            StatusName = nameof(schedule.Status);
            IsActive = schedule.IsActive;
        }
    }
}