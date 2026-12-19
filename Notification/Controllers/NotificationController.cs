using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Notification.Model;
using System.Text.Json;
namespace Notification.Controllers

{
    [Route("api/notification")]
    
    [ApiController]
    public class NotificationController : ControllerBase
    {
        private readonly NotificationDbContext _context;
        private readonly HttpClient _httpClient;
        private readonly string _CagnotteServiceUrl = "http://localhost:5139";
        private readonly ILogger<NotificationController> _logger;
        public NotificationController(NotificationDbContext context,IHttpClientFactory httpClientFactory, ILogger<NotificationController> logger)
        {
            _context = context;
            _httpClient = httpClientFactory.CreateClient();
            _httpClient.BaseAddress = new Uri(_CagnotteServiceUrl);
            _logger = logger;
        }
        [HttpPost("create")]
        public async Task<IActionResult> CreateNotification([FromBody] NotificationRequest request)
        {
            _logger.LogInformation("Requête reçue pour POST api/Notification/create: {Payload}", JsonSerializer.Serialize(request));
            if (request == null || request.UtilisateurIds == null || !request.UtilisateurIds.Any())
                return BadRequest("UtilisateurIds manquant ou vide.");
            string message =await  GenerateMessage(request.Type, request.CagnotteId, request.MoisIndex ?? 0);
            foreach (var utilisateurId in request.UtilisateurIds)
            {
                var notification = new Notifications
                {
                    UtilisateurId = utilisateurId,
                    CagnotteId = request.CagnotteId,
                    Type = request.Type,
                    Message = request.Message ?? message
,
                    DateEnvoi = DateTime.UtcNow, // Définir au moment de la sauvegarde
                    EstLue = false
                };
                _context.Notifications.Add(notification);
            }
            try
            {
                await _context.SaveChangesAsync();
                return Ok(new { Message = "Notifications enregistrées avec succès." });
            }
            catch (DbUpdateException ex)
            {
                // Gérer les erreurs liées à la contrainte FOREIGN KEY
                if (ex.InnerException?.Message.Contains("FOREIGN KEY") == true)
                {
                    return BadRequest("Un ou plusieurs UtilisateurIds ne sont pas valides. Assurez-vous qu'ils existent dans la table utilisateur.");
                }
                throw; // Relancer les autres exceptions
            }

           
        }
        [Authorize]
        // Endpoint pour envoyer une notification à un seul utilisateur
        [HttpPost("envoyer")]
        public async Task<IActionResult> Envoyer([FromBody] Notifications notification)
        {
            if (notification == null)
                return BadRequest("La notification est manquante.");

            if (string.IsNullOrEmpty(notification.Message) && !string.IsNullOrEmpty(notification.Type))
            {
                notification.Message = await GenerateMessage(notification.Type, notification.CagnotteId, 0); // MoisIndex par défaut à 0
            }

            if (string.IsNullOrEmpty(notification.Message))
                return BadRequest("Le message est manquant ou ne peut pas être généré.");

            notification.DateEnvoi = DateTime.UtcNow; // Définir au moment de la sauvegarde
            _context.Notifications.Add(notification);

            try
            {
                await _context.SaveChangesAsync();
                return Ok(new { Message = "Notification enregistrée avec succès." });
            }
            catch (DbUpdateException ex)
            {
                if (ex.InnerException?.Message.Contains("FOREIGN KEY") == true)
                {
                    return BadRequest($"L'UtilisateurId {notification.UtilisateurId} n'est pas valide. Assurez-vous qu'il existe dans la table utilisateur.");
                }
                throw;
            }
        }
        [Authorize]
        [HttpGet("{utilisateurId}")]
        public async Task<IActionResult> GetByUtilisateur(int utilisateurId)
        {
            var notifs = await _context.Notifications
                .Where(n => n.UtilisateurId == utilisateurId)
                .OrderByDescending(n => n.DateEnvoi)
                .ToListAsync();
            return Ok(notifs);
        }
        private async Task<string> GenerateMessage(string type, int cagnotteId, int moisIndex)
        {
            if (string.IsNullOrEmpty(type))
                return "Aucun type spécifié.";

            return type.ToLower() switch
            {
                "virement" => await  GenerateVirementMessage(cagnotteId, moisIndex),
                "ajoutparticipant" => GenerateAjoutParticipantMessage(cagnotteId),
                "distribution" => "La distribution est faite.",
                "demandepriorite" => await GenerateDemandePrioriteMessage(cagnotteId),

                _ => $"Type inconnu : {type}. Message par défaut."
            };

        }
        private async Task<string> GenerateDemandePrioriteMessage(int cagnotteId)
        {
            try
            {
                var response = await _httpClient.GetAsync($"api/Cagnotte/{cagnotteId}");
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Échec de la récupération des détails de la cagnotte {CagnotteId}: {StatusCode}", cagnotteId, response.StatusCode);
                    return "Une nouvelle demande prioritaire a été soumise.";
                }

                var content = await response.Content.ReadAsStringAsync();
                var cagnotte = JsonSerializer.Deserialize<CagnotteDto>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                return $"Une nouvelle demande prioritaire a été soumise pour la cagnotte '{cagnotte?.nom ?? "inconnue"}'.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la génération du message de demande prioritaire pour cagnotte {CagnotteId}: {Message}", cagnotteId, ex.Message);
                return "Une nouvelle demande prioritaire a été soumise.";
            }
        }
        private async Task<string> GenerateVirementMessage(int cagnotteId, int moisIndex)
        {
            // Appeler l'endpoint de Cagnotte pour récupérer la date limite
            var response = await _httpClient.GetAsync($"api/Cagnotte/{cagnotteId}/date-limite/{moisIndex}");
            if (!response.IsSuccessStatusCode)
                return "Il faut que tu fasses ton virement, date limite inconnue.";

            var content = await response.Content.ReadAsStringAsync();
            var dateLimiteData = JsonSerializer.Deserialize<dynamic>(content);
            if (dateLimiteData == null || dateLimiteData.dateLimite == null)
                return "Il faut que tu fasses ton virement, date limite inconnue.";

            if (!DateTime.TryParse(dateLimiteData.dateLimite.ToString(), out DateTime dateLimite))
                return "Il faut que tu fasses ton virement, date limite invalide.";

            int joursRestants = (dateLimite - DateTime.UtcNow).Days;
            if (joursRestants < 2)
                return "Il faut que tu fasses ton virement, la date limite est dépassée.";
            return $"Il faut que tu fasses ton virement, il reste {joursRestants} jours pour la distribution.";
        }
        private string GenerateAjoutParticipantMessage(int cagnotteId)
        {
            // Placeholder : à implémenter avec une vraie logique si nécessaire
            string nomCagnotte = "Cagnotte Test"; // Remplacez par une vraie logique si disponible
            return $"Il y a un nouveau membre au nom de {nomCagnotte ?? "cagnotte inconnue"}.";
        }
        [Authorize]
        [HttpGet("{utilisateurId}/all")]
        public async Task<IActionResult> GetNotifications(int utilisateurId, [FromQuery] int page = 1, [FromQuery] int pageSize = 5)
        {
            try
            {
                Console.WriteLine($"Début de GetNotifications pour utilisateurId: {utilisateurId}");
                // Compter le nombre total de notifications
                var totalCount = await _context.Notifications
                    .CountAsync(n => n.UtilisateurId == utilisateurId);

                var notifications = await _context.Notifications
                    .Where(n => n.UtilisateurId == utilisateurId)
                    .OrderByDescending(n => n.DateEnvoi)
                    .Skip((page - 1) * pageSize) // Ignorer les éléments des pages précédentes
                    .Take(pageSize)
                    .ToListAsync();

                Console.WriteLine($"Notifications récupérées: {notifications.Count}");
                return Ok(new
                {
                    Notifications = notifications,
                    TotalCount = totalCount,
                    CurrentPage = page,
                    PageSize = pageSize
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur dans GetNotifications: {ex.Message}");
                Console.WriteLine($"StackTrace: {ex.StackTrace}");
                return StatusCode(500, new { error = "Erreur serveur", details = ex.Message });
            }
        }
        [Authorize]
        [HttpGet("{utilisateurId}/unread-count")]
        public async Task<IActionResult> GetUnreadNotificationsCount(int utilisateurId)
        {
            var count = await _context.Notifications
                .CountAsync(n => n.UtilisateurId == utilisateurId && !n.EstLue);

            return Ok(count);
        }
        [Authorize]
        [HttpPost("{utilisateurId}/marquer-comme-lues")]
        public async Task<IActionResult> MarquerCommeLues(int utilisateurId)
        {
            var notifs = await _context.Notifications
                .Where(n => n.UtilisateurId == utilisateurId && !n.EstLue)
                .ToListAsync();

            foreach (var notif in notifs)
                notif.EstLue = true;

            await _context.SaveChangesAsync();
            return Ok("Notifications marquées comme lues.");
        }
        [Authorize]
        [HttpDelete("{id}/delete")]
        public async Task<IActionResult> DeleteNotification(int id)
        {
            var notification = await _context.Notifications.FindAsync(id);
            if (notification == null) return NotFound();

            _context.Notifications.Remove(notification);
            await _context.SaveChangesAsync();
            return NoContent();
        }
        [Authorize]
        [HttpPost("delete-multiple")]
        public async Task<IActionResult> DeleteMultiple([FromBody] List<int> ids)
        {
            var notifications = _context.Notifications.Where(n => ids.Contains(n.Id));
            _context.Notifications.RemoveRange(notifications);
            await _context.SaveChangesAsync();
            return NoContent();
        }
        [Authorize]
        [HttpPost("{id}/mark-read")]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            var notification = await _context.Notifications.FindAsync(id);
            if (notification == null) return NotFound();

            notification.EstLue = true;
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Notification marquée comme lue." });
        }

    }
}
