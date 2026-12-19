namespace Paiement.models
{
    public class Cagnotte
    {
        public int Id { get; set; }
        public string nom { get; set; }
        public double montant_mensuel { get; set; }
        public string RIB { get; set; }
        public DateTime date_creation { get; set; }
        public DateTime DateLimite { get; set; }
        public double montant_total { get; set; }
        public int ProprietaireId { get; set; }
        public Utilisateur Proprietaire { get; set; }

        public ICollection<Participant> Participant { get; set; } = new List<Participant>();
    }
}
