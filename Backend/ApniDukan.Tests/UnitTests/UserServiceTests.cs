using System.Linq.Expressions;
using System.Net;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.Services;
using ApniDukan.Domain.DTOs.User;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace ApniDukan.Tests.UnitTests;

public class UserServiceTests
{
    private static UserService CreateService(List<User> users, bool throwOnGetAll = false)
    {
        var repo = new InMemoryUserRepo(users, throwOnGetAll);
        return new UserService(repo, NullLogger<UserService>.Instance);
    }

    private static List<User> CreateSampleUsers() =>
    [
        new User
        {
            Id = 1,
            Name = "Admin User",
            Email = "admin@test.com",
            PasswordHash = "hash",
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat",
            Role = UserRole.Admin,
            Document = DocumentsType.Aadharcard,
            IsActive = true,
            IsDeleted = false,
            CreatedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc)
        },
        new User
        {
            Id = 2,
            Name = "Alice Customer",
            Email = "alice@test.com",
            PasswordHash = "hash",
            PhoneNumber = "9876543211",
            CurrentAddress = "Surat",
            Role = UserRole.Customer,
            Document = DocumentsType.Aadharcard,
            IsActive = true,
            IsDeleted = false,
            CreatedAt = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc)
        },
        new User
        {
            Id = 3,
            Name = "Bob ShopOwner",
            Email = "bob@test.com",
            PasswordHash = "hash",
            PhoneNumber = "9876543212",
            CurrentAddress = "Surat",
            Role = UserRole.ShopOwner,
            Document = DocumentsType.Pancard,
            IsActive = true,
            IsDeleted = false,
            CreatedAt = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc)
        },
        new User
        {
            Id = 4,
            Name = "Deleted User",
            Email = "deleted@test.com",
            PasswordHash = "hash",
            PhoneNumber = "9876543213",
            CurrentAddress = "Surat",
            Role = UserRole.Customer,
            Document = DocumentsType.Aadharcard,
            IsActive = false,
            IsDeleted = true,
            CreatedAt = new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc)
        }
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task GetAllUsers_WithInvalidMonth_ReturnsBadRequest(int invalidMonth)
    {
        // Arrange
        var service = CreateService(CreateSampleUsers());

        // Act
        var result = await service.GetAllUsers(new UserFilterRequest { Month = invalidMonth });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.BadRequest, result.StatusCode);
    }

    [Fact]
    public async Task GetAllUsers_ExcludesAdminAndDeletedUsers()
    {
        // Arrange
        var service = CreateService(CreateSampleUsers());

        // Act
        var result = await service.GetAllUsers();

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.NotNull(result.Data);
        Assert.Equal(2, result.Data!.TotalCount);
        Assert.DoesNotContain(result.Data.Items, u => u.Role == nameof(UserRole.Admin));
        Assert.DoesNotContain(result.Data.Items, u => u.Name == "Deleted User");
    }

    [Fact]
    public async Task GetAllUsers_WithRoleMonthYearAndNameFilters_ReturnsMatchingUsers()
    {
        // Arrange
        var service = CreateService(CreateSampleUsers());
        var filter = new UserFilterRequest
        {
            Role = UserRole.ShopOwner,
            Month = 6,
            Year = 2026,
            Name = "bob"
        };

        // Act
        var result = await service.GetAllUsers(filter);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Single(result.Data!.Items);
        Assert.Equal("Bob ShopOwner", result.Data.Items[0].Name);
    }

    [Fact]
    public async Task GetAllUsers_WithPagination_ClampsMinimumPageSizeTo20()
    {
        // Arrange
        var users = Enumerable.Range(1, 25).Select(i => new User
        {
            Id = i,
            Name = $"User {i:D2}",
            Email = $"user{i}@test.com",
            PasswordHash = "hash",
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat",
            Role = UserRole.Customer,
            Document = DocumentsType.Aadharcard,
            CreatedAt = DateTime.UtcNow.AddMinutes(-i)
        }).ToList();
        var service = CreateService(users);

        // Act
        var result = await service.GetAllUsers(new UserFilterRequest { PageNumber = 2, PageSize = 5 });

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal(20, result.Data!.PageSize);
        Assert.Equal(25, result.Data.TotalCount);
        Assert.Equal(2, result.Data.TotalPages);
        Assert.Equal(5, result.Data.Items.Count);
        Assert.Equal(21, result.Data.StartItem);
        Assert.Equal(25, result.Data.EndItem);
    }

    [Fact]
    public async Task GetAllUsers_WhenRepositoryThrows_ReturnsInternalServerError()
    {
        // Arrange
        var service = CreateService(CreateSampleUsers(), throwOnGetAll: true);

        // Act
        var result = await service.GetAllUsers();

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.InternalServerError, result.StatusCode);
    }

    [Fact]
    public async Task UpdateUserStatus_WithNonExistentUser_ReturnsNotFound()
    {
        // Arrange
        var service = CreateService(CreateSampleUsers());

        // Act
        var result = await service.UpdateUserStatus(999, false);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.NotFound, result.StatusCode);
    }

    [Fact]
    public async Task UpdateUserStatus_ForAdminUser_ReturnsForbidden()
    {
        // Arrange
        var service = CreateService(CreateSampleUsers());

        // Act
        var result = await service.UpdateUserStatus(1, false);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task UpdateUserStatus_WithValidUser_UpdatesIsActive()
    {
        // Arrange
        var users = CreateSampleUsers();
        var service = CreateService(users);

        // Act
        var result = await service.UpdateUserStatus(2, false);

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.False(users.First(u => u.Id == 2).IsActive);
        Assert.NotNull(users.First(u => u.Id == 2).UpdatedAt);
    }

    [Fact]
    public async Task SoftDeleteUser_WithNonExistentUser_ReturnsNotFound()
    {
        // Arrange
        var service = CreateService(CreateSampleUsers());

        // Act
        var result = await service.SoftDeleteUser(999, true);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.NotFound, result.StatusCode);
    }

    [Fact]
    public async Task SoftDeleteUser_ForAdminUser_ReturnsForbidden()
    {
        // Arrange
        var service = CreateService(CreateSampleUsers());

        // Act
        var result = await service.SoftDeleteUser(1, true);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task SoftDeleteUser_WithValidUser_SoftDeletesAndRestores()
    {
        // Arrange
        var users = CreateSampleUsers();
        var service = CreateService(users);

        // Act - soft delete
        var deleteResult = await service.SoftDeleteUser(2, true);

        // Assert - soft deleted
        Assert.True(deleteResult.Success);
        Assert.True(users.First(u => u.Id == 2).IsDeleted);
        Assert.NotNull(users.First(u => u.Id == 2).DeletedAt);

        // Act - restore
        var restoreResult = await service.SoftDeleteUser(2, false);

        // Assert - restored
        Assert.True(restoreResult.Success);
        Assert.False(users.First(u => u.Id == 2).IsDeleted);
        Assert.Null(users.First(u => u.Id == 2).DeletedAt);
    }

    private sealed class InMemoryUserRepo : IGenericRepo<User>
    {
        private readonly List<User> _users;
        private readonly bool _throwOnGetAll;

        public InMemoryUserRepo(List<User> users, bool throwOnGetAll = false)
        {
            _users = users;
            _throwOnGetAll = throwOnGetAll;
        }

        public Task<User?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var user = _users.FirstOrDefault(u => u.Id == id);
            return Task.FromResult(user == null || user.IsDeleted ? null : user);
        }

        public Task<User?> GetAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
        {
            var user = _users.AsQueryable().FirstOrDefault(predicate);
            return Task.FromResult(user == null || user.IsDeleted ? null : user);
        }

        public Task<IReadOnlyList<User>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            if (_throwOnGetAll)
            {
                throw new InvalidOperationException("Simulated DB failure");
            }
            return Task.FromResult<IReadOnlyList<User>>(_users.ToList());
        }

        public Task<IReadOnlyList<User>> GetAllByConditionAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<User>>(_users.AsQueryable().Where(predicate).ToList());

        public Task<User> AddAsync(User entity, CancellationToken cancellationToken = default)
        {
            _users.Add(entity);
            return Task.FromResult(entity);
        }

        public Task<User> Update(User entity, CancellationToken cancellationToken = default)
            => Task.FromResult(entity);

        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<bool> AnyAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_users.AsQueryable().Any(predicate));
    }
}
