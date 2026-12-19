namespace Paiement.models
{
    public class Distribution
    {
        
            public int Id { get; set; }
            public int CagnotteId { get; set; }
            public int BeneficiaireId { get; set; }
            public DateTime DateDistribution { get; set; }
            public double Montant { get; set; }
            public bool ParPriorite { get; set; }
     }
}
