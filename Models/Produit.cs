using System.ComponentModel.DataAnnotations;

namespace Stocko.Models;

// Produit en stock (table Produit).
// Actif n'est jamais lié depuis les formulaires ordinaires : il vaut 1 à la
// création et ne change que par les actions Archiver / Restaurer.
public class Produit
{
    public int Id { get; set; }

    [Display(Name = "Nom")]
    [Required(ErrorMessage = "Le nom du produit est obligatoire.")]
    [StringLength(100, ErrorMessage = "Le nom ne peut pas dépasser 100 caractères.")]
    public string Nom { get; set; } = string.Empty;

    [Display(Name = "Prix")]
    [Range(typeof(decimal), "0", "999999999",
        ErrorMessage = "Le prix doit être supérieur ou égal à 0.")]
    public decimal Prix { get; set; }

    [Display(Name = "Quantité en stock")]
    [Range(0, int.MaxValue,
        ErrorMessage = "La quantité doit être supérieure ou égale à 0.")]
    public int Quantite { get; set; }

    [Display(Name = "Catégorie")]
    [Range(1, int.MaxValue, ErrorMessage = "Veuillez choisir une catégorie.")]
    public int CategorieId { get; set; }

    [Display(Name = "Fournisseur")]
    [Range(1, int.MaxValue, ErrorMessage = "Veuillez choisir un fournisseur.")]
    public int FournisseurId { get; set; }

    // 1 = actif, 0 = archivé. Jamais modifiable depuis un formulaire.
    [Display(Name = "Actif")]
    public bool Actif { get; set; }

    // Chemin local de la photo (ex. /images/produits/huile-olive.jpg),
    // NULL si le produit n'a pas d'image. Jamais lié depuis un formulaire :
    // seul l'upload admin (fichier validé) le renseigne.
    [Display(Name = "Image")]
    public string? ImageUrl { get; set; }

    // Image réellement affichée : repli sur l'image par défaut.
    public string ImageAffichee =>
        string.IsNullOrWhiteSpace(ImageUrl)
            ? "/images/produits/defaut.jpg"
            : ImageUrl;

    // Noms joints par les requêtes SELECT (pas de colonnes en base,
    // uniquement pour l'affichage dans les vues).
    [Display(Name = "Catégorie")]
    public string? CategorieNom { get; set; }

    [Display(Name = "Fournisseur")]
    public string? FournisseurNom { get; set; }
}
