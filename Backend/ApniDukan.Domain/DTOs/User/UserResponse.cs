namespace ApniDukan.Domain.DTOs.User
{
    public class UserResponse
    {
        public int Id { get; set; }
        public string Role { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string? AlternativeNumber { get; set; }
        public string? RoomMatesNumber { get; set; }
        public string? RoomMatesAlternativeNumber { get; set; }
        public string? RoomOwnerNumber { get; set; }
        public string? PermanentAddress { get; set; }
        public string CurrentAddress { get; set; } = string.Empty;
        public string? ProfileImage { get; set; }
        public string Document { get; set; } = string.Empty;
        public string? DocumentImage { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
