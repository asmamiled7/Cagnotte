namespace CagnotteBackEnd.Models
{
    public class CagnotteDto
    {
        public int Id { get; set; }
        public string Nom { get; set; }
        public double MontantMensuel { get; set; }
        public double MontantTotal { get; set; }
        public DateTime DateCreation { get; set; }
        public List<ParticipantDto> Participants { get; set; }
        public ParticipantDto Proprietaire { get; set; }
        public DateTime DateLimite { get; set; } // Champ pour la date limite initiale
        public DateTime? PremiereDateLimite { get; set; } // Stocke la première date limite choisie (facultatif)
    }


}


