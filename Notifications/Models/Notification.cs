using Microsoft.EntityFrameworkCore;
using System;

namespace Notifications.Models
{
    public class Notification
    {
        public int Id { get; set; }
        public int UtilisateurId { get; set; }
        public int CagnotteId { get; set; } // Ajouté
        public string Type { get; set; } = string.Empty; // Ajouté
        public string Message { get; set; } = string.Empty;
        public DateTime DateEnvoi { get; set; } // Supprimé l'initialisation par défaut
        public bool EstLue { get; set; } = false;
    }
}
