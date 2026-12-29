using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;
using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Auth;
using ApniDukan.Domain.DTOs.Common;
using ApniDukan.Domain.DTOs.User;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;
using ApniDukan.Infrastrcture.Data;
using ApniDukan.Tests.Factories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ApniDukan.Tests.IntegrationTests;

public class UserControllerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory _factory;

    public UserControllerTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.EnsureCreated();
    }

    private async Task<string> GetAdminTokenAsync()
    {
        var adminRequest = new
        {
            Name = "Admin Test",
            Email = $"admin{Guid.NewGuid():N}@test.com",
            Password = "Admin@12345",
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat"
        };
        var response = await _client.PostAsJsonAsync("/api/Auth/register/admin", adminRequest);
        var result = await response.Content.ReadFromJsonAsync<HttpResponse<AdminRegisterResponse>>();
        return result!.Data!.Token;
    }

    private async Task<string> GetCustomerTokenAsync()
    {
        var email = $"cust{Guid.NewGuid():N}@test.com";
        var registerReq = new
        {
            Name = "Customer Test",
            Email = email,
            Password = "Customer@12345",
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat",
            Document = DocumentsType.Aadharcard
        };
        await _client.PostAsJsonAsync("/api/Auth/register/user", registerReq);

        var loginResp = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = "Customer@12345"
        });
        var loginResult = await loginResp.Content.ReadFromJsonAsync<HttpResponse<LoginResponse>>();
        return loginResult!.Data!.Token;
    }

    [Fact]
    public async Task GetAllUsers_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/User");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAllUsers_WithCustomerToken_ReturnsForbidden()
    {
        var token = await GetCustomerTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/User");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAllUsers_WithAdminToken_ExcludesAdminAndDeletedUsers()
    {
        var token = await GetAdminTokenAsync();
        var uniqueTag = Guid.NewGuid().ToString("N")[..8];

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Set<User>().AddRange(
                new User
                {
                    Name = $"ActiveCustomer_{uniqueTag}",
                    Email = $"active_{uniqueTag}@test.com",
                    PasswordHash = "hash",
                    PhoneNumber = "9876543210",
                    CurrentAddress = "Surat",
                    Role = UserRole.Customer,
                    Document = DocumentsType.Aadharcard,
                    IsDeleted = false
                },
                new User
                {
                    Name = $"DeletedCustomer_{uniqueTag}",
                    Email = $"deleted_{uniqueTag}@test.com",
                    PasswordHash = "hash",
                    PhoneNumber = "9876543210",
                    CurrentAddress = "Surat",
                    Role = UserRole.Customer,
                    Document = DocumentsType.Aadharcard,
                    IsDeleted = true
                }
            );
            await db.SaveChangesAsync();
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/User?Name={uniqueTag}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<HttpResponse<PagedResponse<UserResponse>>>();
        Assert.NotNull(result?.Data);
        Assert.DoesNotContain(result.Data.Items, u => u.Role == UserRole.Admin.ToString());
        Assert.Single(result.Data.Items);
        Assert.Equal($"ActiveCustomer_{uniqueTag}", result.Data.Items[0].Name);
    }

    [Fact]
    public async Task GetAllUsers_WithInvalidMonth_ReturnsBadRequest()
    {
        var token = await GetAdminTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/User?Month=13");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetAllUsers_WithPagination_EnforcesMinimum20AndReturnsMetadata()
    {
        var token = await GetAdminTokenAsync();
        var batchTag = Guid.NewGuid().ToString("N")[..8];

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = Enumerable.Range(1, 25).Select(i => new User
            {
                Name = $"PageUser_{batchTag}_{i:D2}",
                Email = $"page_{batchTag}_{i}@test.com",
                PasswordHash = "hash",
                PhoneNumber = "9876543210",
                CurrentAddress = "Surat",
                Role = UserRole.ShopOwner,
                Document = DocumentsType.Aadharcard,
                CreatedAt = DateTime.UtcNow.AddMinutes(-i)
            });
            db.Set<User>().AddRange(users);
            await db.SaveChangesAsync();
        }

        // Request PageSize=5 (should clamp to minimum 20)
        using var page1Req = new HttpRequestMessage(HttpMethod.Get, $"/api/User?Name={batchTag}&Role=ShopOwner&PageNumber=1&PageSize=5");
        page1Req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var page1Resp = await _client.SendAsync(page1Req);
        Assert.Equal(HttpStatusCode.OK, page1Resp.StatusCode);

        var page1 = (await page1Resp.Content.ReadFromJsonAsync<HttpResponse<PagedResponse<UserResponse>>>())!.Data!;
        Assert.Equal(20, page1.PageSize);
        Assert.Equal(25, page1.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(20, page1.Items.Count);
        Assert.Equal(1, page1.StartItem);
        Assert.Equal(20, page1.EndItem);
        Assert.False(page1.HasPreviousPage);
        Assert.True(page1.HasNextPage);

        // Request Page 2
        using var page2Req = new HttpRequestMessage(HttpMethod.Get, $"/api/User?Name={batchTag}&Role=ShopOwner&PageNumber=2&PageSize=20");
        page2Req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var page2Resp = await _client.SendAsync(page2Req);
        Assert.Equal(HttpStatusCode.OK, page2Resp.StatusCode);

        var page2 = (await page2Resp.Content.ReadFromJsonAsync<HttpResponse<PagedResponse<UserResponse>>>())!.Data!;
        Assert.Equal(5, page2.Items.Count);
        Assert.Equal(21, page2.StartItem);
        Assert.Equal(25, page2.EndItem);
        Assert.True(page2.HasPreviousPage);
        Assert.False(page2.HasNextPage);
    }

    // =========================================================================
    // PATCH USER STATUS (IsActive) & SOFT DELETE (IsDeleted) TESTS
    // =========================================================================

    [Fact]
    public async Task UpdateUserStatus_WithoutToken_ReturnsUnauthorized()
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, "/api/User/1/status")
        {
            Content = JsonContent.Create(new { IsActive = false })
        };

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UpdateUserStatus_WithCustomerToken_ReturnsForbidden()
    {
        var token = await GetCustomerTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Patch, "/api/User/1/status")
        {
            Content = JsonContent.Create(new { IsActive = false })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateUserStatus_WithAdminToken_UpdatesIsActive()
    {
        var token = await GetAdminTokenAsync();
        int userId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = new User
            {
                Name = $"StatusUser_{Guid.NewGuid():N}",
                Email = $"status_{Guid.NewGuid():N}@test.com",
                PasswordHash = "hash",
                PhoneNumber = "9876543210",
                CurrentAddress = "Surat",
                Role = UserRole.Customer,
                Document = DocumentsType.Aadharcard,
                IsActive = true
            };
            db.Set<User>().Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;
        }

        using var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/User/{userId}/status")
        {
            Content = JsonContent.Create(new { IsActive = false })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var updated = await db.Set<User>().FindAsync(userId);
            Assert.NotNull(updated);
            Assert.False(updated.IsActive);
        }
    }

    [Fact]
    public async Task UpdateUserStatus_WithUnknownId_ReturnsNotFound()
    {
        var token = await GetAdminTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Patch, "/api/User/999999/status")
        {
            Content = JsonContent.Create(new { IsActive = false })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SoftDeleteUser_WithAdminToken_UpdatesIsDeleted()
    {
        var token = await GetAdminTokenAsync();
        int userId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = new User
            {
                Name = $"DeleteUser_{Guid.NewGuid():N}",
                Email = $"del_{Guid.NewGuid():N}@test.com",
                PasswordHash = "hash",
                PhoneNumber = "9876543210",
                CurrentAddress = "Surat",
                Role = UserRole.ShopOwner,
                Document = DocumentsType.Aadharcard,
                IsDeleted = false
            };
            db.Set<User>().Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;
        }

        using var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/User/{userId}/delete")
        {
            Content = JsonContent.Create(new { IsDeleted = true })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var updated = await db.Set<User>().FindAsync(userId);
            Assert.NotNull(updated);
            Assert.True(updated.IsDeleted);
            Assert.NotNull(updated.DeletedAt);
        }
    }

    [Fact]
    public async Task SoftDeleteUser_WithUnknownId_ReturnsNotFound()
    {
        var token = await GetAdminTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Patch, "/api/User/999999/delete")
        {
            Content = JsonContent.Create(new { IsDeleted = true })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SoftDeleteUser_WithAdminToken_RestoresSoftDeletedUser()
    {
        var token = await GetAdminTokenAsync();
        int userId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = new User
            {
                Name = $"RestoreUser_{Guid.NewGuid():N}",
                Email = $"restore_{Guid.NewGuid():N}@test.com",
                PasswordHash = "hash",
                PhoneNumber = "9876543210",
                CurrentAddress = "Surat",
                Role = UserRole.ShopOwner,
                Document = DocumentsType.Aadharcard,
                IsDeleted = true,
                DeletedAt = DateTime.UtcNow.AddHours(-1)
            };
            db.Set<User>().Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;
        }

        using var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/User/{userId}/delete")
        {
            Content = JsonContent.Create(new { IsDeleted = false })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var restored = await db.Set<User>().FindAsync(userId);
            Assert.NotNull(restored);
            Assert.False(restored.IsDeleted);
            Assert.Null(restored.DeletedAt);
        }
    }

    [Fact]
    public async Task UpdateUserStatus_ForAdminUser_ReturnsForbidden()
    {
        var token = await GetAdminTokenAsync();
        int adminId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var admin = await db.Set<User>().FirstAsync(u => u.Role == UserRole.Admin);
            adminId = admin.Id;
        }

        using var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/User/{adminId}/status")
        {
            Content = JsonContent.Create(new { IsActive = false })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SoftDeleteUser_ForAdminUser_ReturnsForbidden()
    {
        var token = await GetAdminTokenAsync();
        int adminId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var admin = await db.Set<User>().FirstAsync(u => u.Role == UserRole.Admin);
            adminId = admin.Id;
        }

        using var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/User/{adminId}/delete")
        {
            Content = JsonContent.Create(new { IsDeleted = true })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAllUsers_WithShopOwnerToken_ReturnsForbidden()
    {
        // Arrange
        var adminToken = await GetAdminTokenAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var email = $"owner_usr_{tag}@test.com";
        using var regReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/register/shop-owner")
        {
            Content = JsonContent.Create(new
            {
                Name = $"Owner {tag}",
                Email = email,
                Password = "Owner@12345",
                PhoneNumber = "9876543210",
                CurrentAddress = "Surat",
                ShopName = $"Shop {tag}",
                ShopDescription = "Shop Description",
                ShopAddress = "Surat"
            })
        };
        regReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        await _client.SendAsync(regReq);

        var loginResp = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = "Owner@12345"
        });
        var ownerToken = (await loginResp.Content.ReadFromJsonAsync<HttpResponse<LoginResponse>>())!.Data!.Token;

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/User");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAllUsers_WithRoleAndYearFilters_ReturnsMatchingUsers()
    {
        // Arrange
        var token = await GetAdminTokenAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var targetYear = DateTime.UtcNow.Year;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Set<User>().AddRange(
                new User
                {
                    Name = $"FilterMatch_{tag}",
                    Email = $"fmatch_{tag}@test.com",
                    PasswordHash = "hash",
                    PhoneNumber = "9876543210",
                    CurrentAddress = "Surat",
                    Role = UserRole.ShopOwner,
                    Document = DocumentsType.Aadharcard,
                    CreatedAt = new DateTime(targetYear, 5, 10, 0, 0, 0, DateTimeKind.Utc)
                },
                new User
                {
                    Name = $"FilterWrongRole_{tag}",
                    Email = $"fwrong_{tag}@test.com",
                    PasswordHash = "hash",
                    PhoneNumber = "9876543210",
                    CurrentAddress = "Surat",
                    Role = UserRole.Customer,
                    Document = DocumentsType.Aadharcard,
                    CreatedAt = new DateTime(targetYear, 5, 10, 0, 0, 0, DateTimeKind.Utc)
                });
            await db.SaveChangesAsync();
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/User?Name={tag}&Role=ShopOwner&Month=5&Year={targetYear}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.SendAsync(request);
        var result = await response.Content.ReadFromJsonAsync<HttpResponse<PagedResponse<UserResponse>>>();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result?.Data);
        Assert.Single(result!.Data!.Items);
        Assert.Equal($"FilterMatch_{tag}", result.Data.Items[0].Name);
    }

    [Fact]
    public async Task SoftDeleteUser_WithoutToken_ReturnsUnauthorized()
    {
        // Arrange
        using var request = new HttpRequestMessage(HttpMethod.Patch, "/api/User/1/delete")
        {
            Content = JsonContent.Create(new { IsDeleted = true })
        };

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SoftDeleteUser_WithCustomerToken_ReturnsForbidden()
    {
        // Arrange
        var token = await GetCustomerTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Patch, "/api/User/1/delete")
        {
            Content = JsonContent.Create(new { IsDeleted = true })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAllUsers_RapidBurstRequests_DebouncesEarlierRequestsAndProcessesLatest()
    {
        // Arrange
        var token = await GetAdminTokenAsync();

        HttpRequestMessage BuildRequest()
        {
            var req = new HttpRequestMessage(HttpMethod.Get, "/api/User");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return req;
        }

        // Act: fire two requests concurrently from the same user within the 300ms debounce window
        using var req1 = BuildRequest();
        using var req2 = BuildRequest();
        var task1 = _client.SendAsync(req1);
        await Task.Delay(50);
        var task2 = _client.SendAsync(req2);

        var responses = await Task.WhenAll(task1, task2);

        // Assert: earlier request is debounced (429), latest request succeeds (200)
        Assert.Equal((HttpStatusCode)429, responses[0].StatusCode);
        Assert.Equal(HttpStatusCode.OK, responses[1].StatusCode);
    }
}
