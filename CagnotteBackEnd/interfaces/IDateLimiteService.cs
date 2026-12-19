namespace CagnotteBackEnd.interfaces
{
    public interface IDateLimiteService
    {
       
        DateTime CalculerDateLimite(DateTime dateCreation, int mois, int annee, DateTime? premiereDateLimite = null);
    }
}
