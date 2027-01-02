using System.Linq.Expressions;
using System.Net;
using ApniDukan.Application.IRepos;
using ApniDukan.Application.IServices;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.Services;
using ApniDukan.Domain.DTOs.Auth;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;

namespace ApniDukan.Tests.UnitTests;

public class AuthServiceTests
{
    private static AuthService CreateService(
        List<User> users,
        List<Shop>? shops = null,
        FakeEmailService? emailService = null)
    {
        var userRepo = new InMemoryRepo<User>(users);
        var shopRepo = new InMemoryRepo<Shop>(shops ?? new List<Shop>());
        var passwordHasher = new PasswordHasher<User>();

        return new AuthService(
            shopRepo,
            userRepo,
            new InMemoryRepo<RefreshToken>(new List<RefreshToken>()),
            passwordHasher,
            new FakeUnitOfWork(),
            new PassValidator<ShopOwnerRegisterRequest>(),
            new PassValidator<AdminRegisterRequest>(),
            new PassValidator<AdminLoginRequest>(),
            new PassValidator<UserRegisterRequest>(),
            new PassValidator<LoginRequest>(),
            new PassValidator<ForgotPasswordRequest>(),
            new PassValidator<ResetPasswordRequest>(),
            new FakeJwtTokenGenerator(),
            emailService ?? new FakeEmailService(),
            NullLogger<AuthService>.Instance);
    }

    private static User CreateUser(int id, string email, UserRole role, string password = "Password@123", bool isActive = true)
    {
        var hasher = new PasswordHasher<User>();
        var user = new User
        {
            Id = id,
            Name = $"{role} User",
            Email = email,
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat",
            Role = role,
            Document = DocumentsType.Aadharcard,
            IsActive = isActive,
            IsDeleted = false
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        return user;
    }

    [Fact]
    public async Task LoginAdmin_WithNonExistentEmail_ReturnsBadRequest()
    {
        // Arrange
        var service = CreateService(new List<User>());

        // Act
        var result = await service.LoginAdmin(new AdminLoginRequest { Email = "missing@test.com", Password = "Password@123" });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.BadRequest, result.StatusCode);
    }

