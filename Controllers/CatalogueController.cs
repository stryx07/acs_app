using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Stocko.Models;

namespace Stocko.Controllers;

// Catalogue public : tout le monde peut voir les produits actifs,
// mais acheter (panier) exige un compte connecté.
// Seuls les produits actifs sont montrés, jamais les archivés.
[AllowAnonymous]
public class CatalogueController : Controller
{
    private readonly string _connectionString;

    public CatalogueController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion DefaultConnection est absente de la configuration.");
    }

    // GET: /Catalogue/Index?recherche=...&categorieId=...
    public IActionResult Index(string? recherche, int? categorieId, string? tri)
    {
        recherche = string.IsNullOrWhiteSpace(recherche) ? null : recherche.Trim();
        tri = tri is "prix-asc" or "prix-desc" ? tri : "nom";
        // Tri issu d'une liste fermée : aucun texte utilisateur dans le SQL.
        string ordre = tri switch
        {
            "prix-asc" => "p.Prix ASC, p.Nom ASC",
            "prix-desc" => "p.Prix DESC, p.Nom ASC",
            _ => "c.Nom ASC, p.Nom ASC"
        };

        var produits = new List<Produit>();

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        string sql = $@"
            SELECT p.Id, p.Nom, p.Prix, p.Quantite, p.CategorieId,
                   p.FournisseurId, p.Actif, c.Nom, f.Nom, p.ImageUrl
            FROM Produit p
            INNER JOIN Categorie c ON c.Id = p.CategorieId
            INNER JOIN Fournisseur f ON f.Id = p.FournisseurId
            WHERE p.Actif = 1
              AND (@Recherche IS NULL OR p.Nom LIKE '%' + @Recherche + '%')
              AND (@CategorieId IS NULL OR p.CategorieId = @CategorieId)
            ORDER BY {ordre}";

        using (var command = new SqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue("@Recherche",
                (object?)recherche ?? DBNull.Value);
            command.Parameters.AddWithValue("@CategorieId",
                (object?)categorieId ?? DBNull.Value);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                produits.Add(LireProduit(reader));
            }
        }

        var categories = ChargerCategories(connection);
        ViewBag.Categories = new SelectList(categories, "Id", "Nom", categorieId);
        ViewBag.CategoriesListe = categories;
        ViewBag.Recherche = recherche;
        ViewBag.CategorieId = categorieId;
        ViewBag.Tri = tri;

        return View(produits);
    }

    // GET: /Catalogue/Details/5
    public IActionResult Details(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT p.Id, p.Nom, p.Prix, p.Quantite, p.CategorieId,
                   p.FournisseurId, p.Actif, c.Nom, f.Nom, p.ImageUrl
            FROM Produit p
            INNER JOIN Categorie c ON c.Id = p.CategorieId
            INNER JOIN Fournisseur f ON f.Id = p.FournisseurId
            WHERE p.Id = @Id AND p.Actif = 1";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Id", id);

        Produit produit;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read())
            {
                return NotFound();
            }

            produit = LireProduit(reader);
        }

        ViewBag.CategoriesListe = ChargerCategories(connection);
        return View(produit);
    }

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

    private static List<Categorie> ChargerCategories(SqlConnection connection)
    {
        var categories = new List<Categorie>();

        using var command = new SqlCommand(
            "SELECT Id, Nom FROM Categorie ORDER BY Nom ASC", connection);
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
}
