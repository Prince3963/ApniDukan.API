using System.Net;
using System.Net.Mail;
using ApniDukan.Application.IServices;
using Microsoft.Extensions.Configuration;

namespace ApniDukan.Infrastrcture.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;

        public EmailService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
        {
            var emailSettings = _configuration.GetSection("EmailSettings");
            var smtpHost = emailSettings["SmtpHost"] ?? "smtp.gmail.com";
            var smtpPort = int.TryParse(emailSettings["SmtpPort"], out var port) ? port : 587;
            var senderEmail = emailSettings["SenderEmail"];
            var appPassword = emailSettings["AppPassword"];
            var senderName = emailSettings["SenderName"] ?? "ApniDukan";

            if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(appPassword))
            {
                throw new InvalidOperationException("Email settings are not configured. Please set EmailSettings:SenderEmail and EmailSettings:AppPassword in appsettings.json.");
            }

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(senderEmail, appPassword)
            };

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(senderEmail, senderName),
                Subject = subject,
                Body = body,
                IsBodyHtml = true
            };
            mailMessage.To.Add(to);

            await client.SendMailAsync(mailMessage, cancellationToken);
        }

        public string CreateResetPasswordEmailBody(string email, string token)
        {
            var resetBaseUrl = _configuration["EmailSettings:ResetPasswordUrl"] ?? "http://localhost:3000/resetPassword";
            var separator = resetBaseUrl.Contains('?') ? "&" : "?";
            var resetLink = $"{resetBaseUrl}{separator}token={Uri.EscapeDataString(token)}";

            return $@"
        <h2>Password Reset Request</h2>
        <p>Dear {WebUtility.HtmlEncode(email)},</p>
        <p>We received a request to reset your password. Click the button below to reset your password:</p>
        <a href='{resetLink}' style='background-color: #007bff; color: white; padding: 10px 20px;
        text-decoration: none; border-radius: 5px; display: inline-block;'>Reset Password</a>
        <p>If you didn't request this, please ignore this email.</p>
        <p><b>Note:</b> This link will expire in 10 minutes.</p>
        <br>
        <p>Best Regards,<br><b>ApniDukan</b></p>";
        }
    }
}
