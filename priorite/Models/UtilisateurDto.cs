using System.Text.Json.Serialization;
namespace priorite.Models
{
    public class UtilisateurDto
    {
       
        public int utilisateurId { get; set; }
        [JsonPropertyName("nom")]
        public string nom { get; set; }
        [JsonPropertyName("prenom")]
        public string prénom { get; set; }
    }
}
