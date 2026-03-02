using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class EnrollmentRequest
    {
        public EnrollmentRequest(List<long> studentIds)
        {
            StudentIds = studentIds;
        }

        [Required]
        public List<long> StudentIds { get; set; } 
        public DateTime? EnrollmentDate { get; set; }
        
    }
}
