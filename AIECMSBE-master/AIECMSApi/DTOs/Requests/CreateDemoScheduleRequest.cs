using System.ComponentModel.DataAnnotations;
using AIECMSApi.Models.Enums;

namespace AIECMSApi.DTOs.Requests
{
    /// <summary>
    /// Request model for creating a single demo schedule without validation rules
    /// </summary>
    public class CreateDemoScheduleRequest
    {
        [Required]
        public long CourseId { get; set; }

        [Required]
        public long TeacherId { get; set; }

        public long? SubTeacherId { get; set; }

        [Required]
        public DateTime ClassDate { get; set; }

        [Required]
        public TimeSpan StartTime { get; set; }

        [Required]
        public TimeSpan EndTime { get; set; }

        [Required]
        public long RoomId { get; set; }
    }
}
