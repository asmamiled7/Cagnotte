using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Paiement.models;
using Paiement;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using static Paiement.models.CagnotteDetailsDto;
using System.Net.Http.Headers;
using System.Text;
using Paiement.services;
using Paiement.interfaces;
using Microsoft.Extensions.Logging;
using System.Linq;
using System.Globalization;
namespace Paiement.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class VirementController : ControllerBase
    {
        private readonly PaiementDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        
        private readonly IDistributionService _distributionService;
        private readonly ILogger<VirementController> _logger;

        public VirementController(PaiementDbContext PaiementDbContext, IHttpClientFactory httpClientFactory, IDistributionService distributionService,ILogger<VirementController> logger)
        {
            _context = PaiementDbContext;
            _httpClientFactory = httpClientFactory;
            _distributionService = distributionService;
           
            _logger = logger;

        }

        [HttpPost("auto1")]
        public async Task<IActionResult> VirementAutomatique1([FromBody] VirementRequest request)
        {
            try
            {
                if (request.UtilisateurId == 0 || request.CagnotteId == 0)
                    return BadRequest("Paramètres invalides");
                // 🔒 Vérifier si un virement a déjà été fait ce mois-ci
               
                // 1. Récupération de la cagnotte
                var cagnotte = await _context.Cagnotte.FindAsync(request.CagnotteId);
                if (cagnotte == null)
                    return NotFound("Cagnotte introuvable");

                var client = _httpClientFactory.CreateClient("UtilisateurService");
                var fullUrl = client.BaseAddress + request.UtilisateurId.ToString();

                var response = await client.GetAsync($"{request.UtilisateurId}");
                if (!response.IsSuccessStatusCode)
                {
                    var erreur = await response.Content.ReadAsStringAsync();
                    return StatusCode(500, $"Erreur lors de l'appel à {fullUrl} : {response.StatusCode} - {erreur}");
                }

                var json = await response.Content.ReadAsStringAsync();
                var utilisateur = JsonSerializer.Deserialize<UtilisateurDto>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (utilisateur == null || string.IsNullOrEmpty(utilisateur.RIB))
                    return BadRequest("RIB de l'utilisateur introuvable");

                var virement = new Virement
                {
                    UtilisateurId = request.UtilisateurId,
                    CagnotteId = request.CagnotteId,
                    RIBEmetteur = utilisateur.RIB,
                    RIBDestinataire = cagnotte.RIB, // propriété que tu dois ajouter dans le modèle
                    Montant = cagnotte.montant_mensuel,
                    Statut = "Réussi",
                    TypeVirement="Virement",
                    DateVirement = DateTime.UtcNow
                };
                _context.Virement.Add(virement);
                await _context.SaveChangesAsync();

                return Ok(new { message = "Virement automatique effectué", virement.Id });
            }
            catch (Exception ex)
            {
                // Log ou retour temporaire pour comprendre
                var inner = ex.InnerException?.Message ?? ex.Message;
                return StatusCode(500, new { message = $"Erreur interne: {ex.Message}" });
            }
        }
       
        [HttpGet("utilisateur/{utilisateurId}/historique")]
        public async Task<IActionResult> GetHistoriqueVirements(int utilisateurId)
        {
            var virements = await _context.Virement
                .Where(v => v.UtilisateurId == utilisateurId)
              .Join(
            _context.Cagnotte, // Table des cagnottes
            virement => virement.CagnotteId, // Clé étrangère dans Virement
            cagnotte => cagnotte.Id, // Clé primaire dans Cagnotte
            (virement, cagnotte) => new
            {
                virement.Id,
                virement.CagnotteId,
                NomCagnotte = cagnotte.nom, // Récupérer le nom de la cagnotte
                virement.Montant,
                virement.Statut,
                virement.DateVirement,
                virement.RIBDestinataire
            })
        .ToListAsync();

            return Ok(virements);
        }
        [Authorize]
        [HttpGet("cagnotte/{cagnotteId}")]
        public async Task<IActionResult> GetVirementsByCagnotte(int cagnotteId, [FromQuery] DateTime? dateLimiteOverride = null)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("CagnotteService");
                var token = HttpContext.Request.Headers["Authorization"].ToString();
                if (!string.IsNullOrEmpty(token))
                {
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
                }
                var response = await client.GetAsync($"{cagnotteId}/details");
                if (!response.IsSuccessStatusCode)
                    return StatusCode(500, "Erreur lors de l’appel au service Cagnotte");
                var content = await response.Content.ReadAsStringAsync();
                var cagnotteDetails = JsonSerializer.Deserialize<CagnotteDetailsDto>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (cagnotteDetails == null || cagnotteDetails.Participants == null)
                    return BadRequest("Impossible de récupérer les participants de la cagnotte");

                var dateCreation = cagnotteDetails.DateCreation;
                var maintenant = DateTime.UtcNow;
                var mois = maintenant.Month;
                var annee = maintenant.Year;

                DateTime dateLimite;
                if (dateLimiteOverride.HasValue)
                {
                    dateLimite = dateLimiteOverride.Value;
                    _logger.LogInformation($"Date limite fournie par le frontend pour cagnotteId {cagnotteId} : {dateLimite}");
                }
                else
                {
                    var monthIndex = GetMonthIndex(dateCreation);
                    _logger.LogInformation($"monthIndex calculé : {monthIndex}, dateCreation : {dateCreation}, maintenant : {maintenant}");
                    var deadlineResponse = await client.GetAsync($"{cagnotteId}/date-limite/{monthIndex}");
                    if (!deadlineResponse.IsSuccessStatusCode)
                    {
                        var errorContent = await deadlineResponse.Content.ReadAsStringAsync();
                        return StatusCode((int)deadlineResponse.StatusCode, $"Erreur service Cagnotte : {deadlineResponse.StatusCode} - {errorContent}");
                    }
                    var deadlineJson = await deadlineResponse.Content.ReadAsStringAsync();
                    var deadlineObj = JsonSerializer.Deserialize<DateLimiteDto>(deadlineJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    _logger.LogInformation($"Date limite récupérée pour cagnotteId {cagnotteId} : {deadlineObj.DateLimite}");
                    dateLimite = deadlineObj.DateLimite;
                }

                var retardJours = (DateTime.UtcNow - dateLimite).Days;
                _logger.LogInformation($"retardJours calculé pour cagnotteId {cagnotteId} : {retardJours}, dateLimite : {dateLimite}, maintenant : {DateTime.UtcNow}");

                var virements = await _context.Virement
                    .Where(v => v.CagnotteId == cagnotteId && v.DateVirement.Month == mois && v.DateVirement.Year == annee)
                    .ToListAsync();
                var result = new List<object>();
                foreach (var participant in cagnotteDetails.Participants)
                {
                    var virement = virements.FirstOrDefault(v => v.UtilisateurId == participant.Id);
                    bool isProprietaire = participant.Id == cagnotteDetails.Proprietaire.Id;
                    if (virement != null)
                    {
                        result.Add(new
                        {
                            participant.Id,
                            participant.Nom,
                            EstEffectue = true,
                            Statut = "Réussi",
                            virement.DateVirement,
                            Role = isProprietaire ? "Propriétaire" : "Participant"
                        });
                    }
                    else
                    {
                        string statut = retardJours > 0 ? $"En retard de {retardJours} jours" : "En attente";
                        _logger.LogInformation($"Statut pour participant {participant.Id} ({participant.Nom}) : {statut}");
                        result.Add(new
                        {
                            participant.Id,
                            participant.Nom,
                            participant.prenom,
                            EstEffectue = false,
                            Statut = statut,
                            DateVirement = (DateTime?)null,
                            Role = isProprietaire ? "Propriétaire" : "Participant"
                        });
                    }
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la récupération des virements pour la cagnotte {CagnotteId}", cagnotteId);
                return StatusCode(500, $"Erreur interne : {ex.Message}");
            }
        }
        // Calcul du moisIndex depuis la date de création
        private int GetMonthIndex(DateTime dateCreation)
        {
            var maintenant = DateTime.UtcNow;
            var monthIndex = ((maintenant.Year - dateCreation.Year) * 12) + (maintenant.Month - dateCreation.Month);
            _logger.LogInformation($"GetMonthIndex - dateCreation: {dateCreation}, maintenant: {maintenant}, monthIndex: {monthIndex}");
            return monthIndex ;
        }
        [HttpGet("by-cagnotte/{cagnotteId}")]
        public async Task<IActionResult> GetVirementsByCagnottecomplet(int cagnotteId)
        {
            var virements = await _context.Virement
                .Where(v => v.CagnotteId == cagnotteId)
                .Select(v => new
                {
                    UtilisateurId = v.UtilisateurId,
                    Statut = v.Statut
                })
                .ToListAsync();

            return Ok(virements);
        }
        [HttpPost("cagnotte/{cagnotteId}/distribuer")]
        public async Task<IActionResult> DistribuerMensuel(int cagnotteId)
        {
            try
            {
                var token = HttpContext.Request.Headers["Authorization"].ToString();
                var response = await _distributionService.ExecuteDistribution(cagnotteId, token);

                if (response == null)
                    return new StatusCodeResult(500);

                if (response is ObjectResult objResult && objResult.Value is not null)
                {
                    if (objResult.Value is { } val && val.GetType().GetProperty("message") is { } prop)
                    {
                        var messageValue = prop.GetValue(val)?.ToString();
                        if (messageValue?.Contains("planifiée") == true)
                        {
                            return response;
                        }
                    }
                }

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l’appel au service de distribution pour la cagnotte {CagnotteId}", cagnotteId);
                return new ObjectResult(new { message = $"Erreur interne pour la cagnotte {cagnotteId}: {ex.Message}" }) { StatusCode = 500 };
            }
        }

  

        [HttpGet("cagnotte/{cagnotteId}/historique-complet")]
        [Authorize]
        public async Task<IActionResult> GetHistoriqueCompletByCagnotte(int cagnotteId)
        {
            try
            {
                // 1. Récupérer les détails de la cagnotte
                var client = _httpClientFactory.CreateClient("CagnotteService");
                var token = HttpContext.Request.Headers["Authorization"].ToString();
                if (!string.IsNullOrEmpty(token))
                {
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
                }

                var response = await client.GetAsync($"{cagnotteId}/details");
                if (!response.IsSuccessStatusCode)
                    return StatusCode(500, "Erreur lors de l’appel au service Cagnotte");

                var content = await response.Content.ReadAsStringAsync();
                var cagnotteDetails = JsonSerializer.Deserialize<CagnotteDetailsDto>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (cagnotteDetails == null || cagnotteDetails.Participants == null)
                    return BadRequest("Impossible de récupérer les participants de la cagnotte");

                // 2. Récupérer les virements
                var virements = await _context.Virement
                    .Where(v => v.CagnotteId == cagnotteId)
                    .Select(v => new
                    {
                        Id = v.Id,
                        UtilisateurId = v.UtilisateurId,
                        Montant = v.Montant,
                        Statut = v.Statut,
                        Date = v.DateVirement,
                        RIB = v.RIBDestinataire,
                        Type = "Virement",
                        Role = v.UtilisateurId == cagnotteDetails.Proprietaire.Id ? "Propriétaire" : "Participant"
                    })
                    .ToListAsync();

                // 3. Récupérer les distributions
                var distributions = await _context.DistributionHistorique
                    .Where(d => d.CagnotteId == cagnotteId)
                    .Select(d => new
                    {
                        Id = d.Id,
                        UtilisateurId = d.BeneficiaireId,
                        Montant = d.Montant,
                        Statut = "Effectué",
                        Date = d.DateDistribution,
                        RIB = "",
                        Type = "Distribution",
                        Role = d.BeneficiaireId == cagnotteDetails.Proprietaire.Id ? "Propriétaire" : "Participant"
                    })
                    .ToListAsync();

                // 4. Retourner les deux historiques séparément
                return Ok(new
                {
                    CagnotteId = cagnotteId,
                    Virements = virements.OrderBy(v => v.Date).ToList(),
                    Distributions = distributions.OrderBy(d => d.Date).ToList()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la récupération de l'historique complet pour la cagnotte {CagnotteId}", cagnotteId);
                return StatusCode(500, $"Erreur interne : {ex.Message}");
            }
        }

        private async Task<UtilisateurDto?> GetUtilisateurAsync(int utilisateurId, string token)
        {
            var client = _httpClientFactory.CreateClient("UtilisateurService");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync($"{utilisateurId}");
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<UtilisateurDto>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }


        [HttpGet("cagnotte/{cagnotteId}/historique-virements")]
        [Authorize]
        public async Task<IActionResult> GetHistoriqueVirementsByCagnotte(int cagnotteId)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("CagnotteService");
                var token = HttpContext.Request.Headers["Authorization"].ToString();
                if (!string.IsNullOrEmpty(token))
                {
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
                }

                var response = await client.GetAsync($"{cagnotteId}/details");
                if (!response.IsSuccessStatusCode)
                    return StatusCode(500, "Erreur lors de l’appel au service Cagnotte");

                var content = await response.Content.ReadAsStringAsync();
                var cagnotteDetails = JsonSerializer.Deserialize<CagnotteDetailsDto>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (cagnotteDetails == null || cagnotteDetails.Participants == null)
                    return BadRequest("Impossible de récupérer les participants de la cagnotte");

                var virementsRaw = await _context.Virement
                    .Where(v => v.CagnotteId == cagnotteId && v.TypeVirement == "Virement")

                    .ToListAsync();
                var virements = new List<object>();

                foreach (var v in virementsRaw)
                {
                    var utilisateur = await GetUtilisateurAsync(v.UtilisateurId, token!);
                    virements.Add(new
                    {
                        v.Id,
                        v.UtilisateurId,
                        Nom = utilisateur?.Nom,
                        Prenom = utilisateur?.prenom,
                        v.Montant,
                        v.Statut,
                        v.DateVirement,
                        v.RIBDestinataire,
                        Role = v.UtilisateurId == cagnotteDetails.Proprietaire.Id ? "Propriétaire" : "Participant"
                    });
                }

                return Ok(new
                {
                    CagnotteId = cagnotteId,
                    HistoriqueVirements = virements
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la récupération de l'historique des virements pour la cagnotte {CagnotteId}", cagnotteId);
                return StatusCode(500, $"Erreur interne : {ex.Message}");
            }
        }


        [HttpGet("cagnotte/{cagnotteId}/historique-distributions")]
        [Authorize]
        public async Task<IActionResult> GetHistoriqueDistributionsByCagnotte(int cagnotteId)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("CagnotteService");
                var token = HttpContext.Request.Headers["Authorization"].ToString();
                if (!string.IsNullOrEmpty(token))
                {
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
                }

                var response = await client.GetAsync($"{cagnotteId}/details");
                if (!response.IsSuccessStatusCode)
                    return StatusCode(500, "Erreur lors de l’appel au service Cagnotte");

                var content = await response.Content.ReadAsStringAsync();
                var cagnotteDetails = JsonSerializer.Deserialize<CagnotteDetailsDto>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (cagnotteDetails == null || cagnotteDetails.Participants == null)
                    return BadRequest("Impossible de récupérer les participants de la cagnotte");

                var distributionsRaw = await _context.DistributionHistorique
                    .Where(d => d.CagnotteId == cagnotteId)
                    
                    .ToListAsync();
                var distribution = new List<object>();

                foreach (var d in distributionsRaw)
                {
                    var utilisateur = await GetUtilisateurAsync(d.Id, token!);

                    distribution.Add(new
                    {
                       
                        
                        d.Id,
                        Nom = utilisateur?.Nom,
                        Prenom = utilisateur?.prenom,
                        BeneficiaireId = d.BeneficiaireId,
                        d.Montant,
                        d.DateDistribution,
                        Role = d.BeneficiaireId == cagnotteDetails.Proprietaire.Id ? "Propriétaire" : "Participant"
                    });
                }

                    return Ok(new
                {
                    CagnotteId = cagnotteId,
                    HistoriqueDistributions = distribution
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la récupération de l'historique des distributions pour la cagnotte {CagnotteId}", cagnotteId);
                return StatusCode(500, $"Erreur interne : {ex.Message}");
            }
        }


        // Modèle pour la requête

        [HttpGet("cagnotte/{cagnotteId}/distribution-status")]
        public async Task<ActionResult<DistributionStatusResponse>> GetDistributionStatus(int cagnotteId)
        {
            var lastDistribution = await _context.Distribution
                .Where(d => d.CagnotteId == cagnotteId)
                .OrderByDescending(d => d.DateDistribution)
                .FirstOrDefaultAsync();

            var isDistributed = lastDistribution != null &&
                                lastDistribution.DateDistribution.Year == DateTime.UtcNow.Year &&
                                lastDistribution.DateDistribution.Month == DateTime.UtcNow.Month;

            return Ok(new DistributionStatusResponse { IsDistributed = isDistributed });
        }

        public class DistributionStatusResponse
        {
            public bool IsDistributed { get; set; }
        }

    }





}





