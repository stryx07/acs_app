using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Stocko.Models;

namespace Stocko.Controllers;

// Historique et création des mouvements de stock en ADO.NET connecté.
// Un mouvement met à jour Produit.Quantite ET insère la ligne
// MouvementStock dans une seule transaction : soit les deux réussissent,
// soit rien n'est enregistré. Les mouvements sur un produit archivé sont
// refusés, et une sortie ne peut pas dépasser le stock disponible.
// Réservé à l\'administrateur : contrôle complet de l\'application.
[Authorize(Roles = "Admin")]
public class MouvementsController : Controller
{
    private readonly string _connectionString;

    public MouvementsController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion DefaultConnection est absente de la configuration.");
    }

    // GET: /Mouvements/Index?produitId=...&type=Entree|Sortie
    // L'historique complet est conservé, y compris pour les produits archivés.
    public IActionResult Index(int? produitId, string? type)
    {
        // Seules les valeurs stockées en base sont acceptées comme filtre.
        type = type is "Entree" or "Sortie" ? type : null;

        var mouvements = new List<MouvementStock>();

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT m.Id, m.ProduitId, p.Nom, m.Type, m.Quantite, m.Date
            FROM MouvementStock m
            INNER JOIN Produit p ON p.Id = m.ProduitId
            WHERE (@ProduitId IS NULL OR m.ProduitId = @ProduitId)
              AND (@Type IS NULL OR m.Type = @Type)
            ORDER BY m.Date DESC, m.Id DESC";

        using (var command = new SqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue("@ProduitId",
                (object?)produitId ?? DBNull.Value);
            command.Parameters.AddWithValue("@Type",
                (object?)type ?? DBNull.Value);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                mouvements.Add(new MouvementStock
                {
                    Id = reader.GetInt32(0),
                    ProduitId = reader.GetInt32(1),
                    ProduitNom = reader.GetString(2),
                    Type = reader.GetString(3),
                    Quantite = reader.GetInt32(4),
                    Date = reader.GetDateTime(5)
                });
            }
        }

        // Tous les produits dans le filtre (archivés inclus, pour l'historique).
        ViewBag.Produits = new SelectList(ChargerProduits(connection, actifsSeulement: false),
            "Id", "Nom", produitId);
        ViewBag.ProduitId = produitId;
        ViewBag.Type = type;

        return View(mouvements);
    }

    // GET: /Mouvements/Create
    public IActionResult Create()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        // Seuls les produits actifs peuvent recevoir un mouvement.
        ViewBag.Produits = new SelectList(ChargerProduits(connection, actifsSeulement: true),
            "Id", "Nom");

        return View(new MouvementStock
        {
            Type = "Entree",
            Quantite = 1,
            Date = DateTime.Now
        });
    }

    // POST: /Mouvements/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(MouvementStock mouvement)
    {
        if (!ModelState.IsValid)
        {
            return ReafficherFormulaire(mouvement);
        }

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        // Une seule transaction pour la mise à jour du stock et l'insertion
        // de l'historique : les deux écritures réussissent ensemble ou pas du tout.
        using var transaction = connection.BeginTransaction();

        try
        {
            // 1. Le produit existe-t-il, est-il actif, quel est son stock ?
            //    UPDLOCK verrouille la ligne le temps de la transaction.
            string? nomProduit = null;
            bool actif = false;
            int stockActuel = 0;

            const string sqlProduit = @"
                SELECT Nom, Actif, Quantite
                FROM Produit WITH (UPDLOCK)
                WHERE Id = @ProduitId";

            using (var command = new SqlCommand(sqlProduit, connection, transaction))
            {
                command.Parameters.AddWithValue("@ProduitId", mouvement.ProduitId);
                using var reader = command.ExecuteReader();
                if (reader.Read())
                {
                    nomProduit = reader.GetString(0);
                    actif = reader.GetBoolean(1);
                    stockActuel = reader.GetInt32(2);
                }
            }

            if (nomProduit == null)
            {
                transaction.Rollback();
                ModelState.AddModelError(nameof(mouvement.ProduitId),
                    "Le produit choisi n'existe plus. Veuillez réessayer.");
                return ReafficherFormulaire(mouvement, connection);
            }

            if (!actif)
            {
                transaction.Rollback();
                ModelState.AddModelError(string.Empty,
                    $"Impossible d'enregistrer un mouvement sur « {nomProduit} » : " +
                    "ce produit est archivé. Restaurez-le d'abord si nécessaire.");
                return ReafficherFormulaire(mouvement, connection);
            }

            // 2. Mise à jour du stock. Pour une sortie, la condition
            //    Quantite >= @Quantite dans le WHERE garantit qu'on ne passe
            //    jamais en stock négatif, même en cas d'accès simultanés.
            string sqlMaj = mouvement.Type == "Entree"
                ? @"UPDATE Produit SET Quantite = Quantite + @Quantite
                    WHERE Id = @ProduitId AND Actif = 1"
                : @"UPDATE Produit SET Quantite = Quantite - @Quantite
                    WHERE Id = @ProduitId AND Actif = 1 AND Quantite >= @Quantite";

            int lignes;
            using (var command = new SqlCommand(sqlMaj, connection, transaction))
            {
                command.Parameters.AddWithValue("@Quantite", mouvement.Quantite);
                command.Parameters.AddWithValue("@ProduitId", mouvement.ProduitId);
                lignes = command.ExecuteNonQuery();
            }

            if (lignes == 0)
            {
                // Sortie refusée : stock insuffisant (le produit est actif,
                // vérifié juste avant dans la même transaction).
                transaction.Rollback();
                ModelState.AddModelError(nameof(mouvement.Quantite),
                    $"Stock insuffisant pour « {nomProduit} » : " +
                    $"{stockActuel} unité(s) disponible(s), " +
                    $"sortie de {mouvement.Quantite} demandée.");
                return ReafficherFormulaire(mouvement, connection);
            }

            // 3. Insertion dans l'historique. Date fixée côté serveur par
            //    GETDATE() : la valeur envoyée par le formulaire est ignorée.
            const string sqlInsert = @"
                INSERT INTO MouvementStock (ProduitId, Type, Quantite, Date)
                VALUES (@ProduitId, @Type, @Quantite, GETDATE())";

            using (var command = new SqlCommand(sqlInsert, connection, transaction))
            {
                command.Parameters.AddWithValue("@ProduitId", mouvement.ProduitId);
                command.Parameters.AddWithValue("@Type", mouvement.Type);
                command.Parameters.AddWithValue("@Quantite", mouvement.Quantite);
                command.ExecuteNonQuery();
            }

            transaction.Commit();

            string libelle = mouvement.Type == "Entree" ? "Entrée" : "Sortie";
            TempData["Succes"] =
                $"{libelle} de {mouvement.Quantite} unité(s) enregistrée pour « {nomProduit} ».";
            return RedirectToAction(nameof(Index));
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            // Clé étrangère invalide (produit supprimé entre-temps).
            transaction.Rollback();
            ModelState.AddModelError(nameof(mouvement.ProduitId),
                "Le produit choisi n'existe plus. Veuillez réessayer.");
            return ReafficherFormulaire(mouvement, connection);
        }
    }

    // Réaffiche le formulaire avec les produits actifs (après une erreur).
    // Si une connexion déjà ouverte est fournie, elle est réutilisée.
    private IActionResult ReafficherFormulaire(MouvementStock mouvement,
        SqlConnection? connectionExistante = null)
    {
        if (connectionExistante != null)
        {
            ViewBag.Produits = new SelectList(
                ChargerProduits(connectionExistante, actifsSeulement: true),
                "Id", "Nom", mouvement.ProduitId);
            return View(mouvement);
        }

        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        ViewBag.Produits = new SelectList(
            ChargerProduits(connection, actifsSeulement: true),
            "Id", "Nom", mouvement.ProduitId);
        return View(mouvement);
    }

    // Liste des produits pour les listes déroulantes (Id + Nom seulement).
    private static List<Produit> ChargerProduits(SqlConnection connection,
        bool actifsSeulement)
    {
        var produits = new List<Produit>();

        string sql = actifsSeulement
            ? "SELECT Id, Nom FROM Produit WHERE Actif = 1 ORDER BY Nom"
            : "SELECT Id, Nom FROM Produit ORDER BY Nom";

        using var command = new SqlCommand(sql, connection);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            produits.Add(new Produit
            {
                Id = reader.GetInt32(0),
                Nom = reader.GetString(1)
            });
        }

        return produits;
    }
}