    [Fact]
    public async Task LoginAdmin_WithNonAdminRole_ReturnsForbidden()
    {
        // Arrange
        var users = new List<User> { CreateUser(1, "cust@test.com", UserRole.Customer) };
        var service = CreateService(users);

        // Act
        var result = await service.LoginAdmin(new AdminLoginRequest { Email = "cust@test.com", Password = "Password@123" });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task LoginAdmin_WithDeactivatedAccount_ReturnsForbidden()
    {
        // Arrange
        var users = new List<User> { CreateUser(1, "admin@test.com", UserRole.Admin, isActive: false) };
        var service = CreateService(users);

        // Act
        var result = await service.LoginAdmin(new AdminLoginRequest { Email = "admin@test.com", Password = "Password@123" });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task LoginAdmin_WithInvalidPassword_ReturnsBadRequest()
    {
        // Arrange
        var users = new List<User> { CreateUser(1, "admin@test.com", UserRole.Admin, "Correct@123") };
        var service = CreateService(users);

        // Act
        var result = await service.LoginAdmin(new AdminLoginRequest { Email = "admin@test.com", Password = "Wrong@123" });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.BadRequest, result.StatusCode);
    }

    [Fact]
    public async Task LoginAdmin_WithValidCredentials_ReturnsOkAndToken()
    {
        // Arrange
        var users = new List<User> { CreateUser(1, "admin@test.com", UserRole.Admin, "Admin@123") };
        var service = CreateService(users);

        // Act
        var result = await service.LoginAdmin(new AdminLoginRequest { Email = "admin@test.com", Password = "Admin@123" });

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.NotNull(result.Data);
        Assert.Equal("fake-jwt-token", result.Data!.Token);
        Assert.Equal("Admin", result.Data.Role);
    }

    [Fact]
    public async Task Login_WithDeactivatedUser_ReturnsForbidden()
    {
        // Arrange
        var users = new List<User> { CreateUser(1, "cust@test.com", UserRole.Customer, isActive: false) };
        var service = CreateService(users);

        // Act
        var result = await service.Login(new LoginRequest { Email = "cust@test.com", Password = "Password@123" });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task Login_WithValidCustomerCredentials_ReturnsOkAndToken()
    {
        // Arrange
        var users = new List<User> { CreateUser(1, "cust@test.com", UserRole.Customer, "Customer@123") };
        var service = CreateService(users);

        // Act
        var result = await service.Login(new LoginRequest { Email = "cust@test.com", Password = "Customer@123" });

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.Equal("Customer", result.Data!.Role);
        Assert.Equal("fake-jwt-token", result.Data.Token);
    }

    [Fact]
    public async Task RegisterUser_WithDuplicateEmail_ReturnsBadRequest()
    {
        // Arrange
        var users = new List<User> { CreateUser(1, "dup@test.com", UserRole.Customer) };
        var service = CreateService(users);

        // Act
        var result = await service.RegisterUser(new UserRegisterRequest
        {
            Name = "New User",
            Email = "dup@test.com",
            Password = "Password@123",
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat"
        });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.BadRequest, result.StatusCode);
    }

    [Fact]
    public async Task RegisterUser_WithValidRequest_HashesPasswordAndCreatesCustomer()
    {
        // Arrange
        var users = new List<User>();
        var service = CreateService(users);

        // Act
        var result = await service.RegisterUser(new UserRegisterRequest
        {
            Name = "New User",
            Email = "new@test.com",
            Password = "Password@123",
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat"
        });

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.Single(users);
        Assert.Equal(UserRole.Customer, users[0].Role);
        Assert.NotEqual("Password@123", users[0].PasswordHash);
    }

    [Fact]
    public async Task ForgotPassword_WithUnknownEmail_ReturnsNotFound()
    {
        // Arrange
        var service = CreateService(new List<User>());

        // Act
        var result = await service.ForgotPassword(new ForgotPasswordRequest { Email = "unknown@test.com" });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.NotFound, result.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_WithDeactivatedUser_ReturnsForbidden()
    {
        // Arrange
        var users = new List<User> { CreateUser(1, "inactive@test.com", UserRole.Customer, isActive: false) };
        var service = CreateService(users);

        // Act
        var result = await service.ForgotPassword(new ForgotPasswordRequest { Email = "inactive@test.com" });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_WithValidUser_SetsTokenAndSendsEmail()
    {
        // Arrange
        var users = new List<User> { CreateUser(1, "active@test.com", UserRole.Customer) };
        var emailService = new FakeEmailService();
        var service = CreateService(users, emailService: emailService);

        // Act
        var result = await service.ForgotPassword(new ForgotPasswordRequest { Email = "active@test.com" });

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(users[0].ForgotPasswordToken));
        Assert.NotNull(users[0].TokenExpirationTime);
        Assert.Equal(1, emailService.SentCount);
    }

    [Fact]
    public async Task ResetPassword_WithExpiredToken_ReturnsBadRequest()
    {
        // Arrange
        var user = CreateUser(1, "reset@test.com", UserRole.Customer);
        user.ForgotPasswordToken = "expired-token";
        user.TokenExpirationTime = DateTime.UtcNow.AddMinutes(-5);
        var service = CreateService(new List<User> { user });

        // Act
        var result = await service.ResetPassword(new ResetPasswordRequest
        {
            Token = "expired-token",
            NewPassword = "NewPassword@123"
        });

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.BadRequest, result.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_WithValidToken_UpdatesPasswordAndClearsToken()
    {
        // Arrange
        var user = CreateUser(1, "reset@test.com", UserRole.Customer, "OldPassword@123");
        var oldHash = user.PasswordHash;
        user.ForgotPasswordToken = "valid-token";
        user.TokenExpirationTime = DateTime.UtcNow.AddMinutes(10);
        var service = CreateService(new List<User> { user });

        // Act
        var result = await service.ResetPassword(new ResetPasswordRequest
        {
            Token = "valid-token",
            NewPassword = "NewPassword@123"
        });

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.Null(user.ForgotPasswordToken);
        Assert.Null(user.TokenExpirationTime);
        Assert.NotEqual(oldHash, user.PasswordHash);
    }

    private sealed class InMemoryRepo<T> : IGenericRepo<T> where T : GenericEntity
    {
        private readonly List<T> _items;

        public InMemoryRepo(List<T> items) => _items = items;

        public Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = _items.FirstOrDefault(e => e.Id == id);
            return Task.FromResult(entity == null || entity.IsDeleted ? null : entity);
        }

        public Task<T?> GetAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
        {
            var entity = _items.AsQueryable().FirstOrDefault(predicate);
            return Task.FromResult(entity == null || entity.IsDeleted ? null : entity);
        }

        public Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<T>>(_items.ToList());

        public Task<IReadOnlyList<T>> GetAllByConditionAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<T>>(_items.AsQueryable().Where(predicate).ToList());

        public Task<T> AddAsync(T entity, CancellationToken cancellationToken = default)
        {
            if (entity.Id == 0)
            {
                entity.Id = _items.Count + 1;
            }
            _items.Add(entity);
            return Task.FromResult(entity);
        }

        public Task<T> Update(T entity, CancellationToken cancellationToken = default)
            => Task.FromResult(entity);

        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.AsQueryable().Any(predicate));
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default)
            => operation(cancellationToken);
    }

    private sealed class FakeJwtTokenGenerator : IJwtTokenGenerator
    {
        public (string Token, DateTime ExpiresAt) GenerateToken(User user)
            => ("fake-jwt-token", DateTime.UtcNow.AddMinutes(15));

        public string GenerateRefreshToken()
            => Guid.NewGuid().ToString("N");

        public string HashToken(string token)
            => token;
    }

    private sealed class FakeEmailService : IEmailService
    {
        public int SentCount { get; private set; }

        public Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
        {
            SentCount++;
            return Task.CompletedTask;
        }

        public string CreateResetPasswordEmailBody(string email, string token)
            => $"Reset token: {token}";
    }

    private sealed class PassValidator<T> : AbstractValidator<T>
    {
        public override Task<ValidationResult> ValidateAsync(ValidationContext<T> context, CancellationToken cancellation = default)
            => Task.FromResult(new ValidationResult());
    }
}
