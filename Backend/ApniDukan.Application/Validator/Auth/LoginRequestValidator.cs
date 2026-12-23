using ApniDukan.Domain.DTOs.Auth;
using FluentValidation;

namespace ApniDukan.Application.Validator.Auth
{
    /// <summary>
    /// Shared login validator for User and ShopOwner roles.
    /// </summary>
    public class LoginRequestValidator : AbstractValidator<LoginRequest>
    {
        public LoginRequestValidator()
        {
            RuleFor(x => x.Email)
                .NotEmpty().WithMessage("Email is required.")
                .EmailAddress().WithMessage("Please enter a valid email address.");

            RuleFor(x => x.Password)
                .NotEmpty().WithMessage("Password is required.");
        }
    }
}
