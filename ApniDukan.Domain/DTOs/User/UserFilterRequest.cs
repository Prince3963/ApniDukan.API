using ApniDukan.Domain.ENUMs;

namespace ApniDukan.Domain.DTOs.User
{
    public class UserFilterRequest
    {
        public UserRole? Role { get; set; }
        public int? Month { get; set; }
        public int? Year { get; set; }
        public string? Name { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
