namespace utilisateur.Dtos
{
    public class UpdatePasswordRequest
    {
        public int UtilisateurId { get; set; }
        public string AncienMotDePasse { get; set; } // sécurité
        public string NouveauMotDePasse { get; set; }
        public string ConfirmerMotDePasse { get; set; }
    }
}
