
namespace CagnotteBackEnd.Models
{
    public class Cagnotte
    {
        public int id { get; set; }
        public string nom { get; set; }
        public DateTime date_creation { get; set; }
        public double montant_mensuel { get; set; }
        public double montant_total { get; set; }
        public string RIB { get; set; }

        // Clé étrangère vers Utilisateur (propriétaire)
        public int ProprietaireId { get; set; }
        public utilisateur Proprietaire { get; set; }
        public ICollection<Participant> Participant { get; set; }
        public DateTime DateLimite { get; set; } // Champ pour la date limite initiale
        public DateTime? PremiereDateLimite { get; set; } // Stocke la première date limite choisie (facultatif)


    }
}
