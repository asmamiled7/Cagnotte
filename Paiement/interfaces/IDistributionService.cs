using Microsoft.AspNetCore.Mvc;

namespace Paiement.interfaces
{
    public interface IDistributionService
    {
          Task<IActionResult> ExecuteDistribution(int cagnotteId, string token);
        
    }
}
