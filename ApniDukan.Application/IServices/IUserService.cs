using ApniDukan.Application.ServiceResponse;
using ApniDukan.Domain.DTOs.Common;
using ApniDukan.Domain.DTOs.User;

namespace ApniDukan.Application.IServices
{
    public interface IUserService
    {
        Task<ServiceResponse<PagedResponse<UserResponse>>> GetAllUsers(UserFilterRequest? filter = null, CancellationToken cancellationToken = default);
        Task<ServiceResponse<string>> UpdateUserStatus(int id, bool isActive, CancellationToken cancellationToken = default);
        Task<ServiceResponse<string>> SoftDeleteUser(int id, bool isDeleted, CancellationToken cancellationToken = default);
    }
}
