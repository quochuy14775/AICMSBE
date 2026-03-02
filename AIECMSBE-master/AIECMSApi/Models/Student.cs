using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class Student : User
    {
        // Student specific properties can be added here, e.g., enrollment date, grade level.
        public DateTime? EnrollmentDate { get; set; }
        [ForeignKey("ParentId")]
        public long? ParentId { get; set; }
        public Parent? Parent { get; set; }

        // Relationship: Student follows a Curriculum
        public long CurriculumId { get; set; }
        [ForeignKey("CurriculumId")]
        public Curriculum Curriculum { get; set; }
    }
} 