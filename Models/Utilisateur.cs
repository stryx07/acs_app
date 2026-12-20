using System.ComponentModel.DataAnnotations;

namespace Stocko.Models;

// Utilisateur de l'application (table Utilisateur).
// Role vaut "Admin" (contrôle complet) ou "User" (catalogue et achats).
// Le mot de passe n'existe jamais en clair : seuls le hash PBKDF2 et le
// sel, encodés en Base64, sont stockés.
public class Utilisateur
{
    public int Id { get; set; }

    [Display(Name = "Nom")]
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(100, ErrorMessage = "Le nom ne peut pas dépasser 100 caractères.")]
    public string Nom { get; set; } = string.Empty;

    [Display(Name = "E-mail")]
    [Required(ErrorMessage = "L'e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'e-mail n'est pas valide.")]
    [StringLength(150, ErrorMessage = "L'e-mail ne peut pas dépasser 150 caractères.")]
    public string Email { get; set; } = string.Empty;

    public string MotDePasseHash { get; set; } = string.Empty;

    public string Sel { get; set; } = string.Empty;

    [Display(Name = "Rôle")]
    public string Role { get; set; } = "User";

    [Display(Name = "Date de création")]
    public DateTime DateCreation { get; set; }
}

// Formulaire de connexion.
public class ConnexionViewModel
{
    [Display(Name = "E-mail")]
    [Required(ErrorMessage = "L'e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'e-mail n'est pas valide.")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Mot de passe")]
    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [DataType(DataType.Password)]
    public string MotDePasse { get; set; } = string.Empty;
}

// Formulaire d'inscription : crée toujours un compte User, jamais Admin.
public class InscriptionViewModel
{
    [Display(Name = "Nom")]
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(100, ErrorMessage = "Le nom ne peut pas dépasser 100 caractères.")]
    public string Nom { get; set; } = string.Empty;

    [Display(Name = "E-mail")]
    [Required(ErrorMessage = "L'e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'e-mail n'est pas valide.")]
    [StringLength(150, ErrorMessage = "L'e-mail ne peut pas dépasser 150 caractères.")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Mot de passe")]
    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [StringLength(100, MinimumLength = 8,
        ErrorMessage = "Le mot de passe doit contenir au moins 8 caractères.")]
    [DataType(DataType.Password)]
    public string MotDePasse { get; set; } = string.Empty;

    [Display(Name = "Confirmer le mot de passe")]
    [Required(ErrorMessage = "Veuillez confirmer le mot de passe.")]
    [DataType(DataType.Password)]
    [Compare(nameof(MotDePasse),
        ErrorMessage = "Les deux mots de passe ne correspondent pas.")]
    public string Confirmation { get; set; } = string.Empty;
}

// Une ligne du panier, conservée en session au format JSON.
// Le prix est un instantané d'affichage : au moment de valider l'achat,
// le prix et le stock sont relus en base.
public class LignePanier
{
    public int ProduitId { get; set; }
    public string Nom { get; set; } = string.Empty;
    public decimal Prix { get; set; }
    public int Quantite { get; set; }
    public string? ImageUrl { get; set; }

    public string ImageAffichee =>
        string.IsNullOrWhiteSpace(ImageUrl)
            ? "/images/produits/defaut.jpg"
            : ImageUrl;

    public decimal Total => Prix * Quantite;
}
