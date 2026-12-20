using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Stocko.Models;

namespace Stocko.Controllers;

// CRUD des catégories en ADO.NET connecté (SQL direct, paramètres nommés).
// Une catégorie utilisée par au moins un produit ne peut pas être supprimée.
// Réservé à l\'administrateur : contrôle complet de l\'application.
[Authorize(Roles = "Admin")]
public class CategoriesController : Controller
{
    private readonly string _connectionString;

    public CategoriesController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion DefaultConnection est absente de la configuration.");
    }

    // GET: /Categories/Index
    public IActionResult Index()
    {
        var categories = new List<Categorie>();

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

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

        return View(categories);
    }

    // GET: /Categories/Details/5
    public IActionResult Details(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var categorie = ChargerCategorie(connection, id);
        if (categorie == null)
        {
            return NotFound();
        }

        return View(categorie);
    }

    // GET: /Categories/Create
    public IActionResult Create()
    {
        return View(new Categorie());
    }

    // POST: /Categories/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(Categorie categorie)
    {
        if (!ModelState.IsValid)
        {
            return View(categorie);
        }

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        using var command = new SqlCommand(
            "INSERT INTO Categorie (Nom) VALUES (@Nom)", connection);
        command.Parameters.AddWithValue("@Nom", categorie.Nom.Trim());
        command.ExecuteNonQuery();

        TempData["Succes"] = $"La catégorie « {categorie.Nom.Trim()} » a été créée.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Categories/Edit/5
    public IActionResult Edit(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var categorie = ChargerCategorie(connection, id);
        if (categorie == null)
        {
            return NotFound();
        }

        return View(categorie);
    }

    // POST: /Categories/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, Categorie categorie)
    {
        if (id != categorie.Id)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(categorie);
        }

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        using var command = new SqlCommand(
            "UPDATE Categorie SET Nom = @Nom WHERE Id = @Id", connection);
        command.Parameters.AddWithValue("@Nom", categorie.Nom.Trim());
        command.Parameters.AddWithValue("@Id", categorie.Id);

        if (command.ExecuteNonQuery() == 0)
        {
            return NotFound();
        }

        TempData["Succes"] = $"La catégorie « {categorie.Nom.Trim()} » a été modifiée.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Categories/Delete/5
    public IActionResult Delete(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var categorie = ChargerCategorie(connection, id);
        if (categorie == null)
        {
            return NotFound();
        }

        return View(categorie);
    }

    // POST: /Categories/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteConfirmed(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var categorie = ChargerCategorie(connection, id);
        if (categorie == null)
        {
            return NotFound();
        }

        // Pré-contrôle : refus propre si des produits utilisent la catégorie.
        using (var command = new SqlCommand(
            "SELECT COUNT(*) FROM Produit WHERE CategorieId = @Id", connection))
        {
            command.Parameters.AddWithValue("@Id", id);
            int nbProduits = (int)command.ExecuteScalar()!;
            if (nbProduits > 0)
            {
                TempData["Erreur"] =
                    $"Impossible de supprimer la catégorie « {categorie.Nom} » : " +
                    $"elle est utilisée par {nbProduits} produit(s).";
                return RedirectToAction(nameof(Index));
            }
        }

        try
        {
            using var command = new SqlCommand(
                "DELETE FROM Categorie WHERE Id = @Id", connection);
            command.Parameters.AddWithValue("@Id", id);
            command.ExecuteNonQuery();
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            // Filet de sécurité : violation de clé étrangère (un produit a
            // été rattaché entre le pré-contrôle et la suppression).
            TempData["Erreur"] =
                $"Impossible de supprimer la catégorie « {categorie.Nom} » : " +
                "elle est utilisée par au moins un produit.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Succes"] = $"La catégorie « {categorie.Nom} » a été supprimée.";
        return RedirectToAction(nameof(Index));
    }

    // Charge une catégorie par son Id, ou null si elle n'existe pas.
    private static Categorie? ChargerCategorie(SqlConnection connection, int id)
    {
        using var command = new SqlCommand(
            "SELECT Id, Nom FROM Categorie WHERE Id = @Id", connection);
        command.Parameters.AddWithValue("@Id", id);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return new Categorie
        {
            Id = reader.GetInt32(0),
            Nom = reader.GetString(1)
        };
    }
}
