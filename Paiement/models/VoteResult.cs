namespace Paiement.models
{
    public class VoteResult
    {
        public int DemandeId { get; set; }
        public int TotalVotes { get; set; }
        public int Acceptes { get; set; }
        public int Refuses { get; set; }
    }
}
