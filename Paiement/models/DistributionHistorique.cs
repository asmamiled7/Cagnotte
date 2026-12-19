using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace Paiement.models
{
    public class DistributionHistorique
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int CagnotteId { get; set; }

        [Required]
        public int BeneficiaireId { get; set; }

        [Required]
        public double Montant { get; set; }

        [Required]
        public DateTime DateDistribution { get; set; }
        public bool ParPriorite { get; set; }
    }
}
