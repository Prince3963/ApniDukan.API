namespace ApniDukan.Domain.DTOs.Auth
{
    /// <summary>
    /// Unified login response returned for both User and ShopOwner roles.
    /// </summary>
    public class LoginResponse
    {
        public int UserId { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Role { get; set; }
        public string Token { get; set; }
        public DateTime ExpiresAt { get; set; }
    }
}
