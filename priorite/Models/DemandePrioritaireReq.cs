namespace priorite.Models
{
    public class DemandePrioritaireReq
    {
        public string Description { get; set; }
        public List<IFormFile> Files { get; set; }
    }
}
