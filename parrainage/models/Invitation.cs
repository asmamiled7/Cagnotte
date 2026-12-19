
namespace parrainage.models
{
    public class Invitation
    {
        public int Id { get; set; }
        public string Token { get; set; }  // code d'invitation unique
        public int CagnotteId { get; set; }
        public int ParrainId { get; set; }
        public string EmailInvite { get; set; }
        public bool EstUtilise { get; set; }
        public DateTime DateExpiration { get; set; }
        public DateTime DateCreation { get; set; } = DateTime.UtcNow; // <-- ajout


    }
}
