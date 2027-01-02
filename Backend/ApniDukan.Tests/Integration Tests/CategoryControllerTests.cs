using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Auth;
using ApniDukan.Domain.DTOs.Category;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;
using ApniDukan.Infrastrcture.Data;
using ApniDukan.Tests.Factories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApniDukan.Tests.IntegrationTests;

public class CategoryControllerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory _factory;

    public CategoryControllerTests(CustomWebApplicationFactory factory)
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
            Name = "Admin Category Test",
            Email = $"admincat{Guid.NewGuid():N}@test.com",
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
        var email = $"custcat{Guid.NewGuid():N}@test.com";
        var registerReq = new
        {
            Name = "Customer Category Test",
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

    private async Task<(string Token, int ShopId)> RegisterShopOwnerWithShopAsync(string tag)
    {
        var adminToken = await GetAdminTokenAsync();
        var email = $"owner_{tag}@test.com";
        var registerReq = new
        {
            Name = $"Owner {tag}",
            Email = email,
            Password = "Owner@12345",
            PhoneNumber = "9876543210",
            CurrentAddress = "Surat",
            Document = DocumentsType.Aadharcard,
            ShopName = $"Shop {tag}",
            ShopDescription = "Test Shop Description",
            ShopAddress = "Surat",
            ShopPhoneNumber = "9876543210"
        };

        using var registerHttpReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/register/shop-owner")
        {
            Content = JsonContent.Create(registerReq)
        };
        registerHttpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var registerResp = await _client.SendAsync(registerHttpReq);
        Assert.Equal(HttpStatusCode.OK, registerResp.StatusCode);

        var loginResp = await _client.PostAsJsonAsync("/api/Auth/login", new LoginRequest
        {
            Email = email,
            Password = "Owner@12345"
        });
        var loginResult = await loginResp.Content.ReadFromJsonAsync<HttpResponse<LoginResponse>>();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Email == email);
        var shop = await db.Shops.AsNoTracking().FirstAsync(s => s.ShopOwnerId == user.Id);

        return (loginResult!.Data!.Token, shop.Id);
    }

    private void SeedCategories(int shopId, params (string Name, bool IsDeleted)[] items)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var (name, isDeleted) in items)
        {
            db.Categories.Add(new Category
            {
                Name = name,
                Description = $"{name} description",
                ShopId = shopId,
                IsDeleted = isDeleted
            });
        }
        db.SaveChanges();
    }

    [Fact]
    public async Task GetAllCategory_WithoutToken_ReturnsUnauthorized()
    {
        // Act
        var response = await _client.GetAsync("/api/Category/GetAllCategory");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_AsShopOwner_ReturnsOnlyOwnShopCategories()
    {
        // Arrange
        var tag1 = Guid.NewGuid().ToString("N")[..8];
        var tag2 = Guid.NewGuid().ToString("N")[..8];
        var (owner1Token, shop1Id) = await RegisterShopOwnerWithShopAsync(tag1);
        var (_, shop2Id) = await RegisterShopOwnerWithShopAsync(tag2);

        SeedCategories(shop1Id, ($"OwnCat_{tag1}", false), ($"DeletedCat_{tag1}", true));
        SeedCategories(shop2Id, ($"OtherCat_{tag2}", false));

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Category/GetAllCategory");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owner1Token);

        // Act
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadFromJsonAsync<HttpResponse<List<CategoryResponse>>>();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.NotNull(body.Data);
        Assert.Single(body.Data!);
        Assert.Equal($"OwnCat_{tag1}", body.Data![0].Name);
        Assert.DoesNotContain(body.Data, c => c.Name == $"OtherCat_{tag2}");
        Assert.DoesNotContain(body.Data, c => c.Name == $"DeletedCat_{tag1}");
    }

    [Fact]
    public async Task GetAllCategory_AsShopOwner_WithShopIdQueryParam_ReturnsForbidden()
    {
        // Arrange
        var tag1 = Guid.NewGuid().ToString("N")[..8];
        var tag2 = Guid.NewGuid().ToString("N")[..8];
        var (owner1Token, _) = await RegisterShopOwnerWithShopAsync(tag1);
        var (_, shop2Id) = await RegisterShopOwnerWithShopAsync(tag2);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/Category/GetAllCategory?shopId={shop2Id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owner1Token);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_AsCustomer_WithValidShopId_ReturnsRequestedShopCategories()
    {
        // Arrange
        var tag1 = Guid.NewGuid().ToString("N")[..8];
        var tag2 = Guid.NewGuid().ToString("N")[..8];
        var (_, shop1Id) = await RegisterShopOwnerWithShopAsync(tag1);
        var (_, shop2Id) = await RegisterShopOwnerWithShopAsync(tag2);

        SeedCategories(shop1Id, ($"Shop1Cat_{tag1}", false), ($"Shop1Deleted_{tag1}", true));
        SeedCategories(shop2Id, ($"Shop2Cat_{tag2}", false));

        var customerToken = await GetCustomerTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/Category/GetAllCategory?shopId={shop1Id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);

        // Act
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadFromJsonAsync<HttpResponse<List<CategoryResponse>>>();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.Single(body.Data!);
        Assert.Equal($"Shop1Cat_{tag1}", body.Data![0].Name);
        Assert.DoesNotContain(body.Data, c => c.Name == $"Shop2Cat_{tag2}");
    }

    [Fact]
    public async Task GetAllCategory_AsCustomer_WithoutShopId_ReturnsBadRequest()
    {
        // Arrange
        var customerToken = await GetCustomerTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Category/GetAllCategory");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_AsCustomer_WithInvalidShopId_ReturnsBadRequest()
    {
        // Arrange
        var customerToken = await GetCustomerTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Category/GetAllCategory?shopId=0");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_AsCustomer_WithNonExistentShopId_ReturnsNotFound()
    {
        // Arrange
        var customerToken = await GetCustomerTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Category/GetAllCategory?shopId=999999");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_AsAdmin_ReturnsCategoriesAcrossAllShops()
    {
        // Arrange
        var tag1 = Guid.NewGuid().ToString("N")[..8];
        var tag2 = Guid.NewGuid().ToString("N")[..8];
        var (_, shop1Id) = await RegisterShopOwnerWithShopAsync(tag1);
        var (_, shop2Id) = await RegisterShopOwnerWithShopAsync(tag2);

        SeedCategories(shop1Id, ($"AdminView1_{tag1}", false), ($"AdminDeleted_{tag1}", true));
        SeedCategories(shop2Id, ($"AdminView2_{tag2}", false));

        var adminToken = await GetAdminTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Category/GetAllCategory");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        // Act
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadFromJsonAsync<HttpResponse<List<CategoryResponse>>>();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.Contains(body.Data!, c => c.Name == $"AdminView1_{tag1}");
        Assert.Contains(body.Data!, c => c.Name == $"AdminView2_{tag2}");
        Assert.DoesNotContain(body.Data!, c => c.Name == $"AdminDeleted_{tag1}");
    }

    [Fact]
    public async Task AddCategory_WithoutToken_ReturnsUnauthorized()
    {
        // Arrange
        var request = new AddCategoryRequest { Name = "Snacks", Description = "Chips", ShopId = 1 };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Category/AddCategory", request);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AddCategory_AsCustomer_ReturnsForbidden()
    {
        // Arrange
        var customerToken = await GetCustomerTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/Category/AddCategory")
        {
            Content = JsonContent.Create(new AddCategoryRequest { Name = "Snacks", Description = "Chips", ShopId = 1 })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AddCategory_AsShopOwner_ForOwnShop_ReturnsCreated()
    {
        // Arrange
        var tag = Guid.NewGuid().ToString("N")[..8];
        var (ownerToken, shopId) = await RegisterShopOwnerWithShopAsync(tag);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/Category/AddCategory")
        {
            Content = JsonContent.Create(new AddCategoryRequest { Name = $"Cat_{tag}", Description = "Desc", ShopId = shopId })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        // Act
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadFromJsonAsync<HttpResponse<CategoryResponse>>();

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.Equal($"Cat_{tag}", body.Data!.Name);
    }

    [Fact]
    public async Task AddCategory_AsShopOwner_IgnoresOtherShopIdAndSavesToOwnShop()
    {
        // Arrange
        var tag1 = Guid.NewGuid().ToString("N")[..8];
        var tag2 = Guid.NewGuid().ToString("N")[..8];
        var (owner1Token, shop1Id) = await RegisterShopOwnerWithShopAsync(tag1);
        var (_, shop2Id) = await RegisterShopOwnerWithShopAsync(tag2);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/Category/AddCategory")
        {
            Content = JsonContent.Create(new AddCategoryRequest { Name = $"Safe_{tag1}", Description = "Desc", ShopId = shop2Id })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owner1Token);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Name == $"Safe_{tag1}");
        Assert.NotNull(saved);
        Assert.Equal(shop1Id, saved!.ShopId);
        Assert.NotEqual(shop2Id, saved.ShopId);
    }

    [Fact]
    public async Task AddCategory_WithInvalidRequest_ReturnsBadRequest()
    {
        // Arrange
        var adminToken = await GetAdminTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/Category/AddCategory")
        {
            Content = JsonContent.Create(new AddCategoryRequest { Name = "", Description = "Desc", ShopId = 0 })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_RapidBurstRequests_DebouncesEarlierRequestsAndProcessesLatest()
    {
        // Arrange
        var adminToken = await GetAdminTokenAsync();

        HttpRequestMessage BuildRequest()
        {
            var req = new HttpRequestMessage(HttpMethod.Get, "/api/Category/GetAllCategory");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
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
