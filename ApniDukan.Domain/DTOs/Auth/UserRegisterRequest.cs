namespace ApniDukan.Domain.DTOs.Auth
{
    public class UserRegisterRequest
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
        public string PhoneNumber { get; set; }
        public string? AlternativeNumber { get; set; }
        public string CurrentAddress { get; set; }
        public string? PermanentAddress { get; set; }
    }
}
