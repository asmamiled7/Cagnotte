using System.Text.Json.Serialization;
namespace Paiement.models
{
    public class UtilisateurDto
    {
        public int Id { get; set; }
        [JsonPropertyName("nom")]
        public string Nom { get; set; }
        [JsonPropertyName("prenom")]
        public string prenom { get; set; }
        public string RIB { get; set; }
        public int utilisateurId { get; set; }
    }
}
