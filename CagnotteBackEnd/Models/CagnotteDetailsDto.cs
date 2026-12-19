namespace CagnotteBackEnd.Models
{
    public class CagnotteDetailsDto
    {
        public int Id { get; set; }
        public string nom { get; set; }
        public DateTime DateCreation { get; set; }
        public DateTime DateLimite { get; set; } // ajouter
        public double MontantMensuel { get; set; } // ajouter
        public double MontantTotal { get; set; } // ajouter
        public ParticipantDto Proprietaire { get; set; }

        public List<ParticipantDto> Participants { get; set; }
       
    }
}
