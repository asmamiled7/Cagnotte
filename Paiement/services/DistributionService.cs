using Microsoft.EntityFrameworkCore;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Paiement.interfaces;
using Paiement.models;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text;
using System.Net.Http.Headers;

using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Connections;
namespace Paiement.services
{
    public class DistributionService : IDistributionService
    {
        private readonly PaiementDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;

        private readonly ILogger _logger;

        public DistributionService(PaiementDbContext context, IHttpClientFactory httpClientFactory, ILogger<DistributionService> logger)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<IActionResult> ExecuteDistribution(int cagnotteId, string token)
        {
            _logger.LogInformation("Début de ExecuteDistribution pour cagnotte {CagnotteId}", cagnotteId);
            // Empêche une distribution multiple dans le même mois
            var dejaDistribueCeMois = await _context.Distribution
                .AnyAsync(d => d.CagnotteId == cagnotteId &&
                               d.DateDistribution.Month == DateTime.UtcNow.Month &&
                               d.DateDistribution.Year == DateTime.UtcNow.Year);

            if (dejaDistribueCeMois)
            {
                _logger.LogWarning("Distribution déjà effectuée ce mois-ci pour la cagnotte {CagnotteId}", cagnotteId);
                return new BadRequestObjectResult($"La distribution pour la cagnotte {cagnotteId} a déjà été effectuée ce mois-ci.");
            }
            try
            {
                var cagnotteDetails = await GetCagnotteDetailsAsync(cagnotteId, token);
                _logger.LogInformation("Détails de la cagnotte {CagnotteId} récupérés: {Details}", cagnotteId, JsonSerializer.Serialize(cagnotteDetails));
                if (cagnotteDetails == null || cagnotteDetails.Participants == null)
                    return new BadRequestObjectResult($"Impossible de récupérer les détails de la cagnotte {cagnotteId}");
                await CheckVirementNotifications(cagnotteId, cagnotteDetails, token);

                var cagnotte = await _context.Cagnotte.FirstOrDefaultAsync(c => c.Id == cagnotteId);
                if (cagnotte == null)
                    return new NotFoundObjectResult($"Cagnotte {cagnotteId} introuvable");

                var dateDistribution = DateTime.UtcNow;
                var participantsEligibles = await GetParticipantsEligiblesAsync(cagnotteId, cagnotteDetails, token);
                if (!participantsEligibles.Any())
                    return new BadRequestObjectResult($"Aucun participant éligible pour la cagnotte {cagnotteId}");

                var (beneficiaireId, parPriorite) = await DéterminerBénéficiaireAsync(cagnotteId, cagnotteDetails, participantsEligibles, token);
                if (beneficiaireId == null)
                {
                    _logger.LogError("Aucun bénéficiaire déterminé pour la cagnotte {CagnotteId}. Participants éligibles : {Count}", cagnotteId, participantsEligibles.Count);
                    return new BadRequestObjectResult($"Distribution impossible pour la cagnotte {cagnotteId}");
                }
                int nombreParticipants = cagnotteDetails.Participants.Count + 1; // +1 pour le propriétaire
                double montantTotal = cagnotte.montant_mensuel * nombreParticipants;

               
                    using var transaction = await _context.Database.BeginTransactionAsync();
                    try
                    {
                        var distribution = new Distribution
                        {
                            CagnotteId = cagnotteId,
                            BeneficiaireId = beneficiaireId.Value,
                            DateDistribution = dateDistribution,
                            Montant = montantTotal,
                            ParPriorite = parPriorite
                        };
                        _context.Distribution.Add(distribution);

                        var historique = new DistributionHistorique
                        {
                            CagnotteId = cagnotteId,
                            BeneficiaireId = beneficiaireId.Value,
                            Montant = montantTotal,
                            DateDistribution = dateDistribution,
                            ParPriorite = parPriorite // Utiliser ParPriorite au lieu de TypeDistribution
                        };
                        _context.DistributionHistorique.Add(historique);

                        await _context.SaveChangesAsync();

                    // Vérifie que le bénéficiaire n’a pas déjà reçu une distribution pour cette cagnotte
                    bool dejaDistribue = await _context.Virement.AnyAsync(v =>
                        v.CagnotteId == cagnotteId &&
                        v.UtilisateurId == beneficiaireId &&
                        v.TypeVirement == "Distribution");

                    if (dejaDistribue)
                    {
                        await transaction.RollbackAsync();
                        return new BadRequestObjectResult($"L'utilisateur {beneficiaireId} a déjà reçu la distribution pour cette cagnotte.");
                    }

                    var virementEffectue = await TraiterVirementSortantAsync(cagnotte, beneficiaireId.Value, dateDistribution, token, montantTotal);
                    _logger.LogInformation("Résultat de TraiterVirementSortantAsync pour cagnotte {CagnotteId}, bénéficiaire {BeneficiaireId}: {VirementEffectue}", cagnotteId, beneficiaireId, virementEffectue);
                    if (!virementEffectue)

                        throw new Exception("Échec du virement final");
                    await transaction.CommitAsync();

                    _logger.LogInformation("Transaction validée pour cagnotte {CagnotteId}", cagnotteId);
                    _logger.LogInformation("Avant l'appel à EnvoyerNotificationDistributionAsync pour cagnotte {CagnotteId}, bénéficiaire {BeneficiaireId}", cagnotteId, beneficiaireId);


                    await EnvoyerNotificationDistributionAsync(cagnotteId, beneficiaireId.Value, cagnotteDetails.Participants, cagnotteDetails.Proprietaire.Id, token, cagnotteDetails);
                    _logger.LogInformation("Après l'appel à EnvoyerNotificationDistributionAsync pour cagnotte {CagnotteId}", cagnotteId);

                 
                    }
                    catch (Exception ex)
                    {
                        await transaction.RollbackAsync();
                        _logger.LogError(ex, "Erreur lors de la distribution pour la cagnotte {CagnotteId}", cagnotteId);
                        return new ObjectResult(new { message = $"Erreur interne: {ex.Message}" }) { StatusCode = 500 };
                    }

                

                string message = await GénérerMessageDistributionAsync(dateDistribution, beneficiaireId.Value, (double)cagnotte.montant_mensuel);
                return new OkObjectResult(new { message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la distribution pour la cagnotte {CagnotteId}", cagnotteId);
                return new ObjectResult(new { message = $"Erreur interne: {ex.Message}" }) { StatusCode = 500 };
            }
        }

        private async Task<CagnotteDetailsDto?> GetCagnotteDetailsAsync(int cagnotteId, string token)
        {
            var client = _httpClientFactory.CreateClient("CagnotteService");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
            var response = await client.GetAsync($"details-complets/{cagnotteId}");

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("Erreur Cagnotte {CagnotteId}: {StatusCode} - {Error}", cagnotteId, response.StatusCode, errorContent);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync();
            _logger.LogInformation("Réponse brute de CagnotteService pour cagnotte {CagnotteId}: {Content}", cagnotteId, content);
            return JsonSerializer.Deserialize<CagnotteDetailsDto>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }

        private async Task<List<ParticipantDto>> GetParticipantsEligiblesAsync(int cagnotteId, CagnotteDetailsDto cagnotteDetails, string token)
        {
            var client = _httpClientFactory.CreateClient("CagnotteService");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));

            var participants = new List<ParticipantDto> { cagnotteDetails.Proprietaire };
            participants.AddRange(cagnotteDetails.Participants);

            foreach (var participant in participants.ToList())
            {
                var virements = await _context.Virement
                    .Where(v => v.UtilisateurId == participant.Id && v.CagnotteId == cagnotteId)
                    .ToListAsync();

                if (!virements.Any() || virements.Any(v => v.Statut != "Réussi"))
                {
                    participants.Remove(participant);

                    var exclusionPayload = JsonSerializer.Serialize(new { UtilisateurId = participant.Id, EstExclu = true });
                    await client.PostAsync($"{cagnotteId}/exclure-participant",
                        new StringContent(exclusionPayload, Encoding.UTF8, "application/json"));
                }
            }

            return participants;
        }
        private async Task<(int?, bool)> TirageAléatoire(List<ParticipantDto> eligibles)
        {
            if (!eligibles.Any())
            {
                _logger.LogWarning("Aucun participant éligible pour le tirage aléatoire");
                return (null, false);
            }

            var random = new Random();
            var beneficiaire = eligibles[random.Next(eligibles.Count)];
            _logger.LogInformation("Bénéficiaire sélectionné par tirage aléatoire : Utilisateur {UtilisateurId}", beneficiaire.Id);
            return (beneficiaire.Id, false); // Bénéficiaire par tirage aléatoire
        }
        private async Task<(int?, bool)> DéterminerBénéficiaireAsync(int cagnotteId, CagnotteDetailsDto details, List<ParticipantDto> eligibles, string token)
        {
            var prioriteClient = _httpClientFactory.CreateClient("PrioriteService");
            prioriteClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));

