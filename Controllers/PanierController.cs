using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Stocko.Models;

namespace Stocko.Controllers;

// Panier d'achat, réservé aux utilisateurs connectés (User ou Admin).
// Le panier vit en session au format JSON (System.Text.Json, aucun package).
// Valider l'achat = une seule transaction SQL : pour chaque ligne,
// débit conditionnel du stock + mouvement de sortie ; si une ligne échoue,
// tout est annulé (rollback) et le panier est conservé.
// Il n'y a pas de table Commande : l'historique des achats se lit dans
// MouvementStock (Type = 'Sortie'), visible côté Admin.
[Authorize]
public class PanierController : Controller
{
    private const string ClePanier = "Panier";
    private const string CleConfirmation = "DerniereCommande";

    private readonly string _connectionString;

    public PanierController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion DefaultConnection est absente de la configuration.");
    }

    // GET: /Panier
    public IActionResult Index()
    {
        return View(LirePanier());
    }

    // POST: /Panier/Ajouter
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Ajouter(int produitId, int quantite)
    {
        if (quantite < 1)
        {
            TempData["Erreur"] = "La quantité doit être au moins de 1.";
            return RedirectToAction("Index", "Catalogue");
        }

        // Le produit est relu en base : nom, prix et stock font foi ici,
        // jamais les valeurs envoyées par le navigateur.
        Produit? produit = null;
        using (var connection = new SqlConnection(_connectionString))
        {
            connection.Open();
            using var command = new SqlCommand(
                "SELECT Id, Nom, Prix, Quantite, ImageUrl FROM Produit WHERE Id = @Id AND Actif = 1",
                connection);
            command.Parameters.AddWithValue("@Id", produitId);

            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                produit = new Produit
                {
                    Id = reader.GetInt32(0),
                    Nom = reader.GetString(1),
                    Prix = reader.GetDecimal(2),
                    Quantite = reader.GetInt32(3),
                    ImageUrl = reader.IsDBNull(4) ? null : reader.GetString(4)
                };
            }
        }

        if (produit == null)
        {
            TempData["Erreur"] = "Ce produit n'est plus disponible.";
            return RedirectToAction("Index", "Catalogue");
        }

        if (produit.Quantite < 1)
        {
            TempData["Erreur"] = $"« {produit.Nom} » est en rupture de stock.";
            return RedirectToAction("Index", "Catalogue");
        }

        var panier = LirePanier();
        var ligne = panier.FirstOrDefault(l => l.ProduitId == produit.Id);
        int dejaAuPanier = ligne?.Quantite ?? 0;

        if (dejaAuPanier + quantite > produit.Quantite)
        {
            TempData["Erreur"] =
                $"Stock insuffisant pour « {produit.Nom} » : " +
                $"{produit.Quantite} disponible(s), {dejaAuPanier} déjà au panier.";
            return RedirectToAction("Index", "Catalogue");
        }

        if (ligne == null)
        {
            panier.Add(new LignePanier
            {
                ProduitId = produit.Id,
                Nom = produit.Nom,
                Prix = produit.Prix,
                Quantite = quantite,
                ImageUrl = produit.ImageUrl
            });
        }
        else
        {
            ligne.Quantite += quantite;
            ligne.Prix = produit.Prix;
            ligne.ImageUrl = produit.ImageUrl;
        }

        EnregistrerPanier(panier);
        TempData["Succes"] = $"« {produit.Nom} » ajouté au panier.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Panier/Modifier
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Modifier(int produitId, int quantite)
    {
        var panier = LirePanier();
        var ligne = panier.FirstOrDefault(l => l.ProduitId == produitId);

        if (ligne != null)
        {
            if (quantite < 1)
            {
                panier.Remove(ligne);
            }
            else
            {
                ligne.Quantite = quantite;
            }

            EnregistrerPanier(panier);
        }

        return RedirectToAction(nameof(Index));
    }

    // POST: /Panier/Retirer
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Retirer(int produitId)
    {
        var panier = LirePanier();
        panier.RemoveAll(l => l.ProduitId == produitId);
        EnregistrerPanier(panier);
        return RedirectToAction(nameof(Index));
    }

    // POST: /Panier/Valider
    // Achat atomique : débit du stock + mouvements de sortie, ou rien.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Valider()
    {
        var panier = LirePanier();
        if (panier.Count == 0)
        {
            TempData["Erreur"] = "Votre panier est vide.";
            return RedirectToAction(nameof(Index));
        }

        var recapitulatif = new List<LignePanier>();

        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var ligne in panier)
            {
                // Relire le produit dans la transaction (prix et nom à jour).
                string nom;
                decimal prix;
                string? imageUrl;
                using (var lecture = new SqlCommand(
                           "SELECT Nom, Prix, ImageUrl FROM Produit WHERE Id = @Id",
                           connection, transaction))
                {
                    lecture.Parameters.AddWithValue("@Id", ligne.ProduitId);
                    using var reader = lecture.ExecuteReader();
                    if (!reader.Read())
                    {
                        transaction.Rollback();
                        TempData["Erreur"] =
                            $"« {ligne.Nom} » n'existe plus. Achat annulé, panier conservé.";
                        return RedirectToAction(nameof(Index));
                    }

                    nom = reader.GetString(0);
                    prix = reader.GetDecimal(1);
                    imageUrl = reader.IsDBNull(2) ? null : reader.GetString(2);
                }

                // Débit conditionnel : actif et stock suffisant, sinon 0 ligne.
                using (var debit = new SqlCommand(@"
                           UPDATE Produit
                           SET Quantite = Quantite - @Quantite
                           WHERE Id = @Id AND Actif = 1 AND Quantite >= @Quantite",
                           connection, transaction))
                {
                    debit.Parameters.AddWithValue("@Id", ligne.ProduitId);
                    debit.Parameters.AddWithValue("@Quantite", ligne.Quantite);

                    if (debit.ExecuteNonQuery() != 1)
                    {
                        transaction.Rollback();
                        TempData["Erreur"] =
                            $"Stock insuffisant ou produit indisponible pour « {nom} ». " +
                            "Achat annulé, panier conservé.";
                        return RedirectToAction(nameof(Index));
                    }
                }

                // Trace de l'achat dans l'historique des mouvements.
                using (var mouvement = new SqlCommand(@"
                           INSERT INTO MouvementStock (ProduitId, Type, Quantite, Date)
                           VALUES (@ProduitId, 'Sortie', @Quantite, GETDATE())",
                           connection, transaction))
                {
                    mouvement.Parameters.AddWithValue("@ProduitId", ligne.ProduitId);
                    mouvement.Parameters.AddWithValue("@Quantite", ligne.Quantite);
                    mouvement.ExecuteNonQuery();
                }

                recapitulatif.Add(new LignePanier
                {
                    ProduitId = ligne.ProduitId,
                    Nom = nom,
                    Prix = prix,
                    Quantite = ligne.Quantite,
                    ImageUrl = imageUrl
                });
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }

        // Le panier n'est vidé qu'après le succès complet.
        HttpContext.Session.Remove(ClePanier);
        HttpContext.Session.SetString(
            CleConfirmation, JsonSerializer.Serialize(recapitulatif));

        return RedirectToAction(nameof(Confirmation));
    }

    // GET: /Panier/Confirmation
    public IActionResult Confirmation()
    {
        string? json = HttpContext.Session.GetString(CleConfirmation);
        if (string.IsNullOrWhiteSpace(json))
        {
            return RedirectToAction("Index", "Catalogue");
        }

        var lignes = JsonSerializer.Deserialize<List<LignePanier>>(json)
                     ?? new List<LignePanier>();
        return View(lignes);
    }

    private List<LignePanier> LirePanier()
    {
        string? json = HttpContext.Session.GetString(ClePanier);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<LignePanier>();
        }

        return JsonSerializer.Deserialize<List<LignePanier>>(json)
               ?? new List<LignePanier>();
    }

    private void EnregistrerPanier(List<LignePanier> panier)
    {
        HttpContext.Session.SetString(ClePanier, JsonSerializer.Serialize(panier));
    }
}
