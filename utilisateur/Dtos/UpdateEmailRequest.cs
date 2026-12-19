using System.ComponentModel.DataAnnotations;

namespace utilisateur.Dtos
{
    public class UpdateEmailRequest
    {
        [EmailAddress(ErrorMessage = "Le format de l'email est invalide.")]
        public string NouvelEmail { get; set; }

    }
}
