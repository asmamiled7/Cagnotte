namespace priorite.Models
{
    public class CagnotteDetailsDto
    {
        public int Id { get; set; }
        public string nom {  get; set; }
        public ParticipantDto Proprietaire { get; set; }
        public List<ParticipantDto> Participants { get; set; }
    }
    public class ParticipantDto
    {
        public int Id { get; set; }
        public string Nom { get; set; }
    }
}
