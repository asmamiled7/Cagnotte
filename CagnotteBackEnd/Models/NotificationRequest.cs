namespace CagnotteBackEnd.Models
{
    public class NotificationRequest
    {
        public int CagnotteId { get; set; }
        public IEnumerable<int> UtilisateurIds { get; set; }
        public string Type { get; set; }
        public string Message { get; set; }
    }
}
