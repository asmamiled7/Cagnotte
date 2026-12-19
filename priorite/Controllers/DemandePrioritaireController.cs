using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using priorite.Models;
using System.Text.Json;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Net.Http;
using System.Text;


namespace priorite.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DemandePrioritaireController : ControllerBase
    {
        private readonly PrioriteDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly HttpClient _fileStorageClient;
        public DemandePrioritaireController(PrioriteDbContext context, IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _fileStorageClient = httpClientFactory.CreateClient("FileStorage");
            _httpClientFactory = httpClientFactory;

        }
        [Authorize]
        [HttpPost("voter")]
        public async Task<IActionResult> VoterDemande([FromBody] VoteRequest request)
        {

            var response = await _fileStorageClient.GetAsync($"http://localhost:5038/api/utilisateur/{request.UtilisateurId}");

            if (!response.IsSuccessStatusCode)
                return NotFound("Utilisateur introuvable.");
            try
            {
                Console.WriteLine($"Requête reçue : DemandeId={request.DemandeId}, UtilisateurId={request.UtilisateurId}, EstAccepte={request.EstAccepte}");
                var demande = await _context.DemandePrioritaire
                    .Include(d => d.Votes)
                    .FirstOrDefaultAsync(d => d.Id == request.DemandeId);

                if (demande == null)
                    return NotFound("Demande non trouvée");

                if (demande.Votes.Any(v => v.UtilisateurId == request.UtilisateurId))
                    return BadRequest("Vous avez déjà voté.");

                demande.Votes.Add(new Vote
                {
                    UtilisateurId = request.UtilisateurId,
                    EstAccepte = request.EstAccepte
                });

                await _context.SaveChangesAsync();
                return Ok(new { Message = "Vote enregistré" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur lors du vote : {ex.Message}");
                Console.WriteLine(ex.StackTrace);
                return StatusCode(500, $"Erreur interne : {ex.Message}");
            }

        }
       [HttpGet("cagnotte/{cagnotteId}")]
        public async Task<IActionResult> GetDemandes(int cagnotteId)
        {
            var demandes = await _context.DemandePrioritaire
                .Where(d => d.CagnotteId == cagnotteId)
                .Include(d => d.Votes)
                .Include(d => d.FichierJoint)

                .Select(d => new
                {
                    d.Id,
                    d.UtilisateurId,
                    d.CagnotteId,
                    d.Description,
                    d.DateSoumission,
                    d.EstApprouvee,
                    Votes = d.Votes.Select(v => new
                    {
                        v.Id,
                        v.DemandeId,
                        v.UtilisateurId,
                        v.EstAccepte,
                        v.DateVote
                    }).ToList(),
                    FichierJoint = d.FichierJoint.Select(f => new
                    {
                        f.Id,
                        f.DemandeId,
                        f.NomFichier,
                        f.TypeMime,
                        f.UrlAcces,
                        f.DateAjout
                    }).ToList()
                })
                .ToListAsync();

            return Ok(demandes);
        }
        [HttpGet("resultat-votes/{demandeId}")]
        public async Task<IActionResult> GetResultatVotes(int demandeId)
        {
            var demande = await _context.DemandePrioritaire
                .Include(d => d.Votes)
                .FirstOrDefaultAsync(d => d.Id == demandeId);

            if (demande == null)
                return NotFound("Demande non trouvée");

            var totalVotes = demande.Votes.Count;
            var totalAcceptes = demande.Votes.Count(v => v.EstAccepte);
            var totalRefuses = totalVotes - totalAcceptes;

            return Ok(new
            {
                DemandeId = demandeId,
                TotalVotes = totalVotes,
                Acceptes = totalAcceptes,
                Refuses = totalRefuses
            });
        }
        [HttpGet("utilisateur/{utilisateurId}")]
        public async Task<IActionResult> GetDemandesParUtilisateur(int utilisateurId)
        {
            var demandes = await _context.DemandePrioritaire
                .Where(d => d.UtilisateurId == utilisateurId)
                .Include(d => d.Votes)
                .Include(d => d.FichierJoint)
                .ToListAsync();

            return Ok(demandes);
        }
        
        [Authorize]
        [HttpPost("soumettre/{cagnotteId}")]
        public async Task<IActionResult> SoumettreDemande(int cagnotteId, [FromForm] DemandePrioritaireReq request)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (userIdClaim == null)
                return Unauthorized("Utilisateur non authentifié.");

            var utilisateurId = int.Parse(userIdClaim.Value);
            var demande = new DemandePrioritaire
            {
                UtilisateurId = utilisateurId,
                CagnotteId = cagnotteId,
                Description = request.Description,
                DateSoumission = DateTime.UtcNow,
                FichierJoint = new List<FichierJoint>()
            };

            if (request.Files == null || !request.Files.Any())
                return BadRequest("Aucun fichier n’a été fourni.");

            foreach (var file in request.Files)
            {
                using var content = new MultipartFormDataContent();
                using var stream = file.OpenReadStream();
                var streamContent = new StreamContent(stream);
                streamContent.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);

                content.Add(streamContent, "file", file.FileName);

                var response = await _fileStorageClient.PostAsync("api/file/upload", content);
                if (!response.IsSuccessStatusCode)
                    return StatusCode(500, "Erreur lors de l’envoi du fichier au service de stockage.");

                var responseJson = await response.Content.ReadAsStringAsync();
                var result = JsonDocument.Parse(responseJson).RootElement;
                var url = result.GetProperty("filePath").GetString();

                demande.FichierJoint.Add(new FichierJoint
                {
                    NomFichier = file.FileName,
                    UrlAcces = url,
                    DateAjout = DateTime.UtcNow
                });
            }


            _context.DemandePrioritaire.Add(demande);
            await _context.SaveChangesAsync();

            var token = Request.Headers["Authorization"].ToString();

            string nomUtilisateur = $"L'utilisateur {utilisateurId}";
            string nomCagnotte = $"Cagnotte {cagnotteId}";
            try
            {
                var utilisateurClient = _httpClientFactory.CreateClient("UtilisateurService");
                if (!string.IsNullOrEmpty(token))
                    utilisateurClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));

                var utilisateurResponse = await utilisateurClient.GetAsync($"api/Utilisateur/{utilisateurId}");
                if (utilisateurResponse.IsSuccessStatusCode)
                {
                    var utilisateurContent = await utilisateurResponse.Content.ReadAsStringAsync();
                    var utilisateur = JsonSerializer.Deserialize<UtilisateurDto>(utilisateurContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (utilisateur != null && !string.IsNullOrEmpty(utilisateur.nom))
                    {
                        nomUtilisateur = utilisateur.nom;
                    }
                }

                // Récupérer le nom de la cagnotte via CagnotteService
                var cagnotteClient = _httpClientFactory.CreateClient("CagnotteService");
                if (!string.IsNullOrEmpty(token))
                    cagnotteClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));

                var cagnotteResponse = await cagnotteClient.GetAsync($"details-complets/{cagnotteId}");
                if (cagnotteResponse.IsSuccessStatusCode)
                {
                    var cagnotteContent = await cagnotteResponse.Content.ReadAsStringAsync();
                    var cagnotteDetails = JsonSerializer.Deserialize<CagnotteDetailsDto>(cagnotteContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (cagnotteDetails != null && !string.IsNullOrEmpty(cagnotteDetails.nom))
                    {
                        nomCagnotte = cagnotteDetails.nom;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur lors de la récupération des informations utilisateur ou cagnotte : {ex.Message}");
            }

            // Envoyer une notification à tous les autres membres (sauf l'utilisateur qui soumet)
            var message = $"{nomUtilisateur} a fait une demande pour la cagnotte {nomCagnotte}";
            await SendNotificationAsync(cagnotteId, message, "DemandePriorite", token, utilisateurId);

            return Ok(new { Message = "Demande envoyée avec succès." });
        }
        [HttpPost("{id}/approuver")]
        public async Task<IActionResult> ApprouverDemande(int id)
        {
            var demande = await _context.DemandePrioritaire.FirstOrDefaultAsync(d => d.Id == id);
            if (demande == null)
                return NotFound("Demande non trouvée");

            demande.EstApprouvee = true;
            _context.DemandePrioritaire.Update(demande);
            await _context.SaveChangesAsync();
            return Ok(new { message = "Demande marquée comme approuvée" });
        }
        private async Task SendNotificationAsync(int cagnotteId, string message, string type, string token = null, int excludeUtilisateurId = 0)
        {
            // Récupérer les détails de la cagnotte pour obtenir les participants
            var cagnotteClient = _httpClientFactory.CreateClient("CagnotteService");
            if (!string.IsNullOrEmpty(token))
                cagnotteClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));

            var response = await cagnotteClient.GetAsync($"details-complets/{cagnotteId}");
            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"Échec de la récupération des détails de la cagnotte {cagnotteId}: {response.StatusCode}, {await response.Content.ReadAsStringAsync()}");
                return;
            }

            var content = await response.Content.ReadAsStringAsync();
            var cagnotteDetails = JsonSerializer.Deserialize<CagnotteDetailsDto>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (cagnotteDetails == null || cagnotteDetails.Participants == null)
            {
                Console.WriteLine($"Aucun détail ou participant trouvé pour la cagnotte {cagnotteId}");
                return;
            }

            // Construire la liste des utilisateurs (participants + propriétaire, sauf l'utilisateur qui soumet)
            var utilisateurIds = cagnotteDetails.Participants
                .Where(p => p.Id != excludeUtilisateurId)
                .Select(p => p.Id)
                .Concat(cagnotteDetails.Proprietaire.Id != excludeUtilisateurId ? new[] { cagnotteDetails.Proprietaire.Id } : Array.Empty<int>())
                .Distinct()
                .ToList();

            var utilisateurClient = _httpClientFactory.CreateClient("UtilisateurService");

            if (!string.IsNullOrEmpty(token))
                utilisateurClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));

            var validUtilisateurIds = new List<int>();

            foreach (var id in utilisateurIds)
            {
                try
                {
                    var userResponse = await utilisateurClient.GetAsync($"api/Utilisateur/{id}");
                    if (userResponse.IsSuccessStatusCode)
                        validUtilisateurIds.Add(id);
                    else
                        Console.WriteLine($"Utilisateur {id} non valide, ignoré.");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Erreur lors de la validation de l'utilisateur {id}: {ex.Message}");
                }
            }

            utilisateurIds = validUtilisateurIds;
            if (!utilisateurIds.Any())
            {
                Console.WriteLine($"Aucun utilisateur valide pour la notification de la cagnotte {cagnotteId}");
                return;
            }


            // Log des destinataires
            Console.WriteLine($"Envoi de notification pour la cagnotte {cagnotteId} aux utilisateurs : {string.Join(", ", utilisateurIds)}");

            // Envoyer une notification à chaque utilisateur
            var notificationClient = _httpClientFactory.CreateClient("NotificationService");
            if (!string.IsNullOrEmpty(token))
                notificationClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));

            foreach (var utilisateurId in utilisateurIds)
            {
                var notificationRequest = new
                {
                    UtilisateurIds = new List<int> { utilisateurId },
                    CagnotteId = cagnotteId,
                    Type = type,
                    Message = message
                };
                Console.WriteLine($"Envoi de la notification à l'utilisateur {utilisateurId}: {JsonSerializer.Serialize(notificationRequest)}");

                try
                {
                    var notificationResponse = await notificationClient.PostAsJsonAsync("/api/notification/create", notificationRequest);
                    var responseContent = await notificationResponse.Content.ReadAsStringAsync();
                    if (!notificationResponse.IsSuccessStatusCode)
                    {
                        var errorContent = await notificationResponse.Content.ReadAsStringAsync();
                        Console.WriteLine($"Échec de l'envoi de la notification à l'utilisateur {utilisateurId} pour la cagnotte {cagnotteId}: {notificationResponse.StatusCode}, {errorContent}");
                    }
                    else
                    {
                        Console.WriteLine($"Notification envoyée avec succès à l'utilisateur {utilisateurId} pour la cagnotte {cagnotteId}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Exception lors de l'envoi de la notification à l'utilisateur {utilisateurId} pour la cagnotte {cagnotteId}: {ex.Message}");
                }
            }
        }
    }

}

