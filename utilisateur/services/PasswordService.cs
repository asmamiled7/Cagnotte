namespace utilisateur.services
{
    public class PasswordService
    {
        public PasswordService() {
            Console.WriteLine("PasswordResetEmailService instancié sans dépendances");
        }
        public Task SendEmailAsync(string toEmail, string subject, string body)
        {
            Console.WriteLine("Méthode SendEmailAsync appelée");
            return Task.CompletedTask;
        }
    }
}
