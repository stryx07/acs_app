using System.ComponentModel.DataAnnotations;

namespace Stocko.Models;

// Entrée ou sortie de stock (table MouvementStock).
// Le type est stocké sans accent en base : 'Entree' ou 'Sortie'.
// La date est fixée côté serveur (GETDATE()), jamais saisie par l'utilisateur.
public class MouvementStock
{
    public int Id { get; set; }

    [Display(Name = "Produit")]
    [Range(1, int.MaxValue, ErrorMessage = "Veuillez choisir un produit.")]
    public int ProduitId { get; set; }

    // Nom joint par les requêtes SELECT (affichage uniquement).
    [Display(Name = "Produit")]
    public string? ProduitNom { get; set; }

    [Display(Name = "Type")]
    [Required(ErrorMessage = "Le type de mouvement est obligatoire.")]
    [RegularExpression("Entree|Sortie",
        ErrorMessage = "Le type doit être « Entrée » ou « Sortie ».")]
    public string Type { get; set; } = string.Empty;

    [Display(Name = "Quantité")]
    [Range(1, int.MaxValue,
        ErrorMessage = "La quantité doit être supérieure à 0.")]
    public int Quantite { get; set; }

    [Display(Name = "Date")]
    public DateTime Date { get; set; }
}
