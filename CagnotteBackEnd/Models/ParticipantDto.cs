namespace CagnotteBackEnd.Models
{
    public class ParticipantDto
    {
    
        public int Id { get; set; }
        public string Nom { get; set; }
        public string prenom { get; set; }
        public string Role { get; set; }
        // "Propriétaire" ou "Participant"
        public string StatutVirement { get; set; } // "Réussi" / "En attente"
        public bool EstEffectue { get; set; }
        public bool EstExclu { get; set; } // Ajouté
    }
}
