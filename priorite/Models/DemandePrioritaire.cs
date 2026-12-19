
namespace priorite.Models
{
    public class DemandePrioritaire
    {
        public int Id { get; set; }
        public int UtilisateurId { get; set; }
        public int CagnotteId { get; set; }
        public string Description { get; set; }
        public DateTime DateSoumission { get; set; } = DateTime.UtcNow;
        public ICollection<Vote> Votes { get; set; }
        public List<FichierJoint> FichierJoint { get; set; }

        public bool EstApprouvee { get; set; } = false;
       
    }
}
