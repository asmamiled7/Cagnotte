using Notifications.Models;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Notifications.Services
{
    public class NotificationService
    {
        private readonly NotificationDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger _logger;

        public NotificationService(NotificationDbContext context, IHttpClientFactory httpClientFactory, ILogger logger)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task SendNotificationAsync(int userId, string message)
        {
            var notification = new Notification
            {
                UtilisateurId = userId,
                Message = message,
                DateEnvoi = DateTime.UtcNow,
                EstLue = false
            };
            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();
            _logger.LogInformation("Notification envoyée à l'utilisateur {UserId}: {Message}", userId, message);
        }

        public async Task SendToAllParticipantsAsync(int cagnotteId, string message)
        {
            var client = _httpClientFactory.CreateClient("PaiementService");
            var response = await client.GetAsync($"details-complets/{cagnotteId}");
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                var details = JsonSerializer.Deserialize<Dictionary<string, object>>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                var userIds = new List<int>();
                if (details.TryGetValue("proprietaire", out var proprietaireObj))
                {
                    var proprietaire = proprietaireObj as Dictionary<string, object>;
                    if (proprietaire != null && proprietaire.TryGetValue("id", out var propId))
                    {
                        userIds.Add(Convert.ToInt32(propId));
                    }
                }

                if (details.TryGetValue("participants", out var participantsObj))
                {
                    var participants = participantsObj as List<object>;
                    if (participants != null)
                    {
                        foreach (var participant in participants)
                        {
                            var participantDict = participant as Dictionary<string, object>;
                            if (participantDict != null && participantDict.TryGetValue("id", out var participantId))
                            {
                                userIds.Add(Convert.ToInt32(participantId));
                            }
                        }
                    }
                }

                foreach (var userId in userIds.Distinct())
                {
                    await SendNotificationAsync(userId, message);
                }
            }
        }

        public async Task NotifyUserForAllCagnottesAsync(int userId)
        {
            var client = _httpClientFactory.CreateClient("PaiementService");
            var response = await client.GetAsync($"user/{userId}/cagnottes");

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Erreur lors de la récupération des cagnottes pour l'utilisateur {UserId}", userId);
                return;
            }

            var content = await response.Content.ReadAsStringAsync();
            var cagnotteIds = JsonSerializer.Deserialize<List<int>>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (cagnotteIds == null || !cagnotteIds.Any())
            {
                await SendNotificationAsync(userId, "Vous n'êtes inscrit à aucune cagnotte.");
                return;
            }

            var messageBuilder = new StringBuilder();
            messageBuilder.AppendLine("Mises à jour sur vos cagnottes :");

            foreach (var cagnotteId in cagnotteIds)
            {
                var detailsResponse = await client.GetAsync($"details-complets/{cagnotteId}");
                if (detailsResponse.IsSuccessStatusCode)
                {
                    var detailsContent = await detailsResponse.Content.ReadAsStringAsync();
                    var details = JsonSerializer.Deserialize<Dictionary<string, object>>(detailsContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (details.TryGetValue("dateLimite", out var dateLimiteObj))
                    {
                        var dateLimite = DateTime.Parse(dateLimiteObj.ToString());
                        var daysUntilDeadline = (dateLimite - DateTime.UtcNow).Days;
                        if (daysUntilDeadline <= 7 && daysUntilDeadline >= 0)
                        {
                            messageBuilder.AppendLine($" - Cagnotte {cagnotteId} : Il reste {daysUntilDeadline} jour(s) avant la date limite. Faites votre virement !");
                        }

                        var daysUntilDistribution = (dateLimite.AddDays(4) - DateTime.UtcNow).Days;
                        if (daysUntilDistribution <= 7 && daysUntilDistribution > 0)
                        {
                            messageBuilder.AppendLine($" - Cagnotte {cagnotteId} : Distribution dans {daysUntilDistribution} jour(s).");
                        }
                    }
                }
            }

            var message = messageBuilder.ToString();
            if (message != "Mises à jour sur vos cagnottes :\n")
            {
                await SendNotificationAsync(userId, message);
            }
        }
    }
}
