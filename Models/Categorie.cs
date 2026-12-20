using System.ComponentModel.DataAnnotations;

namespace Stocko.Models;

// Catégorie de produits (table Categorie).
public class Categorie
{
    public int Id { get; set; }

    [Display(Name = "Nom")]
    [Required(ErrorMessage = "Le nom de la catégorie est obligatoire.")]
    [StringLength(100, ErrorMessage = "Le nom ne peut pas dépasser 100 caractères.")]
    public string Nom { get; set; } = string.Empty;
}
