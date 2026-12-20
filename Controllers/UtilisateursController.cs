using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Stocko.Models;

namespace Stocko.Controllers;

// Gestion des utilisateurs, réservée à l'administrateur :
// liste, changement de rôle User <-> Admin, suppression.
// Un administrateur ne peut ni se rétrograder ni se supprimer lui-même,
// pour ne jamais bloquer l'application sans admin.
[Authorize(Roles = "Admin")]
public class UtilisateursController : Controller
{
    private readonly string _connectionString;

    public UtilisateursController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion DefaultConnection est absente de la configuration.");
    }

    // GET: /Utilisateurs
    public IActionResult Index()
    {
        var utilisateurs = new List<Utilisateur>();

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT Id, Nom, Email, Role, DateCreation
            FROM Utilisateur
            ORDER BY Role ASC, Nom ASC";

        using var command = new SqlCommand(sql, connection);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            utilisateurs.Add(new Utilisateur
            {
                Id = reader.GetInt32(0),
                Nom = reader.GetString(1),
                Email = reader.GetString(2),
                Role = reader.GetString(3),
                DateCreation = reader.GetDateTime(4)
            });
        }

        ViewBag.MonId = MonId();
        return View(utilisateurs);
    }

    // POST: /Utilisateurs/ChangerRole
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ChangerRole(int id, string role)
    {
        if (role is not ("Admin" or "User"))
        {
            TempData["Erreur"] = "Rôle inconnu.";
            return RedirectToAction(nameof(Index));
        }

        if (id == MonId())
        {
            TempData["Erreur"] =
                "Vous ne pouvez pas changer votre propre rôle.";
            return RedirectToAction(nameof(Index));
        }

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        using var command = new SqlCommand(
            "UPDATE Utilisateur SET Role = @Role WHERE Id = @Id", connection);
        command.Parameters.AddWithValue("@Role", role);
        command.Parameters.AddWithValue("@Id", id);

        if (command.ExecuteNonQuery() == 1)
        {
            TempData["Succes"] = $"Rôle mis à jour : {role}.";
        }
        else
        {
            TempData["Erreur"] = "Utilisateur introuvable.";
        }

        return RedirectToAction(nameof(Index));
    }

    // POST: /Utilisateurs/Supprimer
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Supprimer(int id)
    {
        if (id == MonId())
        {
            TempData["Erreur"] =
                "Vous ne pouvez pas supprimer votre propre compte.";
            return RedirectToAction(nameof(Index));
        }

        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        using var command = new SqlCommand(
            "DELETE FROM Utilisateur WHERE Id = @Id", connection);
        command.Parameters.AddWithValue("@Id", id);

        if (command.ExecuteNonQuery() == 1)
        {
            TempData["Succes"] = "Utilisateur supprimé.";
        }
        else
        {
            TempData["Erreur"] = "Utilisateur introuvable.";
        }

        return RedirectToAction(nameof(Index));
    }

    private int MonId()
    {
        string? valeur = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(valeur, out int id) ? id : 0;
    }
}
