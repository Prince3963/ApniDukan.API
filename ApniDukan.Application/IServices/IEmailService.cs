namespace ApniDukan.Application.IServices
{
    public interface IEmailService
    {
        Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
        string CreateResetPasswordEmailBody(string email, string token);
    }
}
