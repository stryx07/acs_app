using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Stocko.Models;

namespace Stocko.Controllers;

// Tableau de bord : indicateurs calculés en ADO.NET connecté.
// Seuil de stock faible : quantité entre 1 et 5 (0 = rupture).
// Réservé à l\'administrateur : contrôle complet de l\'application.
[Authorize(Roles = "Admin")]
public class DashboardController : Controller
{
    private readonly string _connectionString;

    public DashboardController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion DefaultConnection est absente de la configuration.");
    }

    // GET: /Dashboard/Index
    public IActionResult Index()
    {
        var modele = new DashboardViewModel();

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        // --- Indicateurs principaux (produits actifs uniquement) ---
        const string sqlIndicateurs = @"
            SELECT
                (SELECT COUNT(*) FROM Produit WHERE Actif = 1),
                (SELECT ISNULL(SUM(Prix * Quantite), 0) FROM Produit WHERE Actif = 1),
                (SELECT COUNT(*) FROM Produit WHERE Actif = 1 AND Quantite = 0),
                (SELECT COUNT(*) FROM Produit
                  WHERE Actif = 1 AND Quantite > 0 AND Quantite <= 5),
                (SELECT COUNT(*) FROM Categorie),
                (SELECT COUNT(*) FROM Fournisseur)";

        using (var command = new SqlCommand(sqlIndicateurs, connection))
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read())
            {
                modele.NbProduitsActifs = reader.GetInt32(0);
                modele.ValeurStock = reader.GetDecimal(1);
                modele.NbRupture = reader.GetInt32(2);
                modele.NbStockFaible = reader.GetInt32(3);
                modele.NbCategories = reader.GetInt32(4);
                modele.NbFournisseurs = reader.GetInt32(5);
            }
        }

        // --- Derniers mouvements (historique complet, produits archivés inclus) ---
        const string sqlMouvements = @"
            SELECT TOP 10 m.Id, m.ProduitId, p.Nom, m.Type, m.Quantite, m.Date
            FROM MouvementStock m
            INNER JOIN Produit p ON p.Id = m.ProduitId
            ORDER BY m.Date DESC, m.Id DESC";

        using (var command = new SqlCommand(sqlMouvements, connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                modele.DerniersMouvements.Add(new MouvementStock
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

        // --- Alertes : produits actifs en rupture ou en stock faible ---
        const string sqlAlertes = @"
            SELECT p.Id, p.Nom, p.Prix, p.Quantite, p.CategorieId, p.FournisseurId,
                   p.Actif, c.Nom, f.Nom
            FROM Produit p
            INNER JOIN Categorie c ON c.Id = p.CategorieId
            INNER JOIN Fournisseur f ON f.Id = p.FournisseurId
            WHERE p.Actif = 1 AND p.Quantite <= 5
            ORDER BY p.Quantite ASC, p.Nom ASC";

        using (var command = new SqlCommand(sqlAlertes, connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                modele.Alertes.Add(new Produit
                {
                    Id = reader.GetInt32(0),
                    Nom = reader.GetString(1),
                    Prix = reader.GetDecimal(2),
                    Quantite = reader.GetInt32(3),
                    CategorieId = reader.GetInt32(4),
                    FournisseurId = reader.GetInt32(5),
                    Actif = reader.GetBoolean(6),
                    CategorieNom = reader.GetString(7),
                    FournisseurNom = reader.GetString(8)
                });
            }
        }

        // --- Valeur du stock actif par catégorie ---
        // LEFT JOIN : une catégorie sans produit actif apparaît avec 0.
        const string sqlCategories = @"
            SELECT c.Nom, ISNULL(SUM(p.Prix * p.Quantite), 0)
            FROM Categorie c
            LEFT JOIN Produit p ON p.CategorieId = c.Id AND p.Actif = 1
            GROUP BY c.Id, c.Nom
            ORDER BY ISNULL(SUM(p.Prix * p.Quantite), 0) DESC, c.Nom ASC";

        using (var command = new SqlCommand(sqlCategories, connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                modele.ValeurParCategorie.Add(new CategorieValeur
                {
                    Nom = reader.GetString(0),
                    Valeur = reader.GetDecimal(1)
                });
            }
        }

        // Pourcentage de chaque catégorie dans la valeur totale du stock.
        foreach (var categorie in modele.ValeurParCategorie)
        {
            categorie.Pourcentage = modele.ValeurStock > 0
                ? (double)(categorie.Valeur / modele.ValeurStock) * 100
                : 0;
        }

        return View(modele);
    }
}
