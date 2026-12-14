using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Common;
using ApniDukan.Domain.DTOs.User;

namespace ApniDukan.Application.IServices
{
    public interface IUserService
    {
        Task<HttpResponse<PagedResponse<UserResponse>>> GetAllUsers(UserFilterRequest? filter = null, CancellationToken cancellationToken = default);
        Task<HttpResponse<string>> UpdateUserStatus(int id, bool isActive, CancellationToken cancellationToken = default);
        Task<HttpResponse<string>> SoftDeleteUser(int id, bool isDeleted, CancellationToken cancellationToken = default);
    }
}
