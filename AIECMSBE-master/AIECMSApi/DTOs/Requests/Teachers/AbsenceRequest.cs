using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Teachers
{

    public class AbsenceRequest
    {
        [Required]
        public DateTime RequestDate { get; set; }
        [Required]
        public long ScheduleId { get; set; }
        [Required]
        [StringLength(500)]
        public string Reason { get; set; }
        public string Status { get; set; }
        [Required]
        public long ReviewedByAcademicManagerId { get; set; } 
    }
}