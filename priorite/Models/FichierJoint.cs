namespace priorite.Models
{
    public class FichierJoint
    {
        public int Id { get; set; }
        public int DemandeId { get; set; }
        public DemandePrioritaire Demande { get; set; }

        public string NomFichier { get; set; }
        public string TypeMime { get; set; }
        public string UrlAcces { get; set; }
        public DateTime DateAjout { get; set; }
    }
}
