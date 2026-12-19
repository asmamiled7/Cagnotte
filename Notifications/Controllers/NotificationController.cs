using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Notifications.Models;

namespace Notifications.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class NotificationController : ControllerBase
    {
        private readonly NotificationDbContext _context;

        public NotificationController(NotificationDbContext context)
        {
            _context = context;
        }
        [HttpPost]
        public async Task<IActionResult> CreateNotification([FromBody] NotificationRequest request)
        {
            if (request == null || request.UtilisateurIds == null || !request.UtilisateurIds.Any())
                return BadRequest("UtilisateurIds manquant ou vide.");

            foreach (var utilisateurId in request.UtilisateurIds)
            {
                var notification = new Notification
                {
                    UtilisateurId = utilisateurId,
                    CagnotteId = request.CagnotteId,
                    Type = request.Type,
                    Message = request.Message,
                    DateEnvoi = DateTime.UtcNow, // Définir au moment de la sauvegarde
                    EstLue = false
                };
                _context.Notifications.Add(notification);
            }

            await _context.SaveChangesAsync();
            return Ok(new { Message = "Notifications enregistrées avec succès." });
        }

        // Endpoint pour envoyer une notification à un seul utilisateur
        [HttpPost("envoyer")]
        public async Task<IActionResult> Envoyer([FromBody] Notification notification)
        {
            if (notification == null || string.IsNullOrEmpty(notification.Message))
                return BadRequest("La notification ou le message est manquant.");

            notification.DateEnvoi = DateTime.UtcNow; // Définir au moment de la sauvegarde
            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Notification enregistrée avec succès." });
        }

        [HttpGet("{utilisateurId}")]
        public async Task<IActionResult> GetByUtilisateur(int utilisateurId)
        {
            var notifs = await _context.Notifications
                .Where(n => n.UtilisateurId == utilisateurId)
                .OrderByDescending(n => n.DateEnvoi)
                .ToListAsync();
            return Ok(notifs);
        }
    }


}

