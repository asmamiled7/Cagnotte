using System.Text.Json.Serialization;

namespace Paiement.models
{
    public class DemandePrioritaireResponse
    {
        [JsonPropertyName("$values")]
        public List<DemandePrioritaireDto> Values { get; set; }
    }
}
