namespace CagnotteBackEnd.Models
{
    public class CreateCagnotteRequest
    {
        public string Nom { get; set; }
        public double MontantMensuel { get; set; }
        public string RIB { get; set; }
        public int ProprietaireId { get; set; }
        public DateTime? PremiereDateLimite { get; set; } // Nullable pour choix facultatif
    }
}
