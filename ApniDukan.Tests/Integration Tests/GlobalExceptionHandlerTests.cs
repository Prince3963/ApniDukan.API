using System;
using System.Net;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using ApniDukan.Application.IServices;
using ApniDukan.Application.ServiceResponse;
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
    public async Task UnhandledException_InDevelopment_Returns500WithServiceResponseAndMessage()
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

        var result = await response.Content.ReadFromJsonAsync<ServiceResponse<object>>();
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

        var result = await response.Content.ReadFromJsonAsync<ServiceResponse<object>>();
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Equal(500, result.StatusCode);
        Assert.Equal("An unexpected error occurred. Please try again later.", result.Message);
    }

    [Fact]
    public async Task KeyNotFoundException_InProduction_Returns404WithServiceResponse()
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

        var result = await response.Content.ReadFromJsonAsync<ServiceResponse<object>>();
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

        public Task<ServiceResponse<AdminRegisterResponse>> RegisterAdmin(AdminRegisterRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<ServiceResponse<AdminRegisterResponse>>(_exception);

        public Task<ServiceResponse<AdminLoginResponse>> LoginAdmin(AdminLoginRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<ServiceResponse<AdminLoginResponse>>(_exception);

        public Task<ServiceResponse<ShopOwnerRegisterResponse>> RegisterShopOwners(ShopOwnerRegisterRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<ServiceResponse<ShopOwnerRegisterResponse>>(_exception);

        public Task<ServiceResponse<UserRegisterResponse>> RegisterUser(UserRegisterRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<ServiceResponse<UserRegisterResponse>>(_exception);

        public Task<ServiceResponse<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<ServiceResponse<LoginResponse>>(_exception);

        public Task<ServiceResponse<string>> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<ServiceResponse<string>>(_exception);

        public Task<ServiceResponse<string>> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken = default)
            => Task.FromException<ServiceResponse<string>>(_exception);
    }
}
