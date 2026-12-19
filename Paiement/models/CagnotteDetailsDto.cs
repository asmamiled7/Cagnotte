namespace Paiement.models
{
    public class CagnotteDetailsDto
    {
        public int Id { get; set; }
        public string nom { get; set; }
        public DateTime DateCreation { get; set; }
        public ParticipantDto Proprietaire { get; set; }
        public DateTime DateLimite { get; set; }
        public decimal MontantMensuel { get; set; }
        public decimal MontantTotal { get; set; }
        public List<ParticipantDto> Participants { get; set; }
       
    }
}