            var response = await prioriteClient.GetAsync($"cagnotte/{cagnotteId}");
            if (!response.IsSuccessStatusCode)
            { _logger.LogWarning("Échec de la récupération des demandes prioritaires pour cagnotte {CagnotteId}: {StatusCode}", cagnotteId, response.StatusCode);
                return await TirageAléatoire(eligibles);
            } 

            var content = await response.Content.ReadAsStringAsync();
            _logger.LogInformation("Réponse JSON reçue pour cagnotte {CagnotteId}: {Content}", cagnotteId, content);
            if (string.IsNullOrEmpty(content) || content.Trim() == "null")
            {
                _logger.LogWarning("Aucune demande prioritaire trouvée pour cagnotte {CagnotteId}", cagnotteId);
                return await TirageAléatoire(eligibles);
            }

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var responseData = JsonSerializer.Deserialize<DemandePrioritaireResponse>(content, options);
            var demandes = responseData?.Values ?? new List<DemandePrioritaireDto>();
            if (demandes == null)
            {
                _logger.LogError("Désérialisation échouée pour cagnotte {CagnotteId}. Contenu : {Content}", cagnotteId, content);
                return await TirageAléatoire(eligibles);
            }
            // Vérifier chaque demande prioritaire
            foreach (var demande in demandes)
            {
                var voteResp = await prioriteClient.GetAsync($"resultat-votes/{demande.Id}");
                if (!voteResp.IsSuccessStatusCode)
                {
                    _logger.LogError("Échec de la récupération des votes pour demande {DemandeId}: {StatusCode}", demande.Id, voteResp.StatusCode);
                    continue; // Passer à la demande suivante ou au tirage aléatoire
                }

                var voteContent = await voteResp.Content.ReadAsStringAsync();
                var voteResult = JsonSerializer.Deserialize<VoteResult>(voteContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                int total = details.Participants.Count + 1; // Nombre total de participants (incluant le propriétaire)
                double percent = (double)voteResult.Acceptes / total * 100;

                if (percent >= 70)
                {
                    await prioriteClient.PostAsync($"{demande.Id}/approuver", null);
                    // Vérifier si le bénéficiaire a déjà reçu une distribution ce mois-ci
                    var distribExistante = await _context.Distribution
                        .AnyAsync(d => d.CagnotteId == cagnotteId &&
                                       d.BeneficiaireId == demande.UtilisateurId &&
                                       d.DateDistribution.Month == DateTime.UtcNow.Month &&
                                       d.DateDistribution.Year == DateTime.UtcNow.Year);

                    if (!distribExistante)
                    {
                        _logger.LogInformation("Demande prioritaire {DemandeId} approuvée pour utilisateur {UtilisateurId}", demande.Id, demande.UtilisateurId);
                        return (demande.UtilisateurId, true); // Bénéficiaire par priorité
                    }
                }
            }

            // Aucune demande prioritaire approuvée, procéder au tirage aléatoire
            _logger.LogInformation("Aucune demande prioritaire approuvée pour cagnotte {CagnotteId}, tirage aléatoire parmi {Count} participants", cagnotteId, eligibles.Count);
            return await TirageAléatoire(eligibles);


        }

