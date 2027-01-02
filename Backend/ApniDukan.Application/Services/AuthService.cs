using System.Net;
using ApniDukan.Application.IRepos;
using ApniDukan.Application.IServices;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Auth;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace ApniDukan.Application.Services
{
    public class AuthService : IAuthService
    {
        private readonly IGenericRepo<Shop> shopOwnerRepo;
        private readonly IGenericRepo<User> userRepo;
        private readonly IGenericRepo<RefreshToken> refreshTokenRepo;
        private readonly IPasswordHasher<User> passwordHasher;
        private readonly IUnitOfWork unitOfWork;
        private readonly IValidator<ShopOwnerRegisterRequest> validator;
        private readonly IValidator<AdminRegisterRequest> adminValidator;
        private readonly IValidator<AdminLoginRequest> adminLoginValidator;
        private readonly IValidator<UserRegisterRequest> userRegisterValidator;
        private readonly IValidator<LoginRequest> loginValidator;
        private readonly IValidator<ForgotPasswordRequest> forgotPasswordValidator;
        private readonly IValidator<ResetPasswordRequest> resetPasswordValidator;
        private readonly IJwtTokenGenerator jwtTokenGenerator;
        private readonly IEmailService emailService;
        private readonly ILogger<AuthService> logger;

        public AuthService(
            IGenericRepo<Shop> shopOwnerRepo,
            IGenericRepo<User> userRepo,
            IGenericRepo<RefreshToken> refreshTokenRepo,
            IPasswordHasher<User> passwordHasher,
            IUnitOfWork unitOfWork,
            IValidator<ShopOwnerRegisterRequest> validator,
            IValidator<AdminRegisterRequest> adminValidator,
            IValidator<AdminLoginRequest> adminLoginValidator,
            IValidator<UserRegisterRequest> userRegisterValidator,
            IValidator<LoginRequest> loginValidator,
            IValidator<ForgotPasswordRequest> forgotPasswordValidator,
            IValidator<ResetPasswordRequest> resetPasswordValidator,
            IJwtTokenGenerator jwtTokenGenerator,
            IEmailService emailService,
            ILogger<AuthService> logger)
        {
            this.shopOwnerRepo = shopOwnerRepo;
            this.passwordHasher = passwordHasher;
            this.userRepo = userRepo;
            this.refreshTokenRepo = refreshTokenRepo;
            this.unitOfWork = unitOfWork;
            this.validator = validator;
            this.adminValidator = adminValidator;
            this.adminLoginValidator = adminLoginValidator;
            this.userRegisterValidator = userRegisterValidator;
            this.loginValidator = loginValidator;
            this.forgotPasswordValidator = forgotPasswordValidator;
            this.resetPasswordValidator = resetPasswordValidator;
            this.jwtTokenGenerator = jwtTokenGenerator;
            this.emailService = emailService;
            this.logger = logger;
        }

        public async Task<HttpResponse<AdminLoginResponse>> LoginAdmin(AdminLoginRequest request, CancellationToken cancellationToken = default)
        {
            try
            {

                // 1. Validate request
                var validationResult = await adminLoginValidator.ValidateAsync(request, cancellationToken);
                if (!validationResult.IsValid)
                {
                    var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                    return HttpResponse<AdminLoginResponse>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
                }

                // 2. Find user by email
                var user = await userRepo.GetAsync(u => u.Email == request.Email, cancellationToken);
                if (user == null)
                {
                    return HttpResponse<AdminLoginResponse>.FailureResponse("Invalid email or password.", (int)HttpStatusCode.BadRequest);
                }

                // 3. Verify user has Admin role
                if (user.Role != UserRole.Admin)
                {
                    return HttpResponse<AdminLoginResponse>.FailureResponse("Access denied. Admin role required.", (int)HttpStatusCode.Forbidden);
                }

                // 4. Check if user is active
                if (!user.IsActive)
                {
                    return HttpResponse<AdminLoginResponse>.FailureResponse("Account is deactivated. Please contact support.", (int)HttpStatusCode.Forbidden);
                }

                // 5. Verify password hash
                var passwordVerification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
                if (passwordVerification == PasswordVerificationResult.Failed)
                {
                    return HttpResponse<AdminLoginResponse>.FailureResponse("Invalid email or password.", (int)HttpStatusCode.BadRequest);
                }

                // 6. Generate JWT Token
                var (token, expiresAt) = jwtTokenGenerator.GenerateToken(user);

                // 7. Response DTO
                var responseData = new AdminLoginResponse
                {
                    UserId = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Role = user.Role.ToString(),
                    Token = token,
                    ExpiresAt = expiresAt
                };

                return HttpResponse<AdminLoginResponse>.SuccessResponse(responseData, "Admin logged in successfully.", (int)HttpStatusCode.OK);
            }
            catch (Exception ex)
            {
                // Log the exception (you can use a logging framework here)
                Console.WriteLine($"Error in LoginAdmin: {ex.Message}");
                return HttpResponse<AdminLoginResponse>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<HttpResponse<AdminRegisterResponse>> RegisterAdmin(AdminRegisterRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                // 1. Validate registration request
                var validationResult = await adminValidator.ValidateAsync(request, cancellationToken);
                if (!validationResult.IsValid)
                {
                    var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                    return HttpResponse<AdminRegisterResponse>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
                }

                // 2. Check whether email already exists
                var emailExist = await userRepo.AnyAsync(u => u.Email == request.Email, cancellationToken);
                if (emailExist)
                {
                    return HttpResponse<AdminRegisterResponse>.FailureResponse("Email is already registered.", (int)HttpStatusCode.BadRequest);
                }

                // 3. Create User entity with Admin role
                var user = new User
                {
                    Name = request.Name,
                    Email = request.Email,
                    PhoneNumber = request.PhoneNumber,
                    AlternativeNumber = request.AlternativeNumber,
                    CurrentAddress = request.CurrentAddress,
                    Role = UserRole.Admin,
                    IsActive = true
                };

                // 4. Hash password
                user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

                // 5. Save user
                var createdUser = await userRepo.AddAsync(user, cancellationToken);

                // 6. Generate JWT token
                var (token, expiresAt) = jwtTokenGenerator.GenerateToken(createdUser);

                // 7. Response DTO
                var responseData = new AdminRegisterResponse
                {
                    UserId = createdUser.Id,
                    Name = createdUser.Name,
                    Email = createdUser.Email,
                    Role = createdUser.Role.ToString(),
                    Token = token,
                    ExpiresAt = expiresAt
                };

                return HttpResponse<AdminRegisterResponse>.SuccessResponse(responseData, "Admin registered successfully.", (int)HttpStatusCode.Created);
            }
            catch (Exception ex)
            {
                // Log the exception (you can use a logging framework here)
                Console.WriteLine($"Error in RegisterAdmin: {ex.Message}");
                return HttpResponse<AdminRegisterResponse>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<HttpResponse<ShopOwnerRegisterResponse>> RegisterShopOwners(ShopOwnerRegisterRequest request, CancellationToken cancellationToken = default)
        {
            try
            {

                // 1. Validate registration request
                var validationResult = await validator.ValidateAsync(
                    request,
                    cancellationToken
                );

                if (!validationResult.IsValid)
                {
                    var errors = string.Join(
                        " | ",
                        validationResult.Errors.Select(e => e.ErrorMessage)
                    );

                    return HttpResponse<ShopOwnerRegisterResponse>
                        .FailureResponse(errors, (int)HttpStatusCode.BadRequest);
                }

                // 1. Check whether email already exists
                var emailExist = await userRepo.AnyAsync(u => u.Email == request.Email, cancellationToken);
                if (emailExist)
                {
                    return HttpResponse<ShopOwnerRegisterResponse>.FailureResponse("Email is already registered.", (int)HttpStatusCode.BadRequest);
                }

                // 2. Create User entity
                var user = new User
                {
                    Name = request.Name,
                    Email = request.Email,
                    PhoneNumber = request.PhoneNumber,
                    AlternativeNumber = request.AlternativeNumber,
                    PermanentAddress = request.PermanentAddress,
                    CurrentAddress = request.CurrentAddress,

                    Role = UserRole.ShopOwner,
                    IsActive = true
                };

                // 3. Hash password
                user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

                // 4. Save User and Shop inside transaction
                Shop? createdShop = null;

                await unitOfWork.ExecuteInTransactionAsync(async ct =>
                {
                    // Create User
                    var createdUser = await userRepo.AddAsync(user, ct);

                    //Create Shop
                    var shop = new Shop
                    {
                        Name = request.ShopName,
                        Description = request.ShopDescription,
                        ImageUrl = request.ShopImageUrl,
                        Address = request.ShopAddress,
                        PhoneNumber = request.PhoneNumber,

                        ShopOwnerId = createdUser.Id,
                        IsOpen = true,
                        IsActive = true
                    };

                    createdShop = await shopOwnerRepo.AddAsync(shop, ct);
                }, cancellationToken);

                // 5. Response DTO
                var responseData = new ShopOwnerRegisterResponse
                {
                    UserId = user.Id,
                    ShopId = createdShop!.Id,
                    OwnerName = user.Name,
                    ShopName = createdShop.Name,
                };

                // 6. Return success response
                return HttpResponse<ShopOwnerRegisterResponse>.SuccessResponse(responseData, "Shop owner registered successfully.", (int)HttpStatusCode.OK);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in RegisterShopOwners: {ex.Message}");
                return HttpResponse<ShopOwnerRegisterResponse>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<HttpResponse<UserRegisterResponse>> RegisterUser(UserRegisterRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                // 1. Validate request
                var validationResult = await userRegisterValidator.ValidateAsync(request, cancellationToken);
                if (!validationResult.IsValid)
                {
                    var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                    return HttpResponse<UserRegisterResponse>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
                }

                // 2. Check whether email already exists
                var emailExist = await userRepo.AnyAsync(u => u.Email == request.Email, cancellationToken);
                if (emailExist)
                {
                    return HttpResponse<UserRegisterResponse>.FailureResponse("Email is already registered.", (int)HttpStatusCode.BadRequest);
                }

                // 3. Create User entity with Customer role
                var user = new User
                {
                    Name = request.Name,
                    Email = request.Email,
                    PhoneNumber = request.PhoneNumber,
                    AlternativeNumber = request.AlternativeNumber,
                    CurrentAddress = request.CurrentAddress,
                    PermanentAddress = request.PermanentAddress,
                    Role = UserRole.Customer,
                    IsActive = true
                };

                // 4. Hash password
                user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

                // 5. Save user
                var createdUser = await userRepo.AddAsync(user, cancellationToken);

                // 6. Response DTO
                var responseData = new UserRegisterResponse
                {
                    UserId = createdUser.Id,
                    Name = createdUser.Name,
                    Email = createdUser.Email,
                    Role = createdUser.Role.ToString()
                };

                return HttpResponse<UserRegisterResponse>.SuccessResponse(responseData, "User registered successfully.", (int)HttpStatusCode.OK);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in RegisterUser: {ex.Message}");
                return HttpResponse<UserRegisterResponse>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<HttpResponse<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken = default)
        {
            try
            {

                // 1. Validate request
                var validationResult = await loginValidator.ValidateAsync(request, cancellationToken);
                if (!validationResult.IsValid)
                {
                    var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                    return HttpResponse<LoginResponse>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
                }

                // 2. Find user by email
                var user = await userRepo.GetAsync(u => u.Email == request.Email, cancellationToken);
                if (user == null)
                {
                    return HttpResponse<LoginResponse>.FailureResponse("Invalid email or password.", (int)HttpStatusCode.BadRequest);
                }

                // 3. Ensure user has a recognized role (Admin, ShopOwner, or Customer)
                if (user.Role != UserRole.Admin && user.Role != UserRole.ShopOwner && user.Role != UserRole.Customer)
                {
                    return HttpResponse<LoginResponse>.FailureResponse("Access denied. Invalid user role.", (int)HttpStatusCode.Forbidden);
                }

                // 4. Check if user is active
                if (!user.IsActive)
                {
                    return HttpResponse<LoginResponse>.FailureResponse("Account is deactivated. Please contact support.", (int)HttpStatusCode.Forbidden);
                }

                // 5. Verify password hash
                var passwordVerification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
                if (passwordVerification == PasswordVerificationResult.Failed)
                {
                    return HttpResponse<LoginResponse>.FailureResponse("Invalid email or password.", (int)HttpStatusCode.BadRequest);
                }

                // 6. Generate JWT token
                var (token, expiresAt) = jwtTokenGenerator.GenerateToken(user);

                // 7. Response DTO
                var responseData = new LoginResponse
                {
                    UserId = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Role = user.Role.ToString(),
                    Token = token,
                    ExpiresAt = expiresAt
                };

                return HttpResponse<LoginResponse>.SuccessResponse(responseData, $"{user.Role} logged in successfully.", (int)HttpStatusCode.OK);
            }
            catch (Exception ex)
            {
                // Log the exception (you can use a logging framework here)
                Console.WriteLine($"Error in Login: {ex.Message}");
                return HttpResponse<LoginResponse>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<HttpResponse<string>> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
        {
            try
            {

                // 1. Validate request
                var validationResult = await forgotPasswordValidator.ValidateAsync(request, cancellationToken);
                if (!validationResult.IsValid)
                {
                    var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                    return HttpResponse<string>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
                }

                // 2. Find user by email
                var user = await userRepo.GetAsync(u => u.Email == request.Email, cancellationToken);
                if (user == null)
                {
                    return HttpResponse<string>.FailureResponse("Email not found.", (int)HttpStatusCode.NotFound);
                }

                if (!user.IsActive)
                {
                    return HttpResponse<string>.FailureResponse("Account is deactivated. Please contact support.", (int)HttpStatusCode.Forbidden);
                }

                // 3. Generate URL-safe token and 10-minute expiration
                var token = Guid.NewGuid().ToString("N");
                user.ForgotPasswordToken = token;
                user.TokenExpirationTime = DateTime.UtcNow.AddMinutes(10);

                await userRepo.Update(user, cancellationToken);

                // 4. Send reset password email
                var subject = "Forgot Your Password - ApniDukan";
                var body = emailService.CreateResetPasswordEmailBody(user.Email, token);
                await emailService.SendEmailAsync(user.Email, subject, body, cancellationToken);
            logger.LogInformation("Password reset email sent to {Email}", user.Email);

                return HttpResponse<string>.SuccessResponse("1", "Forgot password link sent to your email.", (int)HttpStatusCode.OK);
            }
            catch (Exception ex)
            {
                // Log the exception (you can use a logging framework here)
                Console.WriteLine($"Error in ForgotPassword: {ex.Message}");
                return HttpResponse<string>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<HttpResponse<string>> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken = default)
        {
            try
            {

                // 1. Validate request
                var validationResult = await resetPasswordValidator.ValidateAsync(request, cancellationToken);
                if (!validationResult.IsValid)
                {
                    var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                    return HttpResponse<string>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
                }

                // 2. Find user by reset token
                var user = await userRepo.GetAsync(u => u.ForgotPasswordToken == request.Token, cancellationToken);
                if (user == null)
                {
                    return HttpResponse<string>.FailureResponse("Invalid token.", (int)HttpStatusCode.BadRequest);
                }

                // 3. Check token expiration
                if (user.TokenExpirationTime == null || DateTime.UtcNow > user.TokenExpirationTime)
                {
                    return HttpResponse<string>.FailureResponse("Token has expired.", (int)HttpStatusCode.BadRequest);
                }

                // 4. Hash new password and clear reset token
                user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
                user.ForgotPasswordToken = null;
                user.TokenExpirationTime = null;

                await userRepo.Update(user, cancellationToken);

                return HttpResponse<string>.SuccessResponse("1", "Password reset successfully.", (int)HttpStatusCode.OK);
            }
            catch (Exception ex)
            {
                // Log the exception (you can use a logging framework here)
                Console.WriteLine($"Error in ResetPassword: {ex.Message}");
                return HttpResponse<string>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<(string RawToken, DateTime ExpiresAt)> IssueRefreshTokenAsync(int userId, CancellationToken cancellationToken = default)
        {
            var rawToken = jwtTokenGenerator.GenerateRefreshToken();
            var tokenHash = jwtTokenGenerator.HashToken(rawToken);
            var expiresAt = DateTime.UtcNow.AddDays(7);

            var refreshToken = new RefreshToken
            {
                UserId = userId,
                TokenHash = tokenHash,
                ExpiresAt = expiresAt
            };

            await refreshTokenRepo.AddAsync(refreshToken, cancellationToken);
            return (rawToken, expiresAt);
        }

        public async Task<(HttpResponse<RefreshTokenResponse> Response, string? NewRawRefreshToken, DateTime? NewRefreshExpiresAt)> RefreshTokenAsync(
            string rawRefreshToken,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(rawRefreshToken))
            {
                return (HttpResponse<RefreshTokenResponse>.FailureResponse("Refresh token is missing.", (int)HttpStatusCode.Unauthorized), null, null);
            }

            var tokenHash = jwtTokenGenerator.HashToken(rawRefreshToken);
            var existingToken = await refreshTokenRepo.GetAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

            if (existingToken == null)
            {
                return (HttpResponse<RefreshTokenResponse>.FailureResponse("Invalid refresh token.", (int)HttpStatusCode.Unauthorized), null, null);
            }

            // Reuse detection: if a revoked token is presented, revoke all active tokens for this user
            if (existingToken.IsRevoked)
            {
                logger.LogWarning("Revoked refresh token reuse detected for User {UserId}. Revoking all active tokens.", existingToken.UserId);
                var allUserTokens = (await refreshTokenRepo.GetAllAsync(cancellationToken))
                    .Where(rt => rt.UserId == existingToken.UserId && rt.RevokedAt == null)
                    .ToList();

                foreach (var token in allUserTokens)
                {
                    token.RevokedAt = DateTime.UtcNow;
                    token.UpdatedAt = DateTime.UtcNow;
                    await refreshTokenRepo.Update(token, cancellationToken);
                }

                return (HttpResponse<RefreshTokenResponse>.FailureResponse("Refresh token has been revoked. Please log in again.", (int)HttpStatusCode.Unauthorized), null, null);
            }

            if (existingToken.IsExpired)
            {
                return (HttpResponse<RefreshTokenResponse>.FailureResponse("Refresh token has expired. Please log in again.", (int)HttpStatusCode.Unauthorized), null, null);
            }

            var user = await userRepo.GetByIdAsync(existingToken.UserId, cancellationToken);
            if (user == null || !user.IsActive)
            {
                return (HttpResponse<RefreshTokenResponse>.FailureResponse("User account is inactive or not found.", (int)HttpStatusCode.Unauthorized), null, null);
            }

            // Rotate refresh token
            var newRawRefreshToken = jwtTokenGenerator.GenerateRefreshToken();
            var newTokenHash = jwtTokenGenerator.HashToken(newRawRefreshToken);
            var newRefreshExpiresAt = DateTime.UtcNow.AddDays(7);

            existingToken.RevokedAt = DateTime.UtcNow;
            existingToken.ReplacedByTokenHash = newTokenHash;
            existingToken.UpdatedAt = DateTime.UtcNow;
            await refreshTokenRepo.Update(existingToken, cancellationToken);

            await refreshTokenRepo.AddAsync(new RefreshToken
            {
                UserId = user.Id,
                TokenHash = newTokenHash,
                ExpiresAt = newRefreshExpiresAt
            }, cancellationToken);

            var (accessToken, accessExpiresAt) = jwtTokenGenerator.GenerateToken(user);

            var responseData = new RefreshTokenResponse
            {
                Token = accessToken,
                ExpiresAt = accessExpiresAt
            };

            return (HttpResponse<RefreshTokenResponse>.SuccessResponse(responseData, "Token refreshed successfully.", (int)HttpStatusCode.OK), newRawRefreshToken, newRefreshExpiresAt);
        }

        public async Task<HttpResponse<string>> RevokeRefreshTokenAsync(string rawRefreshToken, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(rawRefreshToken))
            {
                return HttpResponse<string>.SuccessResponse("1", "Logged out successfully.", (int)HttpStatusCode.OK);
            }

            var tokenHash = jwtTokenGenerator.HashToken(rawRefreshToken);
            var existingToken = await refreshTokenRepo.GetAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

            if (existingToken != null && !existingToken.IsRevoked)
            {
                existingToken.RevokedAt = DateTime.UtcNow;
                existingToken.UpdatedAt = DateTime.UtcNow;
                await refreshTokenRepo.Update(existingToken, cancellationToken);
            }

            return HttpResponse<string>.SuccessResponse("1", "Logged out successfully.", (int)HttpStatusCode.OK);
        }
    }
}
