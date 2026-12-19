using Azure.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using parrainage.interfaces;
using parrainage.models;
using System;
using System.Net.Http;
using System.Text.Json;

namespace parrainage.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class InvitationController : ControllerBase

    {
        private readonly ParrainageDbContext _context;
        private readonly IEmailService _emailService;
        
        private readonly IHttpClientFactory _httpClientFactory;


        public InvitationController(ParrainageDbContext ParrainageDbContext, IHttpClientFactory clientFactory, IEmailService emailService)
        {
            _context = ParrainageDbContext;
            _emailService = emailService;
          
            _httpClientFactory = clientFactory;
        }
        [HttpPost("send")]
        public async Task<IActionResult> SendInvitation([FromBody] InvitationRequest request)
        {
            try
            {
                var utilisateurClient = _httpClientFactory.CreateClient("UtilisateurService");

                // Récupérer les informations du parrain via le microservice Utilisateur
                var parrainResponse = await utilisateurClient.GetAsync($"/api/utilisateur/{request.ParrainId}");
                if (!parrainResponse.IsSuccessStatusCode)
                {
                    return BadRequest("Parrain introuvable");
                }
                var parrainData = JsonSerializer.Deserialize<UtilisateurDto>(await parrainResponse.Content.ReadAsStringAsync(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                var token = Guid.NewGuid().ToString();
                var invitation = new Invitation
                {
                    Token = token,
                    CagnotteId = request.CagnotteId,
                    ParrainId = request.ParrainId,
                    EmailInvite = request.EmailInvite,
                    EstUtilise = false,
                    DateExpiration = DateTime.UtcNow.AddDays(7)
                };

                _context.Invitations.Add(invitation);
                await _context.SaveChangesAsync();

                var link = $"http://localhost:4200/invitation?token={token}";

                // Si un email est fourni, envoyer l'invitation par email
                if (!string.IsNullOrEmpty(request.EmailInvite))
                {
                    var subject = "Invitation à rejoindre une cagnotte";
                    var body = $"<p>Votre ami <strong>{parrainData.Nom}</strong> vous invite à rejoindre une cagnotte. <a href='{link}'>Cliquez ici pour vous inscrire</a></p>";
                    await _emailService.SendInvitationEmail(request.EmailInvite, subject, body);
                }

                return Ok(new { message = "Lien généré", lienInvitation = link });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Erreur lors de l'enregistrement",
                    error = ex.Message,
                    inner = ex.InnerException?.Message
                });
            }
        }
        [HttpGet("check-token")]
        public async Task<IActionResult> CheckToken([FromQuery] string token)
        {
            Console.WriteLine($"Token reçu : {token}");
            var invitation = await _context.Invitations.FirstOrDefaultAsync(i => i.Token == token );

            Console.WriteLine($"Invitation trouvée : {invitation != null}, Expiration : {invitation?.DateExpiration}");

            if (invitation == null || (invitation.DateExpiration != null && invitation.DateExpiration < DateTime.UtcNow))
            {
                Console.WriteLine($"DateExpiration: {invitation?.DateExpiration}, Now: {DateTime.UtcNow}");
                return BadRequest("Token invalide ou expiré");
            }
            var utilisateurClient = _httpClientFactory.CreateClient("UtilisateurService");
            var parrainResponse = await utilisateurClient.GetAsync($"/api/utilisateur/{invitation.ParrainId}");
            if (!parrainResponse.IsSuccessStatusCode)
            {
                return BadRequest("Parrain introuvable");
            }
            var parrainData = JsonSerializer.Deserialize<UtilisateurDto>(await parrainResponse.Content.ReadAsStringAsync(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return Ok(new { invitation.EmailInvite, invitation.ParrainId, invitation.CagnotteId });
        }

        [HttpPost("confirm")]
        public async Task<IActionResult> ConfirmInvitation([FromBody] ConfirmInvitationRequest request)
        {
            try
            {
                Console.WriteLine($"ConfirmInvitation - Token: {request.Token}, InviteId: {request.InviteId}");

                var invitation = await _context.Invitations.FirstOrDefaultAsync(i => i.Token == request.Token);
                if (invitation == null)
                {
                    Console.WriteLine("Token invalide ou déjà utilisé:aucune invitation trouvée dans la base de données");
                    return BadRequest("Token invalide : : aucune invitation trouvée");
                }
                Console.WriteLine($"Invitation trouvée - EstUtilise: {invitation.EstUtilise}, DateExpiration: {invitation.DateExpiration}");
                if (invitation.DateExpiration != null && invitation.DateExpiration < DateTime.UtcNow)
                {
                    Console.WriteLine($"Token expiré - DateExpiration: {invitation.DateExpiration}, Now: {DateTime.UtcNow}");
                    return BadRequest("Token expiré");
                }
                var existingParrainage = await _context.parrainage
            .FirstOrDefaultAsync(p => p.cagnotte_id == invitation.CagnotteId && p.invité_id == request.InviteId);
                if (existingParrainage != null)
                {
                    return Ok("Utilisateur déjà inscrit à cette cagnotte.");
                }

                var parrainage = new Parrainage
                {
                    parrain_id = invitation.ParrainId,
                    invité_id = request.InviteId,
                    cagnotte_id = invitation.CagnotteId
                };

                _context.parrainage.Add(parrainage); // Problème potentiel ici
                await _context.SaveChangesAsync();


                Console.WriteLine($"Ajout du participant - UtilisateurId: {request.InviteId}, CagnotteId: {invitation.CagnotteId}");
                var cagnotteClient = _httpClientFactory.CreateClient("CagnotteService");
                var response = await cagnotteClient.PostAsync($"/api/cagnotte/{invitation.CagnotteId}/participants", JsonContent.Create(new
                {
                    utilisateurId = request.InviteId,
                    role = "Participant"
                }));
                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"Erreur lors de l'ajout du participant : {error}");
                    return StatusCode((int)response.StatusCode, new { message = "Erreur lors de l'ajout du participant", detail = error });
                }

              

                Console.WriteLine("Parrainage enregistré avec succès");
                return Ok(new { parrainId = invitation.ParrainId, cagnotteId = invitation.CagnotteId });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur dans ConfirmInvitation : {ex.Message}, InnerException: {ex.InnerException?.Message}");
                return StatusCode(500, new { message = "Erreur interne", detail = ex.Message });
            }



        }






    }
}