        private async Task<bool> TraiterVirementSortantAsync(Cagnotte cagnotte, int beneficiaireId, DateTime dateDistribution, string token, double montantTotal)
        {
            _logger.LogInformation("Début de TraiterVirementSortantAsync pour cagnotte {CagnotteId}, bénéficiaire {BeneficiaireId}, montant {MontantTotal}", cagnotte.Id, beneficiaireId, montantTotal);
            try { 
                var userClient = _httpClientFactory.CreateClient("UtilisateurService");
                userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
                _logger.LogInformation("Appel à UtilisateurService pour utilisateur {BeneficiaireId}", beneficiaireId);
                var response = await userClient.GetAsync($"{beneficiaireId}");

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogError("Erreur lors de la récupération de l'utilisateur {BeneficiaireId}: {StatusCode}, Contenu: {ErrorContent}", beneficiaireId, response.StatusCode, errorContent);
                    return false;
                }

            var userContent = await response.Content.ReadAsStringAsync();
                _logger.LogInformation("Réponse de UtilisateurService pour utilisateur {BeneficiaireId}: {Content}", beneficiaireId, userContent);
                var beneficiaire = JsonSerializer.Deserialize<UtilisateurDto>(userContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (beneficiaire == null || string.IsNullOrEmpty(beneficiaire.RIB)) {
                    _logger.LogError("RIB manquant pour le bénéficiaire {BeneficiaireId}", beneficiaireId); 
                    return false; }

                var virementExistant = await _context.Virement.AnyAsync(v =>
               v.CagnotteId == cagnotte.Id &&
               v.UtilisateurId == beneficiaireId &&
               v.TypeVirement == "Distribution");
                _logger.LogInformation("Virement existant pour bénéficiaire {BeneficiaireId} dans cagnotte {CagnotteId}: {Existe}", beneficiaireId, cagnotte.Id, virementExistant);
                if (virementExistant)
                {
                    _logger.LogInformation("Virement déjà existant pour le bénéficiaire {BeneficiaireId} dans la cagnotte {CagnotteId}", beneficiaireId, cagnotte.Id);
                    return true; // Considère comme succès (idempotence)
                }
                var virement = new Virement
                {
                    UtilisateurId = beneficiaireId,
                    CagnotteId = cagnotte.Id,
                    RIBEmetteur = cagnotte.RIB,
                    RIBDestinataire = beneficiaire.RIB,
                    Montant = montantTotal,
                    Statut = "Réussi",
                    DateVirement = dateDistribution,
                    TypeVirement = "Distribution"
                };

                _context.Virement.Add(virement);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Virement enregistré pour bénéficiaire {BeneficiaireId} dans la cagnotte {CagnotteId}", beneficiaireId, cagnotte.Id);
              

                var cagnotteClient = _httpClientFactory.CreateClient("CagnotteService");
                cagnotteClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
                var distributionPayload = JsonSerializer.Serialize(new
                {
                    BeneficiaireId = beneficiaireId,
                    Montant = cagnotte.montant_total,
                    DateDistribution = dateDistribution
                });
            
            return true;
        }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur inattendue lors du traitement du virement pour {BeneficiaireId}", beneficiaireId);
                return false;
            }
        }

        private Task<string> GénérerMessageDistributionAsync(DateTime dateDistribution, int beneficiaireId, double montant)
        {
            var joursRestants = (int)Math.Ceiling((dateDistribution - DateTime.UtcNow).TotalDays);
            return Task.FromResult(
                joursRestants > 0
                    ? $"Distribution planifiée pour l'utilisateur {beneficiaireId}. Montant total: {montant}, Date: {dateDistribution:dd/MM/yyyy}. Il reste {joursRestants} jour(s)."
                    : $"Distribution effectuée pour l'utilisateur {beneficiaireId}. Montant total: {montant}, Date: {dateDistribution:dd/MM/yyyy}."
            );
        }



        public async Task CheckDateLimiteNotifications(string token)
        {
            var cagnottes = await _context.Cagnotte.ToListAsync();

            foreach (var cagnotte in cagnottes)
            {
                var details = await GetCagnotteDetailsAsync(cagnotte.Id, token);
                if (details == null || details.Participants == null) continue;

                var dateDistribution = details.DateLimite.AddDays(4);
                var joursRestants = (int)Math.Ceiling((dateDistribution - DateTime.UtcNow).TotalDays);

                if (joursRestants > 0 && joursRestants <= 7)
                {
                    var message = $"Il reste {joursRestants} jour(s) avant la distribution de la cagnotte {cagnotte.Id}.";
                    var request = new NotificationRequest
                    {
                        CagnotteId = cagnotte.Id,
                        UtilisateurIds = details.Participants.Select(p => p.Id).Concat(new[] { details.Proprietaire.Id }),
                        Type = "DateLimite",
                        Message = message
                    };
                    var content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
                    var client = _httpClientFactory.CreateClient("NotificationService");
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
                    var response = await client.PostAsync("create", content);

                    if (!response.IsSuccessStatusCode)
                        _logger.LogError("Échec de l'envoi de la notification pour la cagnotte {CagnotteId}: {StatusCode}", cagnotte.Id, response.StatusCode);
                }
            }
        }

        private async Task CheckVirementNotifications(int cagnotteId, CagnotteDetailsDto details, string token)
        {
            var participants = new List<ParticipantDto> { details.Proprietaire };
            participants.AddRange(details.Participants);

            foreach (var participant in participants)
            {
                var dejaVire = await _context.Virement
                    .AnyAsync(v => v.UtilisateurId == participant.Id && v.CagnotteId == cagnotteId &&
                                   v.DateVirement.Month == DateTime.UtcNow.Month &&
                                   v.DateVirement.Year == DateTime.UtcNow.Year && v.TypeVirement == "Virement");

                if (!dejaVire)
                {
                    var joursRestants = (int)Math.Ceiling((details.DateLimite - DateTime.UtcNow).TotalDays);
                    var message = $"Il reste {joursRestants} jour(s) pour effectuer votre virement pour la cagnotte {cagnotteId}.";
                    var request = new NotificationRequest
                    {
                        CagnotteId = cagnotteId,
                        UtilisateurIds = new[] { participant.Id },
                        Type = "Virement",
                        Message = message
                    };
                    var content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
                    var client = _httpClientFactory.CreateClient("NotificationService");
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
                    var response = await client.PostAsync("create", content);

                    if (!response.IsSuccessStatusCode)
                        _logger.LogError("Échec de l'envoi de la notification pour l'utilisateur {UtilisateurId}: {StatusCode}", participant.Id, response.StatusCode);
                }
            }
        }

        private async Task EnvoyerNotificationDistributionAsync(int cagnotteId, int beneficiaireId, IEnumerable<ParticipantDto> participants, int proprietaireId, string token , CagnotteDetailsDto cagnotteDetails)
        {
            _logger.LogInformation("Début de EnvoyerNotificationDistributionAsync pour cagnotte {CagnotteId}, bénéficiaire {BeneficiaireId}", cagnotteId, beneficiaireId);
            var utilisateurs = participants.Select(p => p.Id).Append(proprietaireId);
            _logger.LogInformation("Utilisateurs à notifier pour cagnotte {CagnotteId}: {UtilisateurIds}", cagnotteId, string.Join(", ", utilisateurs));

            var cagnotte = await _context.Cagnotte.FirstOrDefaultAsync(c => c.Id == cagnotteId);
            var cagnotteName = cagnotte?.nom?.Trim() ?? cagnotteDetails?.nom?.Trim() ?? $"Cagnotte {cagnotteId}";
            _logger.LogInformation("Nom de la cagnotte {CagnotteId}: {CagnotteName}", cagnotteId, cagnotteName);
            // Fetch user details to get the beneficiary's name
            var userClient = _httpClientFactory.CreateClient("UtilisateurService");
            userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
            _logger.LogInformation("Appel à UtilisateurService pour utilisateur {BeneficiaireId}", beneficiaireId);
            var userResponse = await userClient.GetAsync($"{beneficiaireId}");
           
            string beneficiaireName = $"Utilisateur {beneficiaireId}";
            //string beneficiaireName = $"Utilisateur {beneficiaireId}";
            if (userResponse.IsSuccessStatusCode)
            {
                var userContent = await userResponse.Content.ReadAsStringAsync();
                _logger.LogInformation("Réponse de UtilisateurService pour utilisateur {BeneficiaireId}: {Content}", beneficiaireId, userContent);
                try
                {
                    var beneficiaire = JsonSerializer.Deserialize<UtilisateurDto>(userContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (beneficiaire != null)
                    {
                        beneficiaireName = (!string.IsNullOrWhiteSpace(beneficiaire.prenom) ? beneficiaire.prenom :
                                          !string.IsNullOrWhiteSpace(beneficiaire.Nom) ? beneficiaire.Nom :
                                          $"Utilisateur {beneficiaireId}").Trim();
                        _logger.LogInformation("Nom du bénéficiaire {BeneficiaireId}: {BeneficiaireName} (prenom: {Prenom}, nom: {Nom})",
                            beneficiaireId, beneficiaireName, beneficiaire.prenom ?? "null", beneficiaire.Nom ?? "null");
                    }
                    else
                    {
                        _logger.LogWarning("Désérialisation de UtilisateurDto a retourné null pour utilisateur {BeneficiaireId}", beneficiaireId);
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogError(ex, "Erreur de désérialisation pour utilisateur {BeneficiaireId}", beneficiaireId);
                }
            }
            else
            {
                var errorContent = await userResponse.Content.ReadAsStringAsync();
                _logger.LogWarning("Échec de la récupération de l'utilisateur {BeneficiaireId}: {StatusCode}, Contenu: {ErrorContent}", beneficiaireId, userResponse.StatusCode, errorContent);
            }

            var message = $"Une nouvelle distribution a été réalisée pour la cagnotte {cagnotteName}. " +
                          $"L'utilisateur {beneficiaireName} a reçu le montant de la cagnotte.";

            var request = new NotificationRequest
            {
                CagnotteId = cagnotteId,
                UtilisateurIds = utilisateurs,
                Type = "Distribution",
                Message = message
            };

            try
            {
                var client = _httpClientFactory.CreateClient("NotificationService");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", ""));
                var content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
                _logger.LogInformation("Envoi de la requête à NotificationService: URL=api/Notification, Payload={Payload}", JsonSerializer.Serialize(request));
                var response = await client.PostAsync("create", content); // Corrigé ici

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogWarning("Échec de l'envoi de la notification pour la cagnotte {CagnotteId}: {StatusCode}, Contenu: {ErrorContent}. La distribution continue.",
                        cagnotteId, response.StatusCode, errorContent);
                }
                else
                {
                    _logger.LogInformation("Notification envoyée avec succès pour la cagnotte {CagnotteId}", cagnotteId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur inattendue lors de l'envoi de la notification pour la cagnotte {CagnotteId}", cagnotteId);
            }
            _logger.LogInformation("Fin de EnvoyerNotificationDistributionAsync pour cagnotte {CagnotteId}", cagnotteId);
        }

    }
}
