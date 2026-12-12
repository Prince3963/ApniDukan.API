using System.Net;
using ApniDukan.Application.IRepos;
using ApniDukan.Application.IServices;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.ServiceResponse;
using ApniDukan.Domain.DTOs.Auth;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace ApniDukan.Application.Services
{
    public class AuthService : IAuthService
    {
        private readonly IGenericRepo<Shop> shopOwnerRepo;
        private readonly IGenericRepo<User> userRepo;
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

        public AuthService(
            IGenericRepo<Shop> shopOwnerRepo,
            IGenericRepo<User> userRepo,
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
            IEmailService emailService)
        {
            this.shopOwnerRepo = shopOwnerRepo;
            this.passwordHasher = passwordHasher;
            this.userRepo = userRepo;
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
        }

        public async Task<ServiceResponse<AdminLoginResponse>> LoginAdmin(AdminLoginRequest request, CancellationToken cancellationToken = default)
        {
            // 1. Validate request
            var validationResult = await adminLoginValidator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                return ServiceResponse<AdminLoginResponse>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
            }

            // 2. Find user by email
            var user = await userRepo.GetAsync(u => u.Email == request.Email, cancellationToken);
            if (user == null)
            {
                return ServiceResponse<AdminLoginResponse>.FailureResponse("Invalid email or password.", (int)HttpStatusCode.BadRequest);
            }

            // 3. Verify user has Admin role
            if (user.Role != UserRole.Admin)
            {
                return ServiceResponse<AdminLoginResponse>.FailureResponse("Access denied. Admin role required.", (int)HttpStatusCode.Forbidden);
            }

            // 4. Check if user is active
            if (!user.IsActive)
            {
                return ServiceResponse<AdminLoginResponse>.FailureResponse("Account is deactivated. Please contact support.", (int)HttpStatusCode.Forbidden);
            }

            // 5. Verify password hash
            var passwordVerification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
            if (passwordVerification == PasswordVerificationResult.Failed)
            {
                return ServiceResponse<AdminLoginResponse>.FailureResponse("Invalid email or password.", (int)HttpStatusCode.BadRequest);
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

            return ServiceResponse<AdminLoginResponse>.SuccessResponse(responseData, "Admin logged in successfully.", (int)HttpStatusCode.OK);
        }

        public async Task<ServiceResponse<AdminRegisterResponse>> RegisterAdmin(AdminRegisterRequest request, CancellationToken cancellationToken = default)
        {
            // 1. Validate registration request
            var validationResult = await adminValidator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                return ServiceResponse<AdminRegisterResponse>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
            }

            // 2. Check whether email already exists
            var emailExist = await userRepo.AnyAsync(u => u.Email == request.Email, cancellationToken);
            if (emailExist)
            {
                return ServiceResponse<AdminRegisterResponse>.FailureResponse("Email is already registered.", (int)HttpStatusCode.BadRequest);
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

            return ServiceResponse<AdminRegisterResponse>.SuccessResponse(responseData, "Admin registered successfully.", (int)HttpStatusCode.Created);
        }

        public async Task<ServiceResponse<ShopOwnerRegisterResponse>> RegisterShopOwners(ShopOwnerRegisterRequest request, CancellationToken cancellationToken = default)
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

                return ServiceResponse<ShopOwnerRegisterResponse>
                    .FailureResponse(errors, (int)HttpStatusCode.BadRequest);
            }

            // 1. Check whether email already exists
            var emailExist = await userRepo.AnyAsync(u => u.Email == request.Email, cancellationToken);
            if (emailExist)
            {
                return ServiceResponse<ShopOwnerRegisterResponse>.FailureResponse("Email is already registered.", (int)HttpStatusCode.BadRequest);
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
            return ServiceResponse<ShopOwnerRegisterResponse>.SuccessResponse(responseData, "Shop owner registered successfully.", (int)HttpStatusCode.OK);
        }

        public async Task<ServiceResponse<UserRegisterResponse>> RegisterUser(UserRegisterRequest request, CancellationToken cancellationToken = default)
        {
            // 1. Validate request
            var validationResult = await userRegisterValidator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                return ServiceResponse<UserRegisterResponse>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
            }

            // 2. Check whether email already exists
            var emailExist = await userRepo.AnyAsync(u => u.Email == request.Email, cancellationToken);
            if (emailExist)
            {
                return ServiceResponse<UserRegisterResponse>.FailureResponse("Email is already registered.", (int)HttpStatusCode.BadRequest);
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

            return ServiceResponse<UserRegisterResponse>.SuccessResponse(responseData, "User registered successfully.", (int)HttpStatusCode.OK);
        }

        public async Task<ServiceResponse<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken = default)
        {
            // 1. Validate request
            var validationResult = await loginValidator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                return ServiceResponse<LoginResponse>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
            }

            // 2. Find user by email
            var user = await userRepo.GetAsync(u => u.Email == request.Email, cancellationToken);
            if (user == null)
            {
                return ServiceResponse<LoginResponse>.FailureResponse("Invalid email or password.", (int)HttpStatusCode.BadRequest);
            }

            // 3. Only allow Customer and ShopOwner roles via this endpoint
            if (user.Role != UserRole.Customer && user.Role != UserRole.ShopOwner)
            {
                return ServiceResponse<LoginResponse>.FailureResponse("Access denied. Use the admin login endpoint.", (int)HttpStatusCode.Forbidden);
            }

            // 4. Check if user is active
            if (!user.IsActive)
            {
                return ServiceResponse<LoginResponse>.FailureResponse("Account is deactivated. Please contact support.", (int)HttpStatusCode.Forbidden);
            }

            // 5. Verify password hash
            var passwordVerification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
            if (passwordVerification == PasswordVerificationResult.Failed)
            {
                return ServiceResponse<LoginResponse>.FailureResponse("Invalid email or password.", (int)HttpStatusCode.BadRequest);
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

            return ServiceResponse<LoginResponse>.SuccessResponse(responseData, $"{user.Role} logged in successfully.", (int)HttpStatusCode.OK);
        }

        public async Task<ServiceResponse<string>> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
        {
            // 1. Validate request
            var validationResult = await forgotPasswordValidator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                return ServiceResponse<string>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
            }

            // 2. Find user by email
            var user = await userRepo.GetAsync(u => u.Email == request.Email, cancellationToken);
            if (user == null)
            {
                return ServiceResponse<string>.FailureResponse("Email not found.", (int)HttpStatusCode.NotFound);
            }

            if (!user.IsActive)
            {
                return ServiceResponse<string>.FailureResponse("Account is deactivated. Please contact support.", (int)HttpStatusCode.Forbidden);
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

            return ServiceResponse<string>.SuccessResponse("1", "Forgot password link sent to your email.", (int)HttpStatusCode.OK);
        }

        public async Task<ServiceResponse<string>> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken = default)
        {
            // 1. Validate request
            var validationResult = await resetPasswordValidator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                return ServiceResponse<string>.FailureResponse(errors, (int)HttpStatusCode.BadRequest);
            }

            // 2. Find user by reset token
            var user = await userRepo.GetAsync(u => u.ForgotPasswordToken == request.Token, cancellationToken);
            if (user == null)
            {
                return ServiceResponse<string>.FailureResponse("Invalid token.", (int)HttpStatusCode.BadRequest);
            }

            // 3. Check token expiration
            if (user.TokenExpirationTime == null || DateTime.UtcNow > user.TokenExpirationTime)
            {
                return ServiceResponse<string>.FailureResponse("Token has expired.", (int)HttpStatusCode.BadRequest);
            }

            // 4. Hash new password and clear reset token
            user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
            user.ForgotPasswordToken = null;
            user.TokenExpirationTime = null;

            await userRepo.Update(user, cancellationToken);

            return ServiceResponse<string>.SuccessResponse("1", "Password reset successfully.", (int)HttpStatusCode.OK);
        }
    }
}
