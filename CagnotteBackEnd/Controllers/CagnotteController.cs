using CagnotteBackEnd.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using CagnotteBackEnd.interfaces;
using static CagnotteBackEnd.Models.CagnotteDetailsDto;
using System.Text;
using System.Net.Http.Headers;

namespace CagnotteBackEnd.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CagnotteController : ControllerBase
    {
        private readonly IDateLimiteService _dateLimiteService;
        private readonly CagnotteDbContext _context;
        private readonly ILogger<CagnotteController> _logger;
        private readonly IHttpClientFactory _httpClientFactory;
        public CagnotteController(CagnotteDbContext context, IHttpClientFactory httpClientFactory, IDateLimiteService dateLimiteService, ILogger<CagnotteController> logger)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _dateLimiteService = dateLimiteService;
            _logger = logger;
        }
        [Authorize]
        [HttpPost("CreateCagnotte")]
        public async Task<IActionResult> CreateCagnotte([FromBody] CreateCagnotteRequest request)
        {
            var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdString == null) return Unauthorized();
            // Convertir le userId (string) en int
            if (!int.TryParse(userIdString, out int userId))
            {
                return Unauthorized("L'ID utilisateur est invalide.");
            }

            var dateCreation = DateTime.UtcNow;

            // Valider PremiereDateLimite si fournie
            if (request.PremiereDateLimite.HasValue && request.PremiereDateLimite <= dateCreation)
            {
                return BadRequest("La première date limite doit être postérieure à la date de création.");
            }

            // Déterminer moisDemande et anneeDemande pour la date limite initiale
            int moisDemande = dateCreation.Month;
            int anneeDemande = dateCreation.Year;

            // Calculer la date limite initiale
            var dateLimite = _dateLimiteService.CalculerDateLimite(dateCreation, moisDemande, anneeDemande, request.PremiereDateLimite);

            var cagnotte = new Cagnotte
            {
                nom = request.Nom,
                montant_mensuel = request.MontantMensuel,
                RIB = request.RIB,
                ProprietaireId = userId, // Assigné automatiquement
                date_creation = DateTime.Now,
                montant_total = request.MontantMensuel,
                DateLimite = dateLimite,
                PremiereDateLimite = request.PremiereDateLimite
            };

            _context.Cagnotte.Add(cagnotte);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Cagnotte créée avec succès", cagnotteId = cagnotte.id });
        }
        [Authorize]
        [HttpGet("utilisateur/cagnottes")]
        public IActionResult GetCagnottesByUtilisateur()
        {
            var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdString == null)
            {
                Console.WriteLine("Erreur : Claim NameIdentifier manquante dans le token JWT");
                return Unauthorized();
            }

            if (!int.TryParse(userIdString, out int userId))
            {
                Console.WriteLine($"Erreur : Impossible de convertir userIdString '{userIdString}' en int");
                return Unauthorized("L'ID utilisateur est invalide.");
            }
            var cagnottes = _context.Cagnotte
                .Include(c => c.Proprietaire)  // pour éviter "Proprietaire = null"
                .Include(c => c.Participant)  // pour avoir les participants
                    .ThenInclude(p => p.Utilisateur) // pour charger les infos de chaque utilisateur participant
                .Where(c =>
                    c.ProprietaireId == userId ||
                    c.Participant.Any(p => p.UtilisateurId == userId))
                .ToList();
            Console.WriteLine($"Nombre de cagnottes trouvées: {cagnottes?.Count ?? 0}"); // Ajout du log
            if (cagnottes == null || !cagnottes.Any())
            {
                return Ok(new List<CagnotteDto>());
            }

            var cagnotteDtos = cagnottes.Select(c => new CagnotteDto
            {
                Id = c.id,
                Nom = c.nom,
                MontantMensuel = c.montant_mensuel,
                MontantTotal = c.montant_total,
                DateCreation = c.date_creation,
                Proprietaire = new ParticipantDto
                {
                    Id = c.Proprietaire.utilisateurId,
                    Nom = c.Proprietaire.nom,
                    prenom = c.Proprietaire.prénom,
                    Role = "Propriétaire"
                },
                Participants = c.Participant.Select(p => new ParticipantDto
                {
                    Id = p.Utilisateur.utilisateurId,
                    Nom = p.Utilisateur.nom,
                    prenom = p.Utilisateur.prénom,
                    Role = p.role
                }).ToList()
            }).ToList();

            return Ok(cagnotteDtos);
        }
        [Authorize]
        [HttpGet("{id}/date-limite/{moisIndex}")]
        public async Task<IActionResult> GetDateLimitePourMois(int id, int moisIndex)
        {
            var cagnotte = await _context.Cagnotte.FindAsync(id);
            if (cagnotte == null)
                return NotFound("Cagnotte introuvable");

            var dateCreation = cagnotte.date_creation;
            var premiereDateLimite = cagnotte.PremiereDateLimite ?? cagnotte.DateLimite; // Utiliser dateLimite si PremiereDateLimite est null

            var dateCible = dateCreation.AddMonths(moisIndex);
            var annee = dateCible.Year;
            var mois = dateCible.Month;

            var dateLimite = _dateLimiteService.CalculerDateLimite(dateCreation, mois, annee, premiereDateLimite);
            // Validation supplémentaire
            if (dateLimite <= dateCreation)
            {
                return BadRequest("La date limite calculée est antérieure à la date de création.");
            }

            return Ok(new { moisIndex, dateLimite });
        }
        [Authorize]
        [HttpGet("{id}/details")]
        public async Task<IActionResult> GetCagnotteDetails(int id)
        {
            var cagnotte = await _context.Cagnotte
                .Include(c => c.Proprietaire)
                .Include(c => c.Participant)
                    .ThenInclude(p => p.Utilisateur)
                .FirstOrDefaultAsync(c => c.id == id);
            if (cagnotte == null)
                return NotFound("Cagnotte introuvable");
            var participantsList = cagnotte.Participant.Select(p => new ParticipantDto
            {
                Id = p.Utilisateur.utilisateurId,
                Nom = p.Utilisateur.nom,
                prenom = p.Utilisateur.prénom
            }).ToList();
            // Ajouter le propriétaire s’il n’est pas déjà dans la liste
            if (!participantsList.Any(p => p.Id == cagnotte.Proprietaire.utilisateurId))
            {
                participantsList.Add(new ParticipantDto
                {
                    Id = cagnotte.Proprietaire.utilisateurId,
                    Nom = cagnotte.Proprietaire.nom,
                    prenom = cagnotte.Proprietaire.prénom
                });
            }
            var dto = new CagnotteDetailsDto
            {
                Id = cagnotte.id,
                DateCreation = cagnotte.date_creation,
                Proprietaire = new ParticipantDto
                {
                    Id = cagnotte.Proprietaire.utilisateurId,
                    Nom = cagnotte.Proprietaire.nom,
                    prenom = cagnotte.Proprietaire.prénom


                },
                Participants = participantsList

            };

            return Ok(dto);
        }

        [HttpGet("details-complets/{id}")]
        public async Task<IActionResult> GetCagnotteDetailsComplets(int id)
        {
            Console.WriteLine($"Début GetCagnotteDetailsComplets pour ID {id}");
            var httpClient = _httpClientFactory.CreateClient();

            var virements = await httpClient.GetFromJsonAsync<List<VirementInfo>>(
                $"http://localhost:5075/api/Virement/by-cagnotte/{id}"
            );
            Console.WriteLine($"Virements récupérés: {virements?.Count ?? 0}");
            var cagnotte = await _context.Cagnotte
                .Include(c => c.Proprietaire)
                .Include(c => c.Participant)
                    .ThenInclude(p => p.Utilisateur)
                .FirstOrDefaultAsync(c => c.id == id);

            if (cagnotte == null)
                return NotFound("Cagnotte introuvable");
            if (cagnotte.Proprietaire == null)
            {
                Console.WriteLine($"Propriétaire manquant pour la cagnotte ID {id}. ProprietaireId: {cagnotte.ProprietaireId}");
                return BadRequest("Propriétaire de la cagnotte manquant");
            }

            var participantsList = new List<ParticipantDto>();

            // Participants (hors propriétaire)
            foreach (var p in cagnotte.Participant.Where(p => p.UtilisateurId != cagnotte.Proprietaire.utilisateurId ))
            {
                var virement = virements?.FirstOrDefault(v => v.UtilisateurId == p.Utilisateur.utilisateurId);

                participantsList.Add(new ParticipantDto
                {
                    Id = p.Utilisateur.utilisateurId,
                    Nom = p.Utilisateur.nom,
                    prenom = p.Utilisateur.prénom,
                    Role = "Participant",
                    EstEffectue = virement != null && virement.Statut == "Réussi",
                    StatutVirement = virement?.Statut ?? "En attente",
                    EstExclu = p.EstExclu 
                });
            }

            // Propriétaire
            var virementProprio = virements?.FirstOrDefault(v => v.UtilisateurId == cagnotte.Proprietaire.utilisateurId);
            int totalParticipants = cagnotte.Participant.Count(p => !p.EstExclu) + 1; // Exclut les participants exclus pour le calcul
            double montantTotal = cagnotte.montant_mensuel * totalParticipants;

            var now = DateTime.Now;
            int moisDemande = now.Month;
            int anneeDemande = now.Year;

            var dto = new CagnotteDetailsDto
            {
                Id = cagnotte.id,
                nom = cagnotte.nom,
                DateCreation = cagnotte.date_creation,
                DateLimite = cagnotte.DateLimite, // Use database value directly
                MontantMensuel = cagnotte.montant_mensuel,
                MontantTotal = montantTotal,
                Proprietaire = new ParticipantDto
                {
                    Id = cagnotte.Proprietaire.utilisateurId,
                    Nom = cagnotte.Proprietaire.nom,
                    prenom = cagnotte.Proprietaire.prénom,
                    Role = "Propriétaire",
                    EstEffectue = virementProprio != null && virementProprio.Statut == "Réussi",
                    StatutVirement = virementProprio?.Statut ?? "En attente",
                    EstExclu = false 
                },
                Participants = participantsList
            };
            await _context.SaveChangesAsync();

            return Ok(dto);
        }
        
        [HttpPost("{id}/participants")]
        public async Task<IActionResult> AjouterParticipant(int id, [FromBody] AjouterParticipantRequest request)
        {
            try
            {
                Console.WriteLine($"AjouterParticipant - CagnotteId: {id}, UtilisateurId: {request.UtilisateurId}, Role: {request.Role}");

                var cagnotte = await _context.Cagnotte.FindAsync(id);
                if (cagnotte == null)
                {
                    Console.WriteLine("Cagnotte introuvable");
                    return NotFound("Cagnotte introuvable");
                }

                var httpClient = _httpClientFactory.CreateClient("UtilisateurService");
                var response = await httpClient.GetAsync($"/api/Utilisateur/{request.UtilisateurId}");
                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"Utilisateur avec ID {request.UtilisateurId} non trouvé");
                    return BadRequest($"Utilisateur avec ID {request.UtilisateurId} non trouvé");
                }

                var utilisateur = await response.Content.ReadFromJsonAsync<utilisateur>();

                Console.WriteLine($"Utilisateur trouvé : ID {utilisateur.utilisateurId}");

                var existingParticipant = await _context.Participant
                    .FirstOrDefaultAsync(p => p.CagnotteId == id && p.UtilisateurId == request.UtilisateurId);
                if (existingParticipant != null)
                {
                    Console.WriteLine($"Utilisateur ID {request.UtilisateurId} déjà participant de la cagnotte {id}");
                    return Ok(new { message = "Utilisateur déjà participant de cette cagnotte" });
                }

                var participant = new Participant
                {
                    CagnotteId = id,
                    UtilisateurId = request.UtilisateurId,
                    role = request.Role
                };

                _context.Participant.Add(participant);

                var nombreTotalParticipants = _context.Participant
                    .Count(p => p.CagnotteId == id && !p.EstExclu) + 1;

                cagnotte.montant_total = cagnotte.montant_mensuel * nombreTotalParticipants;

                await _context.SaveChangesAsync();

                var notificationClient = _httpClientFactory.CreateClient("NotificationService");

                // 🔔 Notification de bienvenue pour le nouvel utilisateur
                var welcomeNotif = new
                {
                    utilisateurIds = new List<int> { request.UtilisateurId },
                    cagnotteId = id,
                    type = "ajoutparticipant",
                    message = $"Bienvenue dans la cagnotte '{cagnotte.nom}' !"
                };

                var welcomeResponse = await notificationClient.PostAsJsonAsync("/api/notification/create", welcomeNotif);
                if (!welcomeResponse.IsSuccessStatusCode)
                {
                    var content = await welcomeResponse.Content.ReadAsStringAsync();
                    Console.WriteLine($"Échec de l'envoi de notification de bienvenue à l'utilisateur {request.UtilisateurId}: {content}");
                }

                // 🔔 Notification pour les autres participants
                var autresParticipants = await _context.Participant
                    .Where(p => p.CagnotteId == id && p.UtilisateurId != request.UtilisateurId && !p.EstExclu)
                    .ToListAsync();

                foreach (var autre in autresParticipants)
                {
                    var notifRequest = new
                    {
                        utilisateurIds = new List<int> { autre.UtilisateurId },
                        cagnotteId = id,
                        type = "ajoutparticipant",
                        message = $"Un nouveau participant a rejoint la cagnotte '{cagnotte.nom}' !"
                    };

                    var responseNotif = await notificationClient.PostAsJsonAsync("/api/notification/create", notifRequest);
                    if (!responseNotif.IsSuccessStatusCode)
                    {
                        var content = await responseNotif.Content.ReadAsStringAsync();
                        Console.WriteLine($"Échec de l'envoi de notification à l'utilisateur {autre.UtilisateurId}: {content}");
                    }
                    else
                    {
                        Console.WriteLine($"Notification envoyée avec succès à l'utilisateur {autre.UtilisateurId}");
                    }
                }

                Console.WriteLine("Participant ajouté avec succès");
                return Ok(new { message = "Participant ajouté" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur dans AjouterParticipant : {ex.Message}, InnerException: {ex.InnerException?.Message}");
                return StatusCode(500, new { message = "Erreur interne", detail = ex.Message });
            }
        }
        
        [HttpPost("{cagnotteId}/exclure-participant")]

        public async Task<IActionResult> ExclureParticipant(int cagnotteId, [FromBody] ExclusionRequest request)
        {
            Console.WriteLine($"Received request: CagnotteId={cagnotteId}, UtilisateurId={request.UtilisateurId}, EstExclu={request.EstExclu}");
            var participant = await _context.Participant
            .FirstOrDefaultAsync(p => p.CagnotteId == cagnotteId && p.UtilisateurId == request.UtilisateurId);

            if (participant == null)
            {
                Console.WriteLine($"Participant not found: CagnotteId={cagnotteId}, UtilisateurId={request.UtilisateurId}");
                return NotFound("Participant non trouvé dans cette cagnotte.");
            }
            Console.WriteLine($"Found participant: UtilisateurId={participant.UtilisateurId}, EstExclu={participant.EstExclu}");

            participant.EstExclu = request.EstExclu; // Mettre à jour EstExclu
            await _context.SaveChangesAsync();

            Console.WriteLine($"Updated participant: UtilisateurId={participant.UtilisateurId}, EstExclu={participant.EstExclu}");
            return Ok(new { Message = "Statut d'exclusion mis à jour" });
        }

        private async Task SendNotificationAsync(int cagnotteId, string message, string type, string token = null)
        {
            var logger = _logger; // Ensure _logger is injected

            // Récupérer les détails de la cagnotte directement depuis la base de données
            var cagnotte = await _context.Cagnotte
                .Include(c => c.Participant)
                .ThenInclude(p => p.Utilisateur)
                .Include(c => c.Proprietaire)
                .FirstOrDefaultAsync(c => c.id == cagnotteId);

            if (cagnotte == null)
            {
                _logger.LogError("Cagnotte {CagnotteId} introuvable", cagnotteId);
                return;
            }

            if (cagnotte.Participant == null)
            {
                _logger.LogWarning("Participants manquants pour la cagnotte {CagnotteId}", cagnotteId);
                return;
            }

            // Mappez les données vers CagnotteDetailsDto si nécessaire
            var cagnotteDetails = new CagnotteDetailsDto
            {
                Proprietaire = new ParticipantDto { Id = cagnotte.Proprietaire.utilisateurId },
                Participants = cagnotte.Participant.Select(p => new ParticipantDto { Id = p.UtilisateurId }).ToList()
            };

            // Construire la liste des utilisateurs (participants + propriétaire)
            var utilisateurIds = cagnotteDetails.Participants.Select(p => p.Id).Concat(new[] { cagnotteDetails.Proprietaire.Id }).ToList();

            // Préparer la requête de notification
            var notificationRequest = new NotificationRequest
            {
                CagnotteId = cagnotteId,
                UtilisateurIds = utilisateurIds,
                Type = type,
                Message = message
            };

            // Envoyer la notification au NotificationService
            var notificationClient = _httpClientFactory.CreateClient("NotificationService");
            Console.WriteLine($"NotificationClient BaseAddress: {notificationClient.BaseAddress}");
            if (!string.IsNullOrEmpty(token))
                notificationClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));

            var notificationUri = "api/notifications";
            Console.WriteLine($"Calling NotificationService at: {notificationClient.BaseAddress}{notificationUri}");
            var notificationContent = new StringContent(JsonSerializer.Serialize(notificationRequest), Encoding.UTF8, "application/json");
            var notificationResponse = await notificationClient.PostAsync(notificationUri, notificationContent);

            if (!notificationResponse.IsSuccessStatusCode)
            {
                var errorContent = await notificationResponse.Content.ReadAsStringAsync();
                _logger.LogError("Échec de l'envoi de la notification pour la cagnotte {CagnotteId}: {StatusCode}, Error: {Error}", cagnotteId, notificationResponse.StatusCode, errorContent);
            }
        }

        [HttpGet("{cagnotteId}/participants")]
        public async Task<IActionResult> GetParticipants(int cagnotteId)
        {
            var participants = await _context.Participant
                .Where(p => p.CagnotteId == cagnotteId)
                .Include(p => p.Utilisateur)
                .Select(p => new
                {
                    utilisateurId = p.UtilisateurId,
                    nom = p.Utilisateur.nom,
                    prenom = p.Utilisateur.prénom,
                    estExclu = p.EstExclu
                })
                .ToListAsync();

            return Ok(participants);
        }


    }
}
