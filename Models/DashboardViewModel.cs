namespace Stocko.Models;

// Données affichées sur le tableau de bord (pas de table en base :
// tout est calculé par les requêtes du DashboardController).
public class DashboardViewModel
{
    public int NbProduitsActifs { get; set; }

    // Somme Prix * Quantite des produits actifs.
    public decimal ValeurStock { get; set; }

    // Produits actifs avec Quantite = 0.
    public int NbRupture { get; set; }

    // Produits actifs avec une quantité faible (de 1 à 5).
    public int NbStockFaible { get; set; }

    public int NbCategories { get; set; }
    public int NbFournisseurs { get; set; }

    public List<MouvementStock> DerniersMouvements { get; set; } = new();
    public List<Produit> Alertes { get; set; } = new();
    public List<CategorieValeur> ValeurParCategorie { get; set; } = new();
}

// Valeur du stock (produits actifs) pour une catégorie.
public class CategorieValeur
{
    public string Nom { get; set; } = string.Empty;
    public decimal Valeur { get; set; }

    // Part de cette catégorie dans la valeur totale du stock (0 à 100).
    public double Pourcentage { get; set; }
}
