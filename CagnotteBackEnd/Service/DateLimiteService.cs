using CagnotteBackEnd.Controllers;
using CagnotteBackEnd.interfaces;

namespace CagnotteBackEnd.Service
{
    public class DateLimiteService : IDateLimiteService
    {
        private readonly ILogger<DateLimiteService> _logger;

        public DateLimiteService(ILogger<DateLimiteService> logger)
        {
            _logger = logger;
        }
        public DateTime CalculerDateLimite(DateTime dateCreation, int moisDemande, int anneeDemande, DateTime? premiereDateLimite = null)
        {
            _logger.LogInformation($"CalculerDateLimite - dateCreation: {dateCreation}, moisDemande: {moisDemande}, anneeDemande: {anneeDemande}, premiereDateLimite: {premiereDateLimite}");
            int moisCreation = dateCreation.Month;
            int anneeCreation = dateCreation.Year;

            // Si monthIndex = 0, utiliser premiereDateLimite ou dateCreation + 6 jours
            if (moisDemande == moisCreation && anneeDemande == anneeCreation)
            {

                var dateLimitee = premiereDateLimite ?? dateCreation.AddDays(6);
                _logger.LogInformation($"Date limite pour monthIndex=0: {dateLimitee}");
                return dateLimitee;
            }

            // Pour les mois suivants, utiliser le 10 du mois demandé
            var dateLimite = new DateTime(anneeDemande, moisDemande, Math.Min(10, DateTime.DaysInMonth(anneeDemande, moisDemande)));
            _logger.LogInformation($"Date limite initiale: {dateLimite}");

            // Vérifier la date limite précédente
            int moisPrecedent = moisDemande - 1;
            int anneePrecedente = anneeDemande;
            if (moisPrecedent < 1)
            {
                moisPrecedent = 12;
                anneePrecedente--;
            }

            DateTime dateLimitePrecedenteSimulee;
            if (moisPrecedent == moisCreation && anneePrecedente == anneeCreation)
            {
                dateLimitePrecedenteSimulee = premiereDateLimite ?? dateCreation.AddDays(6);
            }
            else
            {
                dateLimitePrecedenteSimulee = new DateTime(anneePrecedente, moisPrecedent, Math.Min(10, DateTime.DaysInMonth(anneePrecedente, moisPrecedent)));
            }
            _logger.LogInformation($"Date limite précédente simulée: {dateLimitePrecedenteSimulee}");

            // Si la date limite tombe dans le même mois civil que la précédente, avancer d'un mois
            if (dateLimite.Year == dateLimitePrecedenteSimulee.Year && dateLimite.Month == dateLimitePrecedenteSimulee.Month)
            {
                dateLimite = dateLimite.AddMonths(1);
                _logger.LogInformation($"Date limite ajustée (même mois civil): {dateLimite}");
            }

            // S'assurer que la date limite est postérieure à la date de création
            if (dateLimite <= dateCreation)
            {
                dateLimite = dateLimite.AddMonths(1);
                _logger.LogInformation($"Date limite ajustée (postérieure à dateCreation): {dateLimite}");
            }

            return dateLimite;
            _logger.LogInformation($"CalculerDateLimite - dateCreation: {dateCreation}, moisDemande: {moisDemande}, anneeDemande: {anneeDemande}, premiereDateLimite: {premiereDateLimite}");
        }
    }
}