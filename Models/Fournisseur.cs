using System.ComponentModel.DataAnnotations;

namespace Stocko.Models;

// Fournisseur de produits (table Fournisseur).
public class Fournisseur
{
    public int Id { get; set; }

    [Display(Name = "Nom")]
    [Required(ErrorMessage = "Le nom du fournisseur est obligatoire.")]
    [StringLength(100, ErrorMessage = "Le nom ne peut pas dépasser 100 caractères.")]
    public string Nom { get; set; } = string.Empty;

    // Téléphone facultatif, mais s'il est saisi il doit rester raisonnable :
    // chiffres, espaces et les signes + ( ) . - uniquement, de 6 à 20 caractères.
    [Display(Name = "Téléphone")]
    [StringLength(20, ErrorMessage = "Le téléphone ne peut pas dépasser 20 caractères.")]
    [RegularExpression(@"^[0-9 +().-]{6,20}$",
        ErrorMessage = "Le numéro de téléphone n'est pas valide.")]
    public string? Telephone { get; set; }

    // E-mail facultatif, mais s'il est saisi il doit avoir un format valide.
    [Display(Name = "E-mail")]
    [StringLength(100, ErrorMessage = "L'e-mail ne peut pas dépasser 100 caractères.")]
    [EmailAddress(ErrorMessage = "L'adresse e-mail n'est pas valide.")]
    public string? Email { get; set; }
}
