using AIECMSApi.Models;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class EnrollmentResponse
    {
        public long Id { get; set; }
        public long StudentId { get; set; }
        public string StudentName { get; set; } // Assuming Student has a Name property
        public DateTime EnrollmentDate { get; set; }
        public bool IsActive { get; set; }

        public EnrollmentResponse(Enrollment enrollment)
        {
            Id = enrollment.Id;
            StudentId = enrollment.StudentId;
            EnrollmentDate = enrollment.EnrollmentDate;
            StudentName = enrollment.Student?.FullName ?? "Unknown"; // Assuming Student has a Name property
            IsActive = enrollment.IsActive;
        }
    }
}