namespace parrainage.interfaces
{
    public interface IEmailService
    {
        Task SendInvitationEmail(string to, string subject, string body);

    }
}
