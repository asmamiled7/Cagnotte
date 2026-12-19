namespace Paiement.models
{
    public class Participant
    {
        public int Id { get; set; }
        public int CagnotteId { get; set; }
        public int UtilisateurId { get; set; }
        public bool EstExclu { get; set; }
        public Cagnotte Cagnotte { get; set; }
        public Utilisateur Utilisateur { get; set; } // Propriété nécessaire
    }
}
