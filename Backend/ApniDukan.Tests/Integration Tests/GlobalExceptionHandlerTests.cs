using System;
using System.Net;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using ApniDukan.Application.IServices;
using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Auth;
using ApniDukan.Tests.Factories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace ApniDukan.Tests.IntegrationTests;

public class GlobalExceptionHandlerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public GlobalExceptionHandlerTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClientWithThrowingAuthService(Exception exceptionToThrow, string environment)
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IAuthService>();
                services.AddScoped<IAuthService>(_ => new ThrowingAuthService(exceptionToThrow));
            });
        }).CreateClient();
    }

    [Fact]
    public async Task UnhandledException_InDevelopment_Returns500WithHttpResponseAndMessage()
    {
        // Arrange
        using var client = CreateClientWithThrowingAuthService(
            new InvalidOperationException("Simulated database outage"),
            "Development");

        // Act
        var response = await client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = "user@test.com",
            Password = "Password@123"
        });

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<HttpResponse<object>>();
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Equal(500, result.StatusCode);
        Assert.Equal("Simulated database outage", result.Message);
    }

    [Fact]
    public async Task UnhandledException_InProduction_Returns500WithGenericMessage()
    {
        // Arrange
        using var client = CreateClientWithThrowingAuthService(
            new InvalidOperationException("Sensitive internal details"),
            "Production");

        // Act
        var response = await client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = "user@test.com",
            Password = "Password@123"
        });

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<HttpResponse<object>>();
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Equal(500, result.StatusCode);
        Assert.Equal("An unexpected error occurred. Please try again later.", result.Message);
    }

    [Fact]
    public async Task KeyNotFoundException_InProduction_Returns404WithHttpResponse()
    {
        // Arrange
        using var client = CreateClientWithThrowingAuthService(
            new KeyNotFoundException("Missing entity id 42"),
            "Production");

        // Act
        var response = await client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = "user@test.com",
            Password = "Password@123"
        });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<HttpResponse<object>>();
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Equal(404, result.StatusCode);
        Assert.Equal("The requested resource was not found.", result.Message);
    }

    private sealed class ThrowingAuthService : IAuthService
    {
        private readonly Exception _exception;

        public ThrowingAuthService(Exception exception)
        {
            _exception = exception;
        }

        public Task<HttpResponse<AdminRegisterResponse>> RegisterAdmin(AdminRegisterRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<HttpResponse<AdminRegisterResponse>>(_exception);

        public Task<HttpResponse<AdminLoginResponse>> LoginAdmin(AdminLoginRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<HttpResponse<AdminLoginResponse>>(_exception);

        public Task<HttpResponse<ShopOwnerRegisterResponse>> RegisterShopOwners(ShopOwnerRegisterRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<HttpResponse<ShopOwnerRegisterResponse>>(_exception);

        public Task<HttpResponse<UserRegisterResponse>> RegisterUser(UserRegisterRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<HttpResponse<UserRegisterResponse>>(_exception);

        public Task<HttpResponse<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<HttpResponse<LoginResponse>>(_exception);

        public Task<HttpResponse<string>> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<HttpResponse<string>>(_exception);

        public Task<HttpResponse<string>> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<HttpResponse<string>>(_exception);

        public Task<(string RawToken, DateTime ExpiresAt)> IssueRefreshTokenAsync(int userId, CancellationToken cancellationToken = default)
            => Task.FromException<(string RawToken, DateTime ExpiresAt)>(_exception);

        public Task<(HttpResponse<RefreshTokenResponse> Response, string? NewRawRefreshToken, DateTime? NewRefreshExpiresAt)> RefreshTokenAsync(string rawRefreshToken, CancellationToken cancellationToken = default)
            => Task.FromException<(HttpResponse<RefreshTokenResponse> Response, string? NewRawRefreshToken, DateTime? NewRefreshExpiresAt)>(_exception);

        public Task<HttpResponse<string>> RevokeRefreshTokenAsync(string rawRefreshToken, CancellationToken cancellationToken = default)
            => Task.FromException<HttpResponse<string>>(_exception);
    }
}
