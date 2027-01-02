using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;
using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Auth;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;
using ApniDukan.Infrastrcture.Data;
using ApniDukan.Tests.Factories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ApniDukan.Tests.IntegrationTests;

public class AuthControllerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory _factory;

    public AuthControllerTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.EnsureCreated();
    }

    private static Dictionary<string, object?> ValidRequest(string? email = null)
    {
        return new Dictionary<string, object?>
        {
            ["Name"] = "Prince Patel",
            ["Email"] = email ?? $"prince{Guid.NewGuid():N}@test.com",
            ["Password"] = "Prince@12345",
            ["PhoneNumber"] = "9876543210",
            ["AlternativeNumber"] = null,
            ["PermanentAddress"] = "Surat",
            ["CurrentAddress"] = "Surat",
            ["ShopName"] = "Prince Grocery",
            ["ShopDescription"] = "Fresh groceries delivered daily.",
            ["ShopImageUrl"] = "https://example.com/shop.jpg",
            ["ShopAddress"] = "Ring Road, Surat, Gujarat"
        };
    }

    private static Dictionary<string, object?> ValidAdminRequest(string? email = null)
    {
        return new Dictionary<string, object?>
        {
            ["Name"] = "Admin User",
            ["Email"] = email ?? $"admin{Guid.NewGuid():N}@test.com",
            ["Password"] = "Admin@12345",
            ["PhoneNumber"] = "9876543210",
            ["AlternativeNumber"] = null,
            ["PermanentAddress"] = "Surat",
            ["CurrentAddress"] = "Surat"
        };
    }

    private async Task<string> GetAdminTokenAsync()
    {
        var adminRequest = ValidAdminRequest();
        var response = await _client.PostAsJsonAsync("/api/Auth/register/admin", adminRequest);
        var result = await response.Content.ReadFromJsonAsync<HttpResponse<AdminRegisterResponse>>();
        return result!.Data!.Token;
    }

    private async Task<HttpResponseMessage> Register(Dictionary<string, object?> request, string? token = null)
    {
        token ??= await GetAdminTokenAsync();
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/register/shop-owner")
        {
            Content = JsonContent.Create(request)
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(message);
    }

    // =========================================================================
    // 0. ADMIN REGISTRATION & AUTHORIZATION TESTS
    // =========================================================================

    [Fact]
    public async Task RegisterAdmin_WithValidData_ReturnsOkAndBearerToken()
    {
        // Arrange
        var request = ValidAdminRequest();

        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/register/admin", request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<HttpResponse<AdminRegisterResponse>>();
        Assert.NotNull(result);
        Assert.True(result.Success);
        Assert.Equal("Admin registered successfully.", result.Message);
        Assert.NotNull(result.Data);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.Token));
        Assert.Equal("Admin", result.Data.Role);
        Assert.True(result.Data.UserId > 0);
    }

    [Fact]
    public async Task RegisterShopOwner_WithoutToken_ReturnsUnauthorized()
    {
        // Arrange
        var request = ValidRequest();

        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/register/shop-owner", request);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<HttpResponse<object>>();
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Equal(401, result.StatusCode);
    }

    [Fact]
    public async Task LoginAdmin_WithValidCredentials_ReturnsOkAndBearerToken()
    {
        // Arrange: Register an admin first
        var email = $"admin_login_{Guid.NewGuid():N}@test.com";
        var password = "Admin@12345";
        var adminRequest = ValidAdminRequest(email);
        adminRequest["Password"] = password;
        await _client.PostAsJsonAsync("/api/Auth/register/admin", adminRequest);

        var loginRequest = new Dictionary<string, object?>
        {
            ["Email"] = email,
            ["Password"] = password
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/login/admin", loginRequest);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<HttpResponse<AdminLoginResponse>>();
        Assert.NotNull(result);
        Assert.True(result.Success);
        Assert.Equal("Admin logged in successfully.", result.Message);
        Assert.NotNull(result.Data);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.Token));
        Assert.Equal("Admin", result.Data.Role);
        Assert.Equal(email, result.Data.Email);
    }

    [Fact]
    public async Task LoginAdmin_WithIncorrectPassword_ReturnsBadRequest()
    {
        // Arrange
        var email = $"admin_wrongpass_{Guid.NewGuid():N}@test.com";
        var adminRequest = ValidAdminRequest(email);
        adminRequest["Password"] = "Admin@12345";
        await _client.PostAsJsonAsync("/api/Auth/register/admin", adminRequest);

        var loginRequest = new Dictionary<string, object?>
        {
            ["Email"] = email,
            ["Password"] = "WrongPassword@999"
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/login/admin", loginRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<HttpResponse<AdminLoginResponse>>();
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Equal("Invalid email or password.", result.Message);
    }

    [Fact]
    public async Task LoginAdmin_WithNonExistentEmail_ReturnsBadRequest()
    {
        // Arrange
        var loginRequest = new Dictionary<string, object?>
        {
            ["Email"] = $"nonexistent_{Guid.NewGuid():N}@test.com",
            ["Password"] = "Admin@12345"
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/login/admin", loginRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<HttpResponse<AdminLoginResponse>>();
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Equal("Invalid email or password.", result.Message);
    }

    [Fact]
    public async Task RegisterShopOwner_UsingTokenFromAdminLogin_ReturnsOk()
    {
        // Arrange: Register admin and login to get bearer token
        var email = $"admin_bearer_{Guid.NewGuid():N}@test.com";
        var password = "Admin@12345";
        var adminRequest = ValidAdminRequest(email);
        adminRequest["Password"] = password;
        await _client.PostAsJsonAsync("/api/Auth/register/admin", adminRequest);

        var loginResponse = await _client.PostAsJsonAsync("/api/Auth/login/admin", new { Email = email, Password = password });
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<HttpResponse<AdminLoginResponse>>();
        var loginToken = loginResult!.Data!.Token;

        // Act: Use login token to register a shop owner
        var shopOwnerRequest = ValidRequest();
        var response = await Register(shopOwnerRequest, loginToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // =========================================================================
    // 1. POSITIVE / HAPPY PATH TESTS
    // =========================================================================

    [Fact]
    public async Task RegisterShopOwner_WithAllValidData_ReturnsOkWithResponseData()
    {
        // Arrange
        var request = ValidRequest();

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<HttpResponse<ShopOwnerRegisterResponse>>();
        Assert.NotNull(result);
        Assert.True(result.Success);
        Assert.Equal("Shop owner registered successfully.", result.Message);
        Assert.NotNull(result.Data);
        Assert.True(result.Data.UserId > 0);
        Assert.True(result.Data.ShopId > 0);
        Assert.Equal(request["Name"]!.ToString(), result.Data.OwnerName);
        Assert.Equal(request["ShopName"]!.ToString(), result.Data.ShopName);
    }

    [Fact]
    public async Task RegisterShopOwner_WithOptionalFieldsNull_ReturnsOk()
    {
        // Arrange
        var request = ValidRequest();
        request["AlternativeNumber"] = null;
        request["PermanentAddress"] = null;
        request["ShopImageUrl"] = null;

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("9876543210")]
    [InlineData("+919876543210")]
    [InlineData("+91 9876543210")]
    public async Task RegisterShopOwner_WithValidIndianPhoneNumberFormats_ReturnsOk(string phoneNumber)
    {
        // Arrange
        var request = ValidRequest();
        request["PhoneNumber"] = phoneNumber;

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // =========================================================================
    // 2. VALIDATION TESTS (FLUENT VALIDATION RULES)
    // =========================================================================

    [Theory]
    [InlineData("Name", "")]                            // Owner name empty
    [InlineData("Email", "")]                           // Email empty
    [InlineData("Email", "not-an-email")]               // Invalid email format
    [InlineData("CurrentAddress", "")]                  // Current address empty
    [InlineData("ShopName", "")]                        // Shop name empty
    [InlineData("ShopDescription", "")]                 // Shop description empty
    [InlineData("ShopAddress", "")]                     // Shop address empty
    [InlineData("PhoneNumber", "")]                     // Phone number empty
    [InlineData("PhoneNumber", "1234567890")]           // Does not start with 6-9
    [InlineData("PhoneNumber", "98765")]                // Too short
    [InlineData("PhoneNumber", "9876543210123")]        // Too long
    [InlineData("AlternativeNumber", "12345")]          // Invalid alternative number format
    [InlineData("ShopImageUrl", "ftp://example.com/p")] // Not HTTP/HTTPS scheme
    [InlineData("ShopImageUrl", "not_a_valid_url")]     // Malformed URL
    public async Task RegisterShopOwner_WithInvalidField_ReturnsBadRequest(string field, string value)
    {
        // Arrange
        var request = ValidRequest();
        request[field] = value;

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("short")]            // < 8 characters
    [InlineData("alllowercase123")]  // Missing uppercase
    [InlineData("ALLUPPERCASE123")]  // Missing lowercase
    [InlineData("NoNumberPassword")] // Missing number
    public async Task RegisterShopOwner_WithWeakPassword_ReturnsBadRequest(string weakPassword)
    {
        // Arrange
        var request = ValidRequest();
        request["Password"] = weakPassword;

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterShopOwner_WithDescriptionExceeding500Chars_ReturnsBadRequest()
    {
        // Arrange
        var request = ValidRequest();
        request["ShopDescription"] = new string('A', 501);

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterShopOwner_WithCurrentAddressExceeding250Chars_ReturnsBadRequest()
    {
        // Arrange
        var request = ValidRequest();
        request["CurrentAddress"] = new string('A', 251);

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterShopOwner_WithPermanentAddressExceeding250Chars_ReturnsBadRequest()
    {
        // Arrange
        var request = ValidRequest();
        request["PermanentAddress"] = new string('A', 251);

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterShopOwner_WithShopAddressExceeding250Chars_ReturnsBadRequest()
    {
        // Arrange
        var request = ValidRequest();
        request["ShopAddress"] = new string('A', 251);

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterShopOwner_WithPasswordExceeding100Chars_ReturnsBadRequest()
    {
        // Arrange
        var request = ValidRequest();
        request["Password"] = "P1" + new string('a', 99); // 101 characters

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterShopOwner_WithValidAlternativeNumber_ReturnsOk()
    {
        // Arrange
        var request = ValidRequest();
        request["AlternativeNumber"] = "9123456789";

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RegisterShopOwner_WithEmptyPayload_ReturnsBadRequest()
    {
        // Arrange
        var emptyRequest = new Dictionary<string, object?>();

        // Act
        var response = await Register(emptyRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // =========================================================================
    // 3. BUSINESS LOGIC & CONFLICT TESTS
    // =========================================================================

    [Fact]
    public async Task RegisterShopOwner_WithDuplicateEmail_ReturnsBadRequest()
    {
        // Arrange
        var email = $"duplicate{Guid.NewGuid():N}@test.com";
        var firstRequest = ValidRequest(email);
        var secondRequest = ValidRequest(email);

        // Act
        var firstResponse = await Register(firstRequest);
        var secondResponse = await Register(secondRequest);

        // Assert
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, secondResponse.StatusCode);

        var result = await secondResponse.Content.ReadFromJsonAsync<HttpResponse<ShopOwnerRegisterResponse>>();
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Contains("already registered", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    // =========================================================================
    // 4. DATABASE & ENTITY INTEGRITY TESTS
    // =========================================================================

    [Fact]
    public async Task RegisterShopOwner_CreatesUserAndShopWithCorrectDefaults()
    {
        // Arrange
        var request = ValidRequest();
        var email = request["Email"]!.ToString()!;

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var user = await db.Set<User>().FirstOrDefaultAsync(x => x.Email == email);
        Assert.NotNull(user);
        Assert.Equal(UserRole.ShopOwner, user.Role);
        Assert.True(user.IsActive);

        var shop = await db.Set<Shop>().FirstOrDefaultAsync(x => x.ShopOwnerId == user.Id);
        Assert.NotNull(shop);
        Assert.Equal(request["ShopName"]!.ToString(), shop.Name);
        Assert.Equal(request["ShopAddress"]!.ToString(), shop.Address);
        Assert.True(shop.IsOpen);
        Assert.True(shop.IsActive);
    }

    [Fact]
    public async Task RegisterShopOwner_ShouldProperlyHashPassword()
    {
        // Arrange
        var request = ValidRequest();
        var email = request["Email"]!.ToString()!;
        var rawPassword = request["Password"]!.ToString()!;

        // Act
        var response = await Register(request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var user = await db.Set<User>().FirstOrDefaultAsync(x => x.Email == email);
        Assert.NotNull(user);
        Assert.NotEqual(rawPassword, user.PasswordHash);

        var hasher = new PasswordHasher<User>();
        var verifyResult = hasher.VerifyHashedPassword(user, user.PasswordHash, rawPassword);
        Assert.Equal(PasswordVerificationResult.Success, verifyResult);
    }

    // =========================================================================
    // FORGOT PASSWORD & RESET PASSWORD TESTS
    // =========================================================================

    [Fact]
    public async Task ForgotPassword_WithValidEmail_ReturnsOkAndSavesToken()
    {
        // Arrange
        var email = $"forgot{Guid.NewGuid():N}@test.com";
        var registerReq = ValidAdminRequest(email);
        await _client.PostAsJsonAsync("/api/Auth/register/admin", registerReq);

        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/forgot-password", new ForgotPasswordRequest
        {
            Email = email
        });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Set<User>().FirstOrDefaultAsync(x => x.Email == email);
        Assert.NotNull(user);
        Assert.False(string.IsNullOrWhiteSpace(user.ForgotPasswordToken));
        Assert.NotNull(user.TokenExpirationTime);
        Assert.True(user.TokenExpirationTime > DateTime.UtcNow);
    }

    [Fact]
    public async Task ForgotPassword_WithUnknownEmail_ReturnsNotFound()
    {
        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/forgot-password", new ForgotPasswordRequest
        {
            Email = $"unknown{Guid.NewGuid():N}@test.com"
        });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_WithInvalidEmailFormat_ReturnsBadRequest()
    {
        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/forgot-password", new ForgotPasswordRequest
        {
            Email = "not-an-email"
        });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_WithValidToken_UpdatesPasswordAndClearsToken()
    {
        // Arrange
        var email = $"reset{Guid.NewGuid():N}@test.com";
        await _client.PostAsJsonAsync("/api/Auth/register/admin", ValidAdminRequest(email));
        await _client.PostAsJsonAsync("/api/Auth/forgot-password", new ForgotPasswordRequest { Email = email });

        string token;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Set<User>().FirstAsync(x => x.Email == email);
            token = user.ForgotPasswordToken!;
        }

        var newPassword = "NewPassword@123";

        // Act
        var resetResponse = await _client.PostAsJsonAsync("/api/Auth/reset-password", new ResetPasswordRequest
        {
            Token = token,
            NewPassword = newPassword
        });

        // Assert
        Assert.Equal(HttpStatusCode.OK, resetResponse.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Set<User>().FirstAsync(x => x.Email == email);
            Assert.Null(user.ForgotPasswordToken);
            Assert.Null(user.TokenExpirationTime);
        }

        // Verify login works with new password
        var loginResponse = await _client.PostAsJsonAsync("/api/Auth/login/admin", new AdminLoginRequest
        {
            Email = email,
            Password = newPassword
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        // Verify token cannot be reused
        var reuseResponse = await _client.PostAsJsonAsync("/api/Auth/reset-password", new ResetPasswordRequest
        {
            Token = token,
            NewPassword = "AnotherPassword@123"
        });
        Assert.Equal(HttpStatusCode.BadRequest, reuseResponse.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_WithExpiredToken_ReturnsBadRequest()
    {
        // Arrange
        var email = $"expired{Guid.NewGuid():N}@test.com";
        await _client.PostAsJsonAsync("/api/Auth/register/admin", ValidAdminRequest(email));

        var expiredToken = Guid.NewGuid().ToString("N");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Set<User>().FirstAsync(x => x.Email == email);
            user.ForgotPasswordToken = expiredToken;
            user.TokenExpirationTime = DateTime.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();
        }

        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/reset-password", new ResetPasswordRequest
        {
            Token = expiredToken,
            NewPassword = "NewPassword@123"
        });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_WithInvalidToken_ReturnsBadRequest()
    {
        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/reset-password", new ResetPasswordRequest
        {
            Token = "invalid-token-123",
            NewPassword = "NewPassword@123"
        });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_WithDeactivatedUser_ReturnsForbidden()
    {
        // Arrange
        var email = $"inactive{Guid.NewGuid():N}@test.com";
        await _client.PostAsJsonAsync("/api/Auth/register/admin", ValidAdminRequest(email));

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Set<User>().FirstAsync(x => x.Email == email);
            user.IsActive = false;
            await db.SaveChangesAsync();
        }

        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/forgot-password", new ForgotPasswordRequest
        {
            Email = email
        });

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // =========================================================================
    // UNIFIED LOGIN (/api/Auth/login) TESTS
    // =========================================================================

    [Fact]
    public async Task UnifiedLogin_WithAdminCredentials_ReturnsOkWithAdminRoleAndToken()
    {
        var email = $"unified_admin_{Guid.NewGuid():N}@test.com";
        var password = "Password@1234";
        var adminRequest = ValidAdminRequest(email);
        adminRequest["Password"] = password;
        await _client.PostAsJsonAsync("/api/Auth/register/admin", adminRequest);

        var response = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<HttpResponse<LoginResponse>>();
        Assert.NotNull(result);
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal("Admin", result.Data.Role);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.Token));
    }

    [Fact]
    public async Task UnifiedLogin_WithCustomerCredentials_ReturnsOkWithCustomerRoleAndToken()
    {
        var email = $"unified_user_{Guid.NewGuid():N}@test.com";
        var password = "Password@1234";
        var userRequest = ValidAdminRequest(email);
        userRequest["Password"] = password;
        await _client.PostAsJsonAsync("/api/Auth/register/user", userRequest);

        var response = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<HttpResponse<LoginResponse>>();
        Assert.NotNull(result);
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal("Customer", result.Data.Role);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.Token));
    }

    [Fact]
    public async Task UnifiedLogin_WithShopOwnerCredentials_ReturnsOkWithShopOwnerRoleAndToken()
    {
        var shopOwnerRequest = ValidRequest();
        var email = shopOwnerRequest["Email"]!.ToString()!;
        var password = shopOwnerRequest["Password"]!.ToString()!;
        await Register(shopOwnerRequest);

        var response = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<HttpResponse<LoginResponse>>();
        Assert.NotNull(result);
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal("ShopOwner", result.Data.Role);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.Token));
    }

    [Fact]
    public async Task UnifiedLogin_WithIncorrectPassword_ReturnsBadRequest()
    {
        var email = $"unified_badpass_{Guid.NewGuid():N}@test.com";
        var userRequest = ValidAdminRequest(email);
        userRequest["Password"] = "Password@1234";
        await _client.PostAsJsonAsync("/api/Auth/register/user", userRequest);

        var response = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = "WrongPassword@123"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterShopOwner_WithCustomerToken_ReturnsForbidden()
    {
        // Arrange
        var customerEmail = $"cust_auth_{Guid.NewGuid():N}@test.com";
        var customerReq = ValidAdminRequest(customerEmail);
        customerReq["Password"] = "Customer@1234";
        await _client.PostAsJsonAsync("/api/Auth/register/user", customerReq);

        var loginResp = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = customerEmail,
            Password = "Customer@1234"
        });
        var customerToken = (await loginResp.Content.ReadFromJsonAsync<HttpResponse<LoginResponse>>())!.Data!.Token;

        // Act
        var response = await Register(ValidRequest(), customerToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RegisterUser_WithValidData_ReturnsOkAndCreatesCustomer()
    {
        // Arrange
        var email = $"newcust_{Guid.NewGuid():N}@test.com";
        var request = new
        {
            Name = "Customer User",
            Email = email,
            Password = "Customer@1234",
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat"
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Auth/register/user", request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<HttpResponse<UserRegisterResponse>>();
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.NotNull(result.Data);
        Assert.Equal("Customer", result.Data!.Role);
        Assert.Equal(email, result.Data.Email);
    }

    [Fact]
    public async Task RegisterUser_WithDuplicateEmail_ReturnsBadRequest()
    {
        // Arrange
        var email = $"dupcust_{Guid.NewGuid():N}@test.com";
        var request = new
        {
            Name = "Customer User",
            Email = email,
            Password = "Customer@1234",
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat"
        };
        await _client.PostAsJsonAsync("/api/Auth/register/user", request);

        // Act
        var duplicateResponse = await _client.PostAsJsonAsync("/api/Auth/register/user", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);
    }

    // =========================================================================
    // REFRESH TOKEN & LOGOUT TESTS
    // =========================================================================

    private static string? ExtractRefreshTokenCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            return null;
        }

        foreach (var cookie in cookies)
        {
            var part = cookie.Split(';')[0].Trim();
            if (part.StartsWith("refreshToken=", StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(part.Substring("refreshToken=".Length));
            }
        }

        return null;
    }

    [Fact]
    public async Task Login_SetsHttpOnlyRefreshTokenCookie()
    {
        var email = $"rt_login_{Guid.NewGuid():N}@test.com";
        var password = "Customer@1234";
        await _client.PostAsJsonAsync("/api/Auth/register/user", new
        {
            Name = "RT User",
            Email = email,
            Password = password,
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat"
        });

        var loginResp = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });

        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var refreshToken = ExtractRefreshTokenCookie(loginResp);
        Assert.False(string.IsNullOrWhiteSpace(refreshToken));
    }

    [Fact]
    public async Task RefreshToken_WithoutCsrfHeader_ReturnsForbidden()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RefreshToken_WithValidCookie_RotatesTokenAndReturnsNewAccessToken()
    {
        var email = $"rt_rotate_{Guid.NewGuid():N}@test.com";
        var password = "Customer@1234";
        await _client.PostAsJsonAsync("/api/Auth/register/user", new
        {
            Name = "RT Rotate User",
            Email = email,
            Password = password,
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat"
        });

        var loginResp = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });
        var oldRefreshToken = ExtractRefreshTokenCookie(loginResp)!;

        using var refreshReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        refreshReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        refreshReq.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(oldRefreshToken)}");

        var refreshResp = await _client.SendAsync(refreshReq);
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);

        var body = await refreshResp.Content.ReadFromJsonAsync<ApniDukan.Application.HttpResponse.HttpResponse<RefreshTokenResponse>>();
        Assert.NotNull(body?.Data?.Token);

        var newRefreshToken = ExtractRefreshTokenCookie(refreshResp);
        Assert.False(string.IsNullOrWhiteSpace(newRefreshToken));
        Assert.NotEqual(oldRefreshToken, newRefreshToken);
    }

    [Fact]
    public async Task RefreshToken_WithReusedRevokedToken_RevokesAllUserTokensAndReturnsUnauthorized()
    {
        var email = $"rt_reuse_{Guid.NewGuid():N}@test.com";
        var password = "Customer@1234";
        await _client.PostAsJsonAsync("/api/Auth/register/user", new
        {
            Name = "RT Reuse User",
            Email = email,
            Password = password,
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat"
        });

        var loginResp = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });
        var oldRefreshToken = ExtractRefreshTokenCookie(loginResp)!;

        // First refresh (rotates oldRefreshToken -> newRefreshToken)
        using var firstReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        firstReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        firstReq.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(oldRefreshToken)}");
        var firstResp = await _client.SendAsync(firstReq);
        Assert.Equal(HttpStatusCode.OK, firstResp.StatusCode);
        var newRefreshToken = ExtractRefreshTokenCookie(firstResp)!;

        // Reuse oldRefreshToken -> should fail with 401 and revoke newRefreshToken too
        using var reuseReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        reuseReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        reuseReq.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(oldRefreshToken)}");
        var reuseResp = await _client.SendAsync(reuseReq);
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResp.StatusCode);

        // Attempting to use newRefreshToken should now also fail with 401
        using var afterRevokeReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        afterRevokeReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        afterRevokeReq.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(newRefreshToken)}");
        var afterRevokeResp = await _client.SendAsync(afterRevokeReq);
        Assert.Equal(HttpStatusCode.Unauthorized, afterRevokeResp.StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesRefreshTokenAndClearsCookie()
    {
        var email = $"rt_logout_{Guid.NewGuid():N}@test.com";
        var password = "Customer@1234";
        await _client.PostAsJsonAsync("/api/Auth/register/user", new
        {
            Name = "RT Logout User",
            Email = email,
            Password = password,
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat"
        });

        var loginResp = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });
        var refreshToken = ExtractRefreshTokenCookie(loginResp)!;

        using var logoutReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/logout");
        logoutReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        logoutReq.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(refreshToken)}");
        var logoutResp = await _client.SendAsync(logoutReq);
        Assert.Equal(HttpStatusCode.OK, logoutResp.StatusCode);

        // Attempting to refresh with the logged-out token must fail with 401
        using var refreshReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        refreshReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        refreshReq.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(refreshToken)}");
        var refreshResp = await _client.SendAsync(refreshReq);
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResp.StatusCode);
    }
}
