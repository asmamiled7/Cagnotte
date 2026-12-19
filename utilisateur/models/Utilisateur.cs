using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations.Schema;
namespace utilisateur.models
{
    public class Utilisateur 
    {
        public int utilisateurId {  get; set; }
        public string nom { get; set; } 
        public string prénom {  get; set; }
        public string email { get; set; }
        public string? RIB { get; set; }
        public string mot_de_passe { get; set; }

        [NotMapped]
        public bool MotDePasseOublie { get; set; } = false;

    }
}
