
using System.Net.Mail;
using System.Net;

namespace utilisateur.services
{
    public class PasswordResetEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<PasswordResetEmailService> _logger;


        public PasswordResetEmailService(IConfiguration configuration, ILogger<PasswordResetEmailService> logger)
        {
            _configuration = configuration;
            Console.WriteLine("PasswordResetEmailService instancié avec succès");
            _logger = logger;
        }

        public async Task SendPasswordResetEmailAsync(string toEmail, string resetLink)
        {
            var subject = "Réinitialisation du mot de passe";
            var body = $"<p>Pour réinitialiser votre mot de passe, cliquez <a href=\"{resetLink}\">ici</a>.</p>";

            await SendEmailAsync(toEmail, subject, body);
        }

        public async Task SendEmailAsync(string toEmail, string subject, string body)
        {
            var smtpClient = new SmtpClient("smtp.gmail.com")
            {
                Port = 587,
                Credentials = new NetworkCredential(
                    _configuration["EmailSettings:Username"],
                    _configuration["EmailSettings:Password"]
                ),
                EnableSsl = true,
            };

            var mailMessage = new MailMessage
            {
                From = new MailAddress(_configuration["EmailSettings:Username"]),
                Subject = subject,
                Body = body,
                IsBodyHtml = true,
            };
            mailMessage.To.Add(toEmail);

            await smtpClient.SendMailAsync(mailMessage);
        }
    }
}
