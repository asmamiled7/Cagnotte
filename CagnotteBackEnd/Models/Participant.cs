using CagnotteBackEnd.Models;
namespace CagnotteBackEnd.Models
{
    public class Participant
    {
        public int ParticipantId { get; set; }
        public string? nom { get; set; }

        // Clé étrangère vers Utilisateur
        public int UtilisateurId { get; set; }
        public utilisateur Utilisateur { get; set; }
        public DateTime DateParticipation { get; set; } = DateTime.Now;
        public string role { get; set; }

        // Clé étrangère vers Cagnotte
        public int CagnotteId { get; set; }
        public Cagnotte Cagnotte { get; set; }

        public bool EstExclu { get; set; } = false;

    }
}
