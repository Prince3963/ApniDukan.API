using System;

namespace ApniDukan.Domain.DTOs.Auth
{
    public class AdminRegisterResponse
    {
        public int UserId { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Role { get; set; }
        public string Token { get; set; }
        public DateTime ExpiresAt { get; set; }
    }
}
