using System.ComponentModel.DataAnnotations;

namespace utilisateur.models
{
    public class RegisterRequest
    {
        [Required]
        public string Nom { get; set; }
        [Required]
        public string Prenom { get; set; }
        [Required]
        [EmailAddress(ErrorMessage = "Le format de l'email est invalide.")]
        public string Email { get; set; }
        [Required]
        [MinLength(6)]
        public string? RIB { get; set; }
        [Required]
        [MinLength(6)]
        public string MotDePasse { get; set; }
        [Required]
        [Compare("MotDePasse", ErrorMessage = "Les mots de passe ne correspondent pas.")]
        public string ConfirmerMotDePasse { get; set; }
        public string Token { get; set; }
    }
}
