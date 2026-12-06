using ApniDukan.Application.ServiceResponse;
using ApniDukan.Domain.DTOs.Common;
using ApniDukan.Domain.DTOs.User;

namespace ApniDukan.Application.IServices
{
    public interface IUserService
    {
        Task<ServiceResponse<PagedResponse<UserResponse>>> GetAllUsers(UserFilterRequest? filter = null, CancellationToken cancellationToken = default);
    }
}
