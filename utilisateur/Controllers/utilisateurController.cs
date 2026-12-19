using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using utilisateur.models;
using RegisterRequestModel = utilisateur.models.RegisterRequest;
using LoginRequestModel = utilisateur.models.LoginRequest;
using ResetPasswordRequest = utilisateur.models.ResetPasswordRequest;
using Newtonsoft.Json;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using utilisateur.services;
using System.Net.Http;
using utilisateur.Dtos;
using Microsoft.AspNetCore.Authorization;

namespace utilisateur.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UtilisateurController : ControllerBase
    {
        private readonly utilisateurDbContext _context;
        private readonly HttpClient _httpClient;
       private readonly PasswordResetEmailService _emailService;
        private readonly PasswordService _passwordService;


        public UtilisateurController(utilisateurDbContext utilisateurDbContext, IHttpClientFactory httpClientFactory, PasswordResetEmailService emailService,PasswordService passwordService)
        {
            Console.WriteLine("utilisateurController instancié !");

            _context = utilisateurDbContext;
            _emailService = emailService;
            _httpClient = httpClientFactory.CreateClient("ParrainageService");
            _passwordService = passwordService;
        }
        
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequestModel request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return BadRequest(new { message = "Validation échouée", errors });
            }
            if (request.MotDePasse != request.ConfirmerMotDePasse)
            {
                ModelState.AddModelError("ConfirmerMotDePasse", "Les mots de passe ne correspondent pas.");
                return BadRequest(ModelState);
            }
            if (_context.utilisateur.Any(u => u.email == request.Email))
                return BadRequest("Email déjà utilisé.");

            var nouvelUtilisateur = new Utilisateur
            {
                nom = request.Nom,
                prénom = request.Prenom,
                email = request.Email,
                RIB = request.RIB
            };
            var passwordHasher = new PasswordHasher<Utilisateur>();
            nouvelUtilisateur.mot_de_passe = passwordHasher.HashPassword(nouvelUtilisateur, request.MotDePasse);

            _context.utilisateur.Add(nouvelUtilisateur);
            await _context.SaveChangesAsync();
            // Gérer le token d'invitation si présent

            return Ok(new { utilisateurId = nouvelUtilisateur.utilisateurId });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequestModel request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var utilisateur = await _context.utilisateur.FirstOrDefaultAsync(u => u.email == request.Email);

            if (utilisateur == null)
                return Unauthorized("Email ou mot de passe invalide");

            var passwordHasher = new PasswordHasher<Utilisateur>();
            var result = passwordHasher.VerifyHashedPassword(utilisateur, utilisateur.mot_de_passe, request.MotDePasse);

            if (result == PasswordVerificationResult.Failed)
                return Unauthorized("Email ou mot de passe invalide");

            //  Création des claims
            var claims = new[]
            {
        new Claim(ClaimTypes.NameIdentifier, utilisateur.utilisateurId.ToString()),
        new Claim(ClaimTypes.Email, utilisateur.email)
    };

            var jwtSettings = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json")
    .Build()
    .GetSection("Jwt");

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: jwtSettings["Issuer"],
                audience: jwtSettings["Audience"],
                claims: claims,
                expires: DateTime.Now.AddHours(2),
                signingCredentials: creds
            );


            var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

            return Ok(new
            {
                Message = "Connexion réussie",
                Token = tokenString,
                Nom = utilisateur.nom,
                Prenom = utilisateur.prénom,
                Email = utilisateur.email
            });
        }
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            try
            {
                var utilisateur = _context.utilisateur.FirstOrDefault(u => u.email == request.Email);
                if (utilisateur == null)
                    return NotFound("Utilisateur introuvable.");

                // Activer le flag mot de passe oublié
                utilisateur.MotDePasseOublie = true;
                await _context.SaveChangesAsync();

                var resetLink = $"http://localhost:4200/reset-password?email={request.Email}";
                var emailBody = $"<p>Bonjour,</p><p>Veuillez cliquer sur ce lien pour réinitialiser votre mot de passe : <a href='{resetLink}'>Réinitialiser mon mot de passe</a></p>";

                
                await _emailService.SendEmailAsync(
                     request.Email,
                     "Réinitialisation de votre mot de passe",
                     emailBody
                 );
                return Ok(new { Message = "Lien de réinitialisation envoyé par email." });

            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Erreur interne : {ex.Message}");
            }

        }
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            var utilisateur = _context.utilisateur.FirstOrDefault(u => u.email == request.Email);
            if (utilisateur == null)
                return NotFound("Utilisateur introuvable.");
            var passwordHasher = new PasswordHasher<Utilisateur>();
            utilisateur.mot_de_passe = passwordHasher.HashPassword(utilisateur, request.NewPassword);

            utilisateur.MotDePasseOublie = false;
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Mot de passe réinitialisé avec succès." });
        }
        [HttpGet("{id}")]
        public async Task<IActionResult> GetUtilisateur(int id)
        {
            var utilisateur = await _context.utilisateur.FindAsync(id);
            if (utilisateur == null)
                return NotFound();

            return Ok(new UtilisateurDto
            {
                Id = utilisateur.utilisateurId,
                Nom = utilisateur.nom,
                Prenom = utilisateur.prénom,
                RIB = utilisateur.RIB
            });
        }
        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> GetUtilisateurConnecte()
        {
            var utilisateurId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));
            var utilisateur = await _context.utilisateur.FindAsync(utilisateurId);
            if (utilisateur == null)
                return NotFound("Utilisateur non trouvé.");

            return Ok(new
            {
                Id = utilisateur.utilisateurId,
                Nom = utilisateur.nom,
                Prenom = utilisateur.prénom,
                Email = utilisateur.email,
                rib = utilisateur.RIB
            });
        }
        [Authorize]
        [HttpPut("modifier-email")]
        public async Task<IActionResult> ModifierEmail([FromBody] UpdateEmailRequest request)
        {
            var utilisateurId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));
            var utilisateur = await _context.utilisateur.FindAsync(utilisateurId);
            if (utilisateur == null)
                return NotFound("Utilisateur non trouvé.");

            utilisateur.email = request.NouvelEmail;
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Email mis à jour avec succès." });
        }

        [Authorize]
        [HttpPut("modifier-mot-de-passe")]
        public async Task<IActionResult> ModifierMotDePasse([FromBody] UpdatePasswordRequest request)
        {
            var utilisateurId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));
            var utilisateur = await _context.utilisateur.FindAsync(utilisateurId); if (utilisateur == null)
                return NotFound("Utilisateur non trouvé.");
            if (utilisateur == null)
                return NotFound("Utilisateur non trouvé.");

            if (request.NouveauMotDePasse != request.ConfirmerMotDePasse)
                return BadRequest("Le nouveau mot de passe et sa confirmation ne correspondent pas.");

            var passwordHasher = new PasswordHasher<Utilisateur>();
            var result = passwordHasher.VerifyHashedPassword(utilisateur, utilisateur.mot_de_passe, request.AncienMotDePasse);
            Console.WriteLine($"Résultat vérification : {result}");

            if (result == PasswordVerificationResult.Failed)
                return BadRequest("Ancien mot de passe incorrect.");

            utilisateur.mot_de_passe = passwordHasher.HashPassword(utilisateur, request.NouveauMotDePasse);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Mot de passe mis à jour avec succès." });
        }
        [Authorize]
        [HttpPut("modifier-rib")]
        public async Task<IActionResult> ModifierRib([FromBody] UpdateRibRequest request)
        {
            var utilisateurId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));
            var utilisateur = await _context.utilisateur.FindAsync(utilisateurId);

            if (utilisateur == null)
                return NotFound("Utilisateur non trouvé.");

            utilisateur.RIB = request.NouveauRib;
            await _context.SaveChangesAsync();

            return Ok(new { Message = "RIB mis à jour avec succès." });
        }
      
        [HttpGet("test-di-direct")]
        public IActionResult TestDIDirect([FromServices] PasswordResetEmailService emailService)
        {
            return Ok("PasswordResetEmailService résolu directement.");
        }
        [HttpPost("password")]
        public async Task<IActionResult> password([FromBody] ForgotPasswordRequest request)
        {
            try
            {
                var utilisateur = _context.utilisateur.FirstOrDefault(u => u.email == request.Email);
                if (utilisateur == null)
                    return NotFound("Utilisateur introuvable.");

                // Activer le flag mot de passe oublié
                utilisateur.MotDePasseOublie = true;
                await _context.SaveChangesAsync();

                var resetLink = $"http://localhost:4200/reset-password?email={request.Email}";
                var emailBody = $"<p>Bonjour,</p><p>Veuillez cliquer sur ce lien pour réinitialiser votre mot de passe : <a href='{resetLink}'>Réinitialiser mon mot de passe</a></p>";


                await _passwordService.SendEmailAsync(
      request.Email,
      "Réinitialisation de votre mot de passe",
      emailBody
  );
                return Ok(new { Message = "Lien de réinitialisation envoyé par email." });

            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Erreur interne : {ex.Message}");
            }

        }
        [HttpPost("verifier-email")]
        public async Task<IActionResult> VerifierEmail([FromBody] VerifierEmailRequest request)
        {
            if (string.IsNullOrEmpty(request.Email))
                return BadRequest(new { message = "L'email est requis." });

            var utilisateur = await _context.utilisateur.AnyAsync(u => u.email == request.Email);
            return Ok(new { exists = utilisateur });
        }

        [HttpPost("verifier-mot-de-passe")]
        public async Task<IActionResult> VerifierMotDePasse([FromBody] VerifierMotDePasseRequest request)
        {
            if (string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.MotDePasse))
                return BadRequest(new { message = "L'email et le mot de passe sont requis." });

            var utilisateur = await _context.utilisateur.FirstOrDefaultAsync(u => u.email == request.Email);
            if (utilisateur == null)
                return Ok(new { valid = false, message = "Utilisateur introuvable." });

            var passwordHasher = new PasswordHasher<Utilisateur>();
            var result = passwordHasher.VerifyHashedPassword(utilisateur, utilisateur.mot_de_passe, request.MotDePasse);

            return Ok(new { valid = result == PasswordVerificationResult.Success });
        }
    }





}
