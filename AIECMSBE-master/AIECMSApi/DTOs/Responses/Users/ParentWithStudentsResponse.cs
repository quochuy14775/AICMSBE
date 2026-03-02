using System.Collections.Generic;

namespace AIECMSApi.DTOs.Responses.Users
{
    public class ParentWithStudentsResponse
    {
        public long ParentId { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public List<StudentInfo> Students { get; set; }

        public class StudentInfo
        {
            public long Id { get; set; }
            public string FullName { get; set; }
            public string Username { get; set; }
            public string Phone { get; set; }
            public string Email { get; set; }
        }
    }
} 