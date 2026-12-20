using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Stocko.Models;

namespace Stocko.Controllers;

// CRUD des fournisseurs en ADO.NET connecté (SQL direct, paramètres nommés).
// Un fournisseur utilisé par au moins un produit ne peut pas être supprimé.
// Réservé à l\'administrateur : contrôle complet de l\'application.
[Authorize(Roles = "Admin")]
public class FournisseursController : Controller
{
    private readonly string _connectionString;

    public FournisseursController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion DefaultConnection est absente de la configuration.");
    }

    // GET: /Fournisseurs/Index
    public IActionResult Index()
    {
        var fournisseurs = new List<Fournisseur>();

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        using var command = new SqlCommand(
            "SELECT Id, Nom, Telephone, Email FROM Fournisseur ORDER BY Nom",
            connection);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            fournisseurs.Add(LireFournisseur(reader));
        }

        return View(fournisseurs);
    }

    // GET: /Fournisseurs/Details/5
    public IActionResult Details(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var fournisseur = ChargerFournisseur(connection, id);
        if (fournisseur == null)
        {
            return NotFound();
        }

        return View(fournisseur);
    }

    // GET: /Fournisseurs/Create
    public IActionResult Create()
    {
        return View(new Fournisseur());
    }

    // POST: /Fournisseurs/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(Fournisseur fournisseur)
    {
        if (!ModelState.IsValid)
        {
            return View(fournisseur);
        }

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            INSERT INTO Fournisseur (Nom, Telephone, Email)
            VALUES (@Nom, @Telephone, @Email)";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Nom", fournisseur.Nom.Trim());
        command.Parameters.AddWithValue("@Telephone",
            ValeurOuNull(fournisseur.Telephone));
        command.Parameters.AddWithValue("@Email",
            ValeurOuNull(fournisseur.Email));
        command.ExecuteNonQuery();

        TempData["Succes"] = $"Le fournisseur « {fournisseur.Nom.Trim()} » a été créé.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Fournisseurs/Edit/5
    public IActionResult Edit(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var fournisseur = ChargerFournisseur(connection, id);
        if (fournisseur == null)
        {
            return NotFound();
        }

        return View(fournisseur);
    }

    // POST: /Fournisseurs/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, Fournisseur fournisseur)
    {
        if (id != fournisseur.Id)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(fournisseur);
        }

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            UPDATE Fournisseur
            SET Nom = @Nom, Telephone = @Telephone, Email = @Email
            WHERE Id = @Id";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Nom", fournisseur.Nom.Trim());
        command.Parameters.AddWithValue("@Telephone",
            ValeurOuNull(fournisseur.Telephone));
        command.Parameters.AddWithValue("@Email",
            ValeurOuNull(fournisseur.Email));
        command.Parameters.AddWithValue("@Id", fournisseur.Id);

        if (command.ExecuteNonQuery() == 0)
        {
            return NotFound();
        }

        TempData["Succes"] = $"Le fournisseur « {fournisseur.Nom.Trim()} » a été modifié.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Fournisseurs/Delete/5
    public IActionResult Delete(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var fournisseur = ChargerFournisseur(connection, id);
        if (fournisseur == null)
        {
            return NotFound();
        }

        return View(fournisseur);
    }

    // POST: /Fournisseurs/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteConfirmed(int id)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var fournisseur = ChargerFournisseur(connection, id);
        if (fournisseur == null)
        {
            return NotFound();
        }

        // Pré-contrôle : refus propre si des produits utilisent ce fournisseur.
        using (var command = new SqlCommand(
            "SELECT COUNT(*) FROM Produit WHERE FournisseurId = @Id", connection))
        {
            command.Parameters.AddWithValue("@Id", id);
            int nbProduits = (int)command.ExecuteScalar()!;
            if (nbProduits > 0)
            {
                TempData["Erreur"] =
                    $"Impossible de supprimer le fournisseur « {fournisseur.Nom} » : " +
                    $"il est utilisé par {nbProduits} produit(s).";
                return RedirectToAction(nameof(Index));
            }
        }

        try
        {
            using var command = new SqlCommand(
                "DELETE FROM Fournisseur WHERE Id = @Id", connection);
            command.Parameters.AddWithValue("@Id", id);
            command.ExecuteNonQuery();
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            // Filet de sécurité : violation de clé étrangère (un produit a
            // été rattaché entre le pré-contrôle et la suppression).
            TempData["Erreur"] =
                $"Impossible de supprimer le fournisseur « {fournisseur.Nom} » : " +
                "il est utilisé par au moins un produit.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Succes"] = $"Le fournisseur « {fournisseur.Nom} » a été supprimé.";
        return RedirectToAction(nameof(Index));
    }

    // Texte nettoyé, ou DBNull si le champ facultatif est vide.
    private static object ValeurOuNull(string? valeur)
    {
        return string.IsNullOrWhiteSpace(valeur)
            ? DBNull.Value
            : valeur.Trim();
    }

    // Lit un fournisseur depuis le reader (Telephone et Email peuvent être NULL).
    private static Fournisseur LireFournisseur(SqlDataReader reader)
    {
        return new Fournisseur
        {
            Id = reader.GetInt32(0),
            Nom = reader.GetString(1),
            Telephone = reader.IsDBNull(2) ? null : reader.GetString(2),
            Email = reader.IsDBNull(3) ? null : reader.GetString(3)
        };
    }

    // Charge un fournisseur par son Id, ou null s'il n'existe pas.
    private static Fournisseur? ChargerFournisseur(SqlConnection connection, int id)
    {
        using var command = new SqlCommand(
            "SELECT Id, Nom, Telephone, Email FROM Fournisseur WHERE Id = @Id",
            connection);
        command.Parameters.AddWithValue("@Id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? LireFournisseur(reader) : null;
    }
}
