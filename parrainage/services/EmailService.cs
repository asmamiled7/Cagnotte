using parrainage.interfaces;
using System.Net;
using System.Net.Mail;
namespace parrainage.services
{
    public class EmailService : IEmailService

    {
        private readonly IConfiguration _config;
        public EmailService(IConfiguration config)
        {
            _config = config;
        }

        public async Task SendInvitationEmail(string to, string subject, string body)
        {
            var smtp = new SmtpClient("smtp.gmail.com")
            {
                Port = 587,
                Credentials = new NetworkCredential("cagnotta13@gmail.com", "ruwq qwxi dcyj gtsg"),
                EnableSsl = true,
            };

            var mail = new MailMessage("cagnotta13@gmail.com", to, subject, body);
            mail.IsBodyHtml = true;
            await smtp.SendMailAsync(mail);
        }





    }
}

