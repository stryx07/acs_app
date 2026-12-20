using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Stocko.Models;

namespace Stocko.Controllers;

// Authentification : connexion, inscription (toujours un compte User),
// déconnexion et page d'accès refusé.
// Mots de passe : PBKDF2 SHA-256, 600 000 itérations, sel aléatoire de
// 16 octets, comparaison en temps constant. Jamais de mot de passe en clair,
// ni en base ni dans les journaux.
public class CompteController : Controller
{
    private const int Iterations = 600_000;
    private const int TailleSel = 16;
    private const int TailleHash = 32;

    private readonly string _connectionString;

    public CompteController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion DefaultConnection est absente de la configuration.");
    }

    // GET: /Compte/Connexion
    [AllowAnonymous]
    public IActionResult Connexion(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Accueil");
        }

        ViewBag.ReturnUrl = returnUrl;
        return View(new ConnexionViewModel());
    }

    // POST: /Compte/Connexion
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Connexion(ConnexionViewModel modele, string? returnUrl)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(modele);
        }

        Utilisateur? utilisateur = null;

        using (var connection = new SqlConnection(_connectionString))
        {
            connection.Open();

            const string sql = @"
                SELECT Id, Nom, Email, MotDePasseHash, Sel, Role, DateCreation
                FROM Utilisateur
                WHERE Email = @Email";

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@Email", modele.Email.Trim());

            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                utilisateur = new Utilisateur
                {
                    Id = reader.GetInt32(0),
                    Nom = reader.GetString(1),
                    Email = reader.GetString(2),
                    MotDePasseHash = reader.GetString(3),
                    Sel = reader.GetString(4),
                    Role = reader.GetString(5),
                    DateCreation = reader.GetDateTime(6)
                };
            }
        }

        // Message générique : on ne dit jamais si c'est l'e-mail ou le mot
        // de passe qui est faux (anti-énumération des comptes).
        if (utilisateur == null ||
            !VerifierMotDePasse(modele.MotDePasse, utilisateur.Sel, utilisateur.MotDePasseHash))
        {
            ModelState.AddModelError(string.Empty,
                "E-mail ou mot de passe incorrect.");
            ViewBag.ReturnUrl = returnUrl;
            return View(modele);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, utilisateur.Id.ToString()),
            new(ClaimTypes.Name, utilisateur.Nom),
            new(ClaimTypes.Email, utilisateur.Email),
            new(ClaimTypes.Role, utilisateur.Role)
        };
        var identite = new ClaimsIdentity(
            claims, CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identite));

        TempData["Succes"] = $"Bienvenue, {utilisateur.Nom}.";

        // Redirection locale uniquement (jamais vers un site externe).
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Accueil");
    }

    // GET: /Compte/Inscription
    [AllowAnonymous]
    public IActionResult Inscription()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Accueil");
        }

        return View(new InscriptionViewModel());
    }

    // POST: /Compte/Inscription
    // Crée toujours un compte User : le rôle n'est jamais lu du formulaire.
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Inscription(InscriptionViewModel modele)
    {
        if (!ModelState.IsValid)
        {
            return View(modele);
        }

        string email = modele.Email.Trim();

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        // Pré-contrôle : e-mail déjà utilisé ?
        using (var controle = new SqlCommand(
                   "SELECT COUNT(*) FROM Utilisateur WHERE Email = @Email", connection))
        {
            controle.Parameters.AddWithValue("@Email", email);
            if ((int)controle.ExecuteScalar() > 0)
            {
                ModelState.AddModelError(nameof(modele.Email),
                    "Un compte existe déjà avec cet e-mail. Connectez-vous.");
                return View(modele);
            }
        }

        var (hash, sel) = HacherMotDePasse(modele.MotDePasse);

        const string sql = @"
            INSERT INTO Utilisateur (Nom, Email, MotDePasseHash, Sel, Role)
            VALUES (@Nom, @Email, @MotDePasseHash, @Sel, 'User')";

        try
        {
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@Nom", modele.Nom.Trim());
            command.Parameters.AddWithValue("@Email", email);
            command.Parameters.AddWithValue("@MotDePasseHash", hash);
            command.Parameters.AddWithValue("@Sel", sel);
            command.ExecuteNonQuery();
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            // Double envoi du formulaire : la contrainte UNIQUE a tranché.
            ModelState.AddModelError(nameof(modele.Email),
                "Un compte existe déjà avec cet e-mail. Connectez-vous.");
            return View(modele);
        }

        TempData["Succes"] =
            "Compte créé. Connectez-vous pour commencer vos achats.";
        return RedirectToAction(nameof(Connexion));
    }

    // POST: /Compte/Deconnexion
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deconnexion()
    {
        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        TempData["Succes"] = "Vous êtes déconnecté. À bientôt !";
        return RedirectToAction("Index", "Catalogue");
    }

    // GET: /Compte/AccesRefuse
    [AllowAnonymous]
    public IActionResult AccesRefuse()
    {
        return View();
    }

    // Hache un mot de passe avec un sel aléatoire neuf.
    // Retourne (hash, sel) encodés en Base64 pour le stockage en base.
    private static (string Hash, string Sel) HacherMotDePasse(string motDePasse)
    {
        byte[] sel = RandomNumberGenerator.GetBytes(TailleSel);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            motDePasse, sel, Iterations, HashAlgorithmName.SHA256, TailleHash);
        return (Convert.ToBase64String(hash), Convert.ToBase64String(sel));
    }

    // Vérifie un mot de passe en recalculant le hash avec le sel stocké,
    // puis en comparant en temps constant.
    private static bool VerifierMotDePasse(
        string motDePasse, string selBase64, string hashBase64)
    {
        byte[] sel = Convert.FromBase64String(selBase64);
        byte[] hashAttendu = Convert.FromBase64String(hashBase64);
        byte[] hashCalcule = Rfc2898DeriveBytes.Pbkdf2(
            motDePasse, sel, Iterations, HashAlgorithmName.SHA256, TailleHash);
        return CryptographicOperations.FixedTimeEquals(hashCalcule, hashAttendu);
    }
}
