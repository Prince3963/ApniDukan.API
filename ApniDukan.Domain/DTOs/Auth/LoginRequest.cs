namespace ApniDukan.Domain.DTOs.Auth
{
    /// <summary>
    /// Single login request used by both User and ShopOwner roles.
    /// </summary>
    public class LoginRequest
    {
        public string Email { get; set; }
        public string Password { get; set; }
    }
}
