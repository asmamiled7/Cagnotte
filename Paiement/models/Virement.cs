using Paiement;

namespace Paiement.models
{
    public class Virement
    {
        public int Id { get; set; }
        public int UtilisateurId { get; set; }
        public int CagnotteId { get; set; }
        public string RIBEmetteur { get; set; }
        public string RIBDestinataire { get; set; }
        public double Montant { get; set; }
        public string Statut { get; set; }
        public DateTime DateVirement { get; set; } = DateTime.UtcNow;
        public string TypeVirement { get; set; }
    }
}


