using System.Net;
using ApniDukan.Application.IServices;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.ServiceResponse;
using ApniDukan.Domain.DTOs.User;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;

namespace ApniDukan.Application.Services
{
    public class UserService : IUserService
    {
        private readonly IGenericRepo<User> userRepo;

        public UserService(IGenericRepo<User> userRepo)
        {
            this.userRepo = userRepo;
        }

        public async Task<ServiceResponse<List<UserResponse>>> GetAllUsers(CancellationToken cancellationToken = default)
        {
            var users = await userRepo.GetAllAsync(cancellationToken);

            var filteredUsers = users
                .Where(u => !u.IsDeleted && u.Role != UserRole.Admin)
                .Select(u => new UserResponse
                {
                    Id = u.Id,
                    Role = u.Role.ToString(),
                    Name = u.Name,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    AlternativeNumber = u.AlternativeNumber,
                    RoomMatesNumber = u.RoomMatesNumber,
                    RoomMatesAlternativeNumber = u.RoomMatesAlternativeNumber,
                    RoomOwnerNumber = u.RoomOwnerNumber,
                    PermanentAddress = u.PermanentAddress,
                    CurrentAddress = u.CurrentAddress,
                    ProfileImage = u.ProfileImage,
                    Document = u.Document.ToString(),
                    DocumentImage = u.DocumentImage,
                    IsActive = u.IsActive,
                    CreatedAt = u.CreatedAt
                })
                .ToList();

            return ServiceResponse<List<UserResponse>>.SuccessResponse(
                filteredUsers,
                "Users retrieved successfully.",
                (int)HttpStatusCode.OK);
        }
    }
}
