using System.Net;
using ApniDukan.Application.IServices;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.ServiceResponse;
using ApniDukan.Domain.DTOs.Common;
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

        public async Task<ServiceResponse<PagedResponse<UserResponse>>> GetAllUsers(UserFilterRequest? filter = null, CancellationToken cancellationToken = default)
        {
            if (filter?.Month is < 1 or > 12)
            {
                return ServiceResponse<PagedResponse<UserResponse>>.FailureResponse(
                    "Month must be between 1 and 12.",
                    (int)HttpStatusCode.BadRequest);
            }

            var pageNumber = filter?.PageNumber > 0 ? filter.PageNumber : 1;
            var pageSize = filter?.PageSize >= 20 ? Math.Min(filter.PageSize, 100) : 20;

            var users = await userRepo.GetAllAsync(cancellationToken);

            var query = users.Where(u => !u.IsDeleted && u.Role != UserRole.Admin);

            if (filter != null)
            {
                if (filter.Role.HasValue)
                {
                    query = query.Where(u => u.Role == filter.Role.Value);
                }

                if (filter.Month.HasValue)
                {
                    query = query.Where(u => u.CreatedAt.Month == filter.Month.Value);
                }

                if (filter.Year.HasValue)
                {
                    query = query.Where(u => u.CreatedAt.Year == filter.Year.Value);
                }

                if (!string.IsNullOrWhiteSpace(filter.Name))
                {
                    var searchTerm = filter.Name.Trim();
                    query = query.Where(u => u.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
                }
            }

            var orderedQuery = query.OrderByDescending(u => u.CreatedAt).ToList();
            var totalCount = orderedQuery.Count;
            var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

            var items = orderedQuery
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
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

            var startItem = items.Count == 0 ? 0 : ((pageNumber - 1) * pageSize) + 1;
            var endItem = items.Count == 0 ? 0 : startItem + items.Count - 1;

            var pagedResponse = new PagedResponse<UserResponse>
            {
                Items = items,
                CurrentPage = pageNumber,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                StartItem = startItem,
                EndItem = endItem
            };

            return ServiceResponse<PagedResponse<UserResponse>>.SuccessResponse(
                pagedResponse,
                "Users retrieved successfully.",
                (int)HttpStatusCode.OK);
        }

        public async Task<ServiceResponse<string>> SoftDeleteUser(int id, bool isDeleted, CancellationToken cancellationToken = default)
        {
            var users = await userRepo.GetAllAsync(cancellationToken);
            var user = users.FirstOrDefault(u => u.Id == id);
            if (user == null)
            {
                return ServiceResponse<string>.FailureResponse("User not found.", (int)HttpStatusCode.NotFound);
            }

            if (user.Role == UserRole.Admin)
            {
                return ServiceResponse<string>.FailureResponse("Cannot delete Admin user.", (int)HttpStatusCode.Forbidden);
            }

            user.IsDeleted = isDeleted;
            user.DeletedAt = isDeleted ? DateTime.UtcNow : null;
            user.UpdatedAt = DateTime.UtcNow;

            await userRepo.Update(user, cancellationToken);

            var message = isDeleted ? "User soft deleted successfully." : "User restored successfully.";
            return ServiceResponse<string>.SuccessResponse("1", message, (int)HttpStatusCode.OK);
        }

        public async Task<ServiceResponse<string>> UpdateUserStatus(int id, bool isActive, CancellationToken cancellationToken = default)
        {
            var user = await userRepo.GetByIdAsync(id, cancellationToken);

            if (user == null)
            {
                return ServiceResponse<string>.FailureResponse("User not found.",(int)HttpStatusCode.NotFound);
            }

            if (user.Role == UserRole.Admin)
            {
                return ServiceResponse<string>.FailureResponse("Cannot delete Admin user.", (int)HttpStatusCode.Forbidden);
            }

            user.IsActive = isActive;
            user.UpdatedAt = DateTime.UtcNow;

            await userRepo.Update(user, cancellationToken);

            var message = isActive ? "User activated successfully." : "User deactivated successfully.";
            return ServiceResponse<string>.SuccessResponse("1", message, (int)HttpStatusCode.OK);
        }
    }
}
