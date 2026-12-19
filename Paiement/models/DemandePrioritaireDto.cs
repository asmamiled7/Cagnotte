namespace Paiement.models
{
    public class DemandePrioritaireDto
    {
        public int Id { get; set; }
        public int UtilisateurId { get; set; }
        public int CagnotteId { get; set; }
        public string Description { get; set; }
        public DateTime DateSoumission { get; set; }
        public bool EstApprouvee { get; set; }
    }
    public class VoteDto
    {
        public int Id { get; set; }
        public int DemandeId { get; set; }
        public int UtilisateurId { get; set; }
        public bool EstAccepte { get; set; }
        public DateTime DateVote { get; set; }
    }

    public class FichierJointDto
    {
        public int Id { get; set; }
        public int DemandeId { get; set; }
        public string NomFichier { get; set; }
        public string TypeMime { get; set; }
        public string UrlAcces { get; set; }
        public DateTime DateAjout { get; set; }
    }
}
