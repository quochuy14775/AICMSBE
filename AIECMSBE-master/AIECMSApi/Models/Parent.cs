using System.Collections.Generic;

namespace AIECMSApi.Models
{
    public class Parent : User
    {
        public virtual ICollection<Student> Students { get; private set; } = new List<Student>();
    }
} 