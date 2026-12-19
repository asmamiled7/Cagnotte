namespace priorite.Models
{
    public class VoteRequest
    {
        public int DemandeId { get; set; }
        public int UtilisateurId { get; set; }
        public bool EstAccepte { get; set; }
    }
}
