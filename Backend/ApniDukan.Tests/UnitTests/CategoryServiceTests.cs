using System.Linq.Expressions;
using System.Net;
using System.Security.Claims;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.Services;
using ApniDukan.Domain.DTOs.Category;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;

namespace ApniDukan.Tests.UnitTests;

public class CategoryServiceTests
{
    private static CategoryService CreateService(
        List<Category> categories,
        List<Shop> shops,
        ClaimsPrincipal? user)
    {
        var categoryRepo = new InMemoryGenericRepo<Category>(categories);
        var shopRepo = new InMemoryGenericRepo<Shop>(shops);
        var validator = new DummyAddCategoryValidator();
        var httpContextAccessor = new HttpContextAccessor
        {
            HttpContext = user == null ? null : new DefaultHttpContext { User = user }
        };

        return new CategoryService(categoryRepo, validator, shopRepo, httpContextAccessor);
    }

    private static ClaimsPrincipal CreatePrincipal(int? userId, string? role, bool isAuthenticated = true)
    {
        var claims = new List<Claim>();
        if (userId.HasValue)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()));
        }
        if (!string.IsNullOrWhiteSpace(role))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var identity = isAuthenticated
            ? new ClaimsIdentity(claims, "TestAuth")
            : new ClaimsIdentity(claims);

        return new ClaimsPrincipal(identity);
    }

    private static (List<Shop> Shops, List<Category> Categories) CreateSampleData()
    {
        var shops = new List<Shop>
        {
            new()
            {
                Id = 10,
                Name = "Owner1 Shop",
                Description = "Shop 1",
                Address = "Addr 1",
                PhoneNumber = "9876543210",
                ShopOwnerId = 1,
                IsDeleted = false
            },
            new()
            {
                Id = 20,
                Name = "Owner2 Shop",
                Description = "Shop 2",
                Address = "Addr 2",
                PhoneNumber = "9876543211",
                ShopOwnerId = 2,
                IsDeleted = false
            },
            new()
            {
                Id = 30,
                Name = "Deleted Shop",
                Description = "Shop 3",
                Address = "Addr 3",
                PhoneNumber = "9876543212",
                ShopOwnerId = 3,
                IsDeleted = true
            }
        };

        var categories = new List<Category>
        {
            new() { Id = 1, Name = "Groceries", Description = "Fresh groceries", ShopId = 10, IsDeleted = false },
            new() { Id = 2, Name = "Dairy", Description = "Milk and cheese", ShopId = 10, IsDeleted = false },
            new() { Id = 3, Name = "Old Category", Description = "Deleted", ShopId = 10, IsDeleted = true },
            new() { Id = 4, Name = "Electronics", Description = "Gadgets", ShopId = 20, IsDeleted = false }
        };

        return (shops, categories);
    }

    [Fact]
    public async Task GetAllCategory_UnauthenticatedUser_ReturnsUnauthorized()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(1, nameof(UserRole.ShopOwner), isAuthenticated: false));

        // Act
        var result = await service.GetAllCategory(null, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Unauthorized, result.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_MissingUserIdClaim_ReturnsUnauthorized()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(null, nameof(UserRole.ShopOwner)));

        // Act
        var result = await service.GetAllCategory(null, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Unauthorized, result.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_UnsupportedRole_ReturnsForbidden()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(10, "Guest"));

        // Act
        var result = await service.GetAllCategory(null, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_ShopOwner_ReturnsOnlyOwnShopCategories()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(1, nameof(UserRole.ShopOwner)));

        // Act
        var result = await service.GetAllCategory(null, CancellationToken.None);

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.NotNull(result.Data);
        Assert.Equal(2, result.Data!.Count);
        Assert.Contains(result.Data, c => c.Name == "Groceries");
        Assert.Contains(result.Data, c => c.Name == "Dairy");
        Assert.DoesNotContain(result.Data, c => c.Name == "Electronics");
        Assert.DoesNotContain(result.Data, c => c.Name == "Old Category");
    }

    [Fact]
    public async Task GetAllCategory_ShopOwner_PassingShopId_ReturnsForbidden()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(1, nameof(UserRole.ShopOwner)));

        // Act
        var result = await service.GetAllCategory(20, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_ShopOwner_WithoutOwnedShop_ReturnsNotFound()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(99, nameof(UserRole.ShopOwner)));

        // Act
        var result = await service.GetAllCategory(null, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.NotFound, result.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_ShopOwner_WithNoActiveCategories_ReturnsEmptyList()
    {
        // Arrange
        var (shops, _) = CreateSampleData();
        var service = CreateService(new List<Category>(), shops, CreatePrincipal(1, nameof(UserRole.ShopOwner)));

        // Act
        var result = await service.GetAllCategory(null, CancellationToken.None);

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.NotNull(result.Data);
        Assert.Empty(result.Data!);
    }

    [Fact]
    public async Task GetAllCategory_Customer_WithValidShopId_ReturnsRequestedShopCategories()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(5, nameof(UserRole.Customer)));

        // Act
        var result = await service.GetAllCategory(20, CancellationToken.None);

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.NotNull(result.Data);
        Assert.Single(result.Data!);
        Assert.Equal("Electronics", result.Data![0].Name);
        Assert.Equal("Gadgets", result.Data![0].Description);
    }

    [Fact]
    public async Task GetAllCategory_Customer_WithMissingShopId_ReturnsBadRequest()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(5, nameof(UserRole.Customer)));

        // Act
        var result = await service.GetAllCategory(null, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.BadRequest, result.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task GetAllCategory_Customer_WithInvalidShopId_ReturnsBadRequest(int invalidShopId)
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(5, nameof(UserRole.Customer)));

        // Act
        var result = await service.GetAllCategory(invalidShopId, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.BadRequest, result.StatusCode);
    }

    [Theory]
    [InlineData(999)]
    [InlineData(30)] // Soft-deleted shop
    public async Task GetAllCategory_Customer_WithNonExistentOrDeletedShop_ReturnsNotFound(int shopId)
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(5, nameof(UserRole.Customer)));

        // Act
        var result = await service.GetAllCategory(shopId, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.NotFound, result.StatusCode);
    }

    [Fact]
    public async Task GetAllCategory_Admin_WithoutShopId_ReturnsAllNonDeletedCategoriesAcrossAllShops()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(100, nameof(UserRole.Admin)));

        // Act
        var result = await service.GetAllCategory(null, CancellationToken.None);

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.NotNull(result.Data);
        Assert.Equal(3, result.Data!.Count);
        Assert.Contains(result.Data, c => c.Name == "Groceries");
        Assert.Contains(result.Data, c => c.Name == "Dairy");
        Assert.Contains(result.Data, c => c.Name == "Electronics");
        Assert.DoesNotContain(result.Data, c => c.Name == "Old Category");
    }

    [Fact]
    public async Task GetAllCategory_Admin_WithValidShopId_ReturnsRequestedShopCategories()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(100, nameof(UserRole.Admin)));

        // Act
        var result = await service.GetAllCategory(20, CancellationToken.None);

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.OK, result.StatusCode);
        Assert.NotNull(result.Data);
        Assert.Single(result.Data!);
        Assert.Equal("Electronics", result.Data![0].Name);
    }

    [Fact]
    public async Task GetAllCategory_Admin_WithInvalidShopId_ReturnsBadRequest()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(100, nameof(UserRole.Admin)));

        // Act
        var result = await service.GetAllCategory(0, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.BadRequest, result.StatusCode);
    }

    [Fact]
    public async Task AddCategory_AsShopOwner_ForOwnShop_ReturnsCreatedAndPersists()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(1, nameof(UserRole.ShopOwner)));
        var request = new AddCategoryRequest { Name = "Beverages", Description = "Cold drinks", ShopId = 10 };

        // Act
        var result = await service.AddCategory(request, CancellationToken.None);

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.Created, result.StatusCode);
        Assert.NotNull(result.Data);
        Assert.Equal("Beverages", result.Data!.Name);
        Assert.Contains(categories, c => c.Name == "Beverages" && c.ShopId == 10);
    }

    [Fact]
    public async Task AddCategory_AsShopOwner_IgnoresRequestedShopIdAndUsesOwnShop()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(1, nameof(UserRole.ShopOwner)));
        var request = new AddCategoryRequest { Name = "OwnOnlyCat", Description = "Desc", ShopId = 20 };

        // Act
        var result = await service.AddCategory(request, CancellationToken.None);

        // Assert
        Assert.True(result.Success);
        Assert.Equal((int)HttpStatusCode.Created, result.StatusCode);
        Assert.Contains(categories, c => c.Name == "OwnOnlyCat" && c.ShopId == 10);
        Assert.DoesNotContain(categories, c => c.Name == "OwnOnlyCat" && c.ShopId == 20);
    }

    [Fact]
    public async Task AddCategory_Admin_WithoutShopId_ReturnsBadRequest()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(100, nameof(UserRole.Admin)));
        var request = new AddCategoryRequest { Name = "Snacks", Description = "Chips", ShopId = null };

        // Act
        var result = await service.AddCategory(request, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.BadRequest, result.StatusCode);
    }

    [Fact]
    public async Task AddCategory_UnauthenticatedUser_ReturnsUnauthorized()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(1, nameof(UserRole.ShopOwner), isAuthenticated: false));
        var request = new AddCategoryRequest { Name = "Snacks", Description = "Chips", ShopId = 10 };

        // Act
        var result = await service.AddCategory(request, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.Unauthorized, result.StatusCode);
    }

    [Fact]
    public async Task AddCategory_ShopOwner_WithoutOwnedShop_ReturnsNotFound()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(99, nameof(UserRole.ShopOwner)));
        var request = new AddCategoryRequest { Name = "Snacks", Description = "Chips" };

        // Act
        var result = await service.AddCategory(request, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.NotFound, result.StatusCode);
    }

    [Fact]
    public async Task AddCategory_WithNonExistentShop_ReturnsNotFound()
    {
        // Arrange
        var (shops, categories) = CreateSampleData();
        var service = CreateService(categories, shops, CreatePrincipal(100, nameof(UserRole.Admin)));
        var request = new AddCategoryRequest { Name = "Snacks", Description = "Chips", ShopId = 999 };

        // Act
        var result = await service.AddCategory(request, CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal((int)HttpStatusCode.NotFound, result.StatusCode);
    }

    private sealed class InMemoryGenericRepo<T> : IGenericRepo<T> where T : GenericEntity
    {
        private readonly List<T> _items;

        public InMemoryGenericRepo(List<T> items) => _items = items;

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
            _items.Add(entity);
            return Task.FromResult(entity);
        }

        public Task<T> Update(T entity, CancellationToken cancellationToken = default)
            => Task.FromResult(entity);

        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = _items.FirstOrDefault(e => e.Id == id);
            if (entity == null || entity.IsDeleted) return Task.FromResult(false);
            entity.IsDeleted = true;
            return Task.FromResult(true);
        }

        public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.AsQueryable().Any(predicate));
    }

    private sealed class DummyAddCategoryValidator : AbstractValidator<AddCategoryRequest>
    {
        public override Task<ValidationResult> ValidateAsync(ValidationContext<AddCategoryRequest> context, CancellationToken cancellation = default)
            => Task.FromResult(new ValidationResult());
    }
}
