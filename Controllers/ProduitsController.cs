using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Stocko.Models;

namespace Stocko.Controllers;

// Gestion des produits en ADO.NET connecté (SQL direct, paramètres nommés).
// Par défaut seuls les produits actifs sont affichés ; un produit ne peut
// être archivé que si son stock est à 0, et restauré ensuite si besoin.
// Actif n'est jamais lié depuis les formulaires : 1 à la création,
// inchangé en modification, modifié uniquement par Archiver / Restaurer.
// Réservé à l\'administrateur : contrôle complet de l\'application.
[Authorize(Roles = "Admin")]
public class ProduitsController : Controller
{
    private readonly string _connectionString;
    private readonly IWebHostEnvironment _environnement;

    // Images téléversées par l'admin : formats et taille strictement limités.
    private const long TailleMaxImage = 2 * 1024 * 1024; // 2 Mo
    private static readonly string[] ExtensionsImage =
        { ".jpg", ".jpeg", ".png", ".webp" };

    public ProduitsController(IConfiguration configuration,
        IWebHostEnvironment environnement)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion DefaultConnection est absente de la configuration.");
        _environnement = environnement;
    }

    // GET: /Produits/Index?recherche=...&categorieId=...&statut=...&tri=...
    // statut : actifs (défaut), archives, tous. tri : nom, prix, quantite, valeur.
    public IActionResult Index(string? recherche, int? categorieId, string? statut, string? tri)
    {
        // Valeurs par défaut et protection contre les valeurs inconnues.
        statut = statut is "archives" or "tous" ? statut : "actifs";
        tri = tri is "prix" or "quantite" or "valeur" ? tri : "nom";
        recherche = string.IsNullOrWhiteSpace(recherche) ? null : recherche.Trim();

        // Le tri vient d'une liste fermée (jamais du texte saisi par
        // l'utilisateur) : aucun risque d'injection SQL ici.
        string ordre = tri switch
        {
            "prix" => "p.Prix ASC, p.Nom ASC",
            "quantite" => "p.Quantite ASC, p.Nom ASC",
            "valeur" => "(p.Prix * p.Quantite) DESC, p.Nom ASC",
            _ => "p.Nom ASC"
        };

        var produits = new List<Produit>();

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        string sql = $@"
            SELECT p.Id, p.Nom, p.Prix, p.Quantite, p.CategorieId, p.FournisseurId,
                   p.Actif, c.Nom, f.Nom, p.ImageUrl
            FROM Produit p
            INNER JOIN Categorie c ON c.Id = p.CategorieId
            INNER JOIN Fournisseur f ON f.Id = p.FournisseurId
            WHERE (@Recherche IS NULL OR p.Nom LIKE '%' + @Recherche + '%')
              AND (@CategorieId IS NULL OR p.CategorieId = @CategorieId)
              AND (@Statut = 'tous'
                   OR (@Statut = 'actifs' AND p.Actif = 1)
                   OR (@Statut = 'archives' AND p.Actif = 0))
            ORDER BY {ordre}";

        using (var command = new SqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue("@Recherche",
                (object?)recherche ?? DBNull.Value);
            command.Parameters.AddWithValue("@CategorieId",
                (object?)categorieId ?? DBNull.Value);
            command.Parameters.AddWithValue("@Statut", statut);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                produits.Add(LireProduit(reader));
            }
        }

        // Listes et filtres renvoyés à la vue pour garder l'état du formulaire.
        ViewBag.Categories = new SelectList(ChargerCategories(connection),
            "Id", "Nom", categorieId);
        ViewBag.Recherche = recherche;
        ViewBag.CategorieId = categorieId;
        ViewBag.Statut = statut;
        ViewBag.Tri = tri;

        return View(produits);
    }

    // GET: /Produits/Details/5
    public IActionResult Details(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var produit = ChargerProduit(connection, id);
        if (produit == null)
        {
            return NotFound();
        }

        return View(produit);
    }

    // GET: /Produits/Create
    public IActionResult Create()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        RemplirListes(connection);

        return View(new Produit());
    }

    // POST: /Produits/Create
    // L'image est optionnelle : fichier validé côté serveur (extension,
    // taille), enregistré sous un nom aléatoire, jamais le nom d'origine.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Produit produit, IFormFile? image)
    {
        string? erreurImage = ValiderImage(image);
        if (erreurImage != null)
        {
            ModelState.AddModelError("image", erreurImage);
        }

        if (!ModelState.IsValid)
        {
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            RemplirListes(connection, produit.CategorieId, produit.FournisseurId);
            return View(produit);
        }

        string? imageUrl = image is { Length: > 0 }
            ? await EnregistrerImageAsync(image)
            : null;

        try
        {
            using var connection = new SqlConnection(_connectionString);
            connection.Open();

            // Actif est forcé à 1 : la valeur éventuellement envoyée par le
            // formulaire est ignorée.
            const string sql = @"
                INSERT INTO Produit (Nom, Prix, Quantite, CategorieId, FournisseurId, Actif, ImageUrl)
                VALUES (@Nom, @Prix, @Quantite, @CategorieId, @FournisseurId, 1, @ImageUrl)";

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@Nom", produit.Nom.Trim());
            command.Parameters.AddWithValue("@Prix", produit.Prix);
            command.Parameters.AddWithValue("@Quantite", produit.Quantite);
            command.Parameters.AddWithValue("@CategorieId", produit.CategorieId);
            command.Parameters.AddWithValue("@FournisseurId", produit.FournisseurId);
            command.Parameters.AddWithValue("@ImageUrl",
                (object?)imageUrl ?? DBNull.Value);
            command.ExecuteNonQuery();
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            // Clé étrangère invalide : catégorie ou fournisseur inexistant.
            SupprimerUpload(imageUrl);
            ModelState.AddModelError(string.Empty,
                "La catégorie ou le fournisseur choisi n'existe plus. Veuillez réessayer.");
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            RemplirListes(connection, produit.CategorieId, produit.FournisseurId);
            return View(produit);
        }

        TempData["Succes"] = $"Le produit « {produit.Nom.Trim()} » a été créé.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Produits/Edit/5
    public IActionResult Edit(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var produit = ChargerProduit(connection, id);
        if (produit == null)
        {
            return NotFound();
        }

        RemplirListes(connection, produit.CategorieId, produit.FournisseurId);
        return View(produit);
    }

    // POST: /Produits/Edit/5
    // Sans nouveau fichier, l'image actuelle est conservée. Avec un nouveau
    // fichier validé, l'ancien téléversement remplacé est supprimé (jamais
    // les images de démonstration).
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Produit produit, IFormFile? image)
    {
        if (id != produit.Id)
        {
            return NotFound();
        }

        Produit? existant;
        using (var connection = new SqlConnection(_connectionString))
        {
            connection.Open();
            existant = ChargerProduit(connection, id);
        }

        if (existant == null)
        {
            return NotFound();
        }

        // L'image affichée reste celle en base, jamais une valeur du formulaire.
        produit.ImageUrl = existant.ImageUrl;

        string? erreurImage = ValiderImage(image);
        if (erreurImage != null)
        {
            ModelState.AddModelError("image", erreurImage);
        }

        if (!ModelState.IsValid)
        {
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            RemplirListes(connection, produit.CategorieId, produit.FournisseurId);
            return View(produit);
        }

        string? nouvelleImageUrl = image is { Length: > 0 }
            ? await EnregistrerImageAsync(image)
            : null;
        string? imageUrlFinale = nouvelleImageUrl ?? existant.ImageUrl;

        int lignes;
        try
        {
            using var connection = new SqlConnection(_connectionString);
            connection.Open();

            // Actif n'est pas dans le UPDATE : l'archivage ne se fait que
            // par les actions dédiées Archiver / Restaurer.
            const string sql = @"
                UPDATE Produit
                SET Nom = @Nom, Prix = @Prix, Quantite = @Quantite,
                    CategorieId = @CategorieId, FournisseurId = @FournisseurId,
                    ImageUrl = @ImageUrl
                WHERE Id = @Id";

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@Nom", produit.Nom.Trim());
            command.Parameters.AddWithValue("@Prix", produit.Prix);
            command.Parameters.AddWithValue("@Quantite", produit.Quantite);
            command.Parameters.AddWithValue("@CategorieId", produit.CategorieId);
            command.Parameters.AddWithValue("@FournisseurId", produit.FournisseurId);
            command.Parameters.AddWithValue("@ImageUrl",
                (object?)imageUrlFinale ?? DBNull.Value);
            command.Parameters.AddWithValue("@Id", produit.Id);
            lignes = command.ExecuteNonQuery();
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            SupprimerUpload(nouvelleImageUrl);
            ModelState.AddModelError(string.Empty,
                "La catégorie ou le fournisseur choisi n'existe plus. Veuillez réessayer.");
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            RemplirListes(connection, produit.CategorieId, produit.FournisseurId);
            return View(produit);
        }

        if (lignes == 0)
        {
            SupprimerUpload(nouvelleImageUrl);
            return NotFound();
        }

        if (nouvelleImageUrl != null)
        {
            SupprimerUpload(existant.ImageUrl);
        }

        TempData["Succes"] = $"Le produit « {produit.Nom.Trim()} » a été modifié.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Produits/Archiver/5
    // Un produit ne peut être archivé que si son stock est à 0.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Archiver(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            UPDATE Produit SET Actif = 0
            WHERE Id = @Id AND Actif = 1 AND Quantite = 0";

        int lignes;
        using (var command = new SqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue("@Id", id);
            lignes = command.ExecuteNonQuery();
        }

        if (lignes == 1)
        {
            TempData["Succes"] = "Le produit a été archivé.";
            return RedirectToAction(nameof(Index));
        }

        // Aucune ligne modifiée : on explique pourquoi.
        var produit = ChargerProduit(connection, id);
        if (produit == null)
        {
            TempData["Erreur"] = "Produit introuvable.";
        }
        else if (!produit.Actif)
        {
            TempData["Erreur"] = $"Le produit « {produit.Nom} » est déjà archivé.";
        }
        else
        {
            TempData["Erreur"] =
                $"Impossible d'archiver « {produit.Nom} » : il reste " +
                $"{produit.Quantite} unité(s) en stock. " +
                "Un produit ne peut être archivé que si son stock est à 0.";
        }

        return RedirectToAction(nameof(Index));
    }

    // POST: /Produits/Restaurer/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Restaurer(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = "UPDATE Produit SET Actif = 1 WHERE Id = @Id AND Actif = 0";

        int lignes;
        using (var command = new SqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue("@Id", id);
            lignes = command.ExecuteNonQuery();
        }

        if (lignes == 1)
        {
            TempData["Succes"] = "Le produit a été restauré.";
            return RedirectToAction(nameof(Index));
        }

        var produit = ChargerProduit(connection, id);
        TempData["Erreur"] = produit == null
            ? "Produit introuvable."
            : $"Le produit « {produit.Nom} » est déjà actif.";

        return RedirectToAction(nameof(Index));
    }

    // Lit un produit (avec noms de catégorie et fournisseur) depuis le reader.
    private static Produit LireProduit(SqlDataReader reader)
    {
        return new Produit
        {
            Id = reader.GetInt32(0),
            Nom = reader.GetString(1),
            Prix = reader.GetDecimal(2),
            Quantite = reader.GetInt32(3),
            CategorieId = reader.GetInt32(4),
            FournisseurId = reader.GetInt32(5),
            Actif = reader.GetBoolean(6),
            CategorieNom = reader.GetString(7),
            FournisseurNom = reader.GetString(8),
            ImageUrl = reader.IsDBNull(9) ? null : reader.GetString(9)
        };
    }

    // Charge un produit par son Id, ou null s'il n'existe pas.
    private static Produit? ChargerProduit(SqlConnection connection, int id)
    {
        const string sql = @"
            SELECT p.Id, p.Nom, p.Prix, p.Quantite, p.CategorieId, p.FournisseurId,
                   p.Actif, c.Nom, f.Nom, p.ImageUrl
            FROM Produit p
            INNER JOIN Categorie c ON c.Id = p.CategorieId
            INNER JOIN Fournisseur f ON f.Id = p.FournisseurId
            WHERE p.Id = @Id";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? LireProduit(reader) : null;
    }

    private static List<Categorie> ChargerCategories(SqlConnection connection)
    {
        var categories = new List<Categorie>();

        using var command = new SqlCommand(
            "SELECT Id, Nom FROM Categorie ORDER BY Nom", connection);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            categories.Add(new Categorie
            {
                Id = reader.GetInt32(0),
                Nom = reader.GetString(1)
            });
        }

        return categories;
    }

    private static List<Fournisseur> ChargerFournisseurs(SqlConnection connection)
    {
        var fournisseurs = new List<Fournisseur>();

        using var command = new SqlCommand(
            "SELECT Id, Nom FROM Fournisseur ORDER BY Nom", connection);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            fournisseurs.Add(new Fournisseur
            {
                Id = reader.GetInt32(0),
                Nom = reader.GetString(1)
            });
        }

        return fournisseurs;
    }

    // Remplit les listes déroulantes des formulaires Create / Edit.
    private void RemplirListes(SqlConnection connection,
        int? categorieId = null, int? fournisseurId = null)
    {
        ViewBag.Categories = new SelectList(ChargerCategories(connection),
            "Id", "Nom", categorieId);
        ViewBag.Fournisseurs = new SelectList(ChargerFournisseurs(connection),
            "Id", "Nom", fournisseurId);
    }

    // Valide un fichier image téléversé. Retourne un message d'erreur
    // en français, ou null si le fichier est absent ou valide.
    private static string? ValiderImage(IFormFile? image)
    {
        if (image == null || image.Length == 0)
        {
            return null;
        }

        string extension = Path.GetExtension(image.FileName).ToLowerInvariant();
        if (!ExtensionsImage.Contains(extension))
        {
            return "Format d'image non autorisé : utilisez un fichier " +
                   ".jpg, .jpeg, .png ou .webp.";
        }

        if (image.Length > TailleMaxImage)
        {
            return "L'image est trop lourde : 2 Mo maximum.";
        }

        if (!image.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return "Le fichier choisi n'est pas une image.";
        }

        return null;
    }

    // Enregistre l'image sous wwwroot/images/produits/uploads/ avec un nom
    // aléatoire (GUID) et retourne son chemin public local.
    private async Task<string> EnregistrerImageAsync(IFormFile image)
    {
        string extension = Path.GetExtension(image.FileName).ToLowerInvariant();
        string nomFichier = Guid.NewGuid().ToString("N") + extension;
        string dossier = Path.Combine(_environnement.WebRootPath,
            "images", "produits", "uploads");
        Directory.CreateDirectory(dossier);

        await using var flux = new FileStream(
            Path.Combine(dossier, nomFichier), FileMode.Create);
        await image.CopyToAsync(flux);

        return "/images/produits/uploads/" + nomFichier;
    }

    // Supprime un ancien téléversement remplacé. Ne touche jamais aux
    // images de démonstration ni à l'image par défaut.
    private void SupprimerUpload(string? imageUrl)
    {
        const string prefixe = "/images/produits/uploads/";
        if (string.IsNullOrWhiteSpace(imageUrl) ||
            !imageUrl.StartsWith(prefixe, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string nomFichier = Path.GetFileName(imageUrl);
        string chemin = Path.Combine(_environnement.WebRootPath,
            "images", "produits", "uploads", nomFichier);
        if (System.IO.File.Exists(chemin))
        {
            System.IO.File.Delete(chemin);
        }
    }
}
