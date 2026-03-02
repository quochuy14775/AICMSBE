using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AIECMSApi.Models.Enums;

namespace AIECMSApi.Models
{
    public class Schedule
    {
        [Key]
        public long Id { get; set; }
        public long CourseId { get; set; } // Foreign key to Course
        [ForeignKey("CourseId")]
        public Course? Course { get; set; }
        public long TeacherId { get; set; } // Foreign key to Teacher
        [ForeignKey("TeacherId")]
        public Teacher? Teacher { get; set; }
        public long? SubTeacherId { get; set; } // Foreign key to SubTeacher
        [ForeignKey("SubTeacherId")]
        public Teacher? SubTeacher { get; set; }
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public ScheduleStatus Status { get; set; }
        public long RoomId { get; set; } // Foreign key to Room
        [ForeignKey("RoomId")]
        public Room? Room { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public bool IsDeleted { get; set; } = false;
        public bool IsActive { get; set; } = true;

        // Navigation properties
        public ICollection<TeacherAttendance> TeacherAttendances { get; set; } = new List<TeacherAttendance>();
        public ICollection<StudentAttendance> StudentAttendances { get; set; } = new List<StudentAttendance>();
    }
} 