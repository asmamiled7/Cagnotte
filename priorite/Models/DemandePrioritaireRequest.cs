namespace priorite.Models
{
    public class DemandePrioritaireRequest
    {
        public int UtilisateurId { get; set; }
        public int CagnotteId { get; set; }
        public string Description { get; set; }
        public List<IFormFile> Files { get; set; }
    }
}
