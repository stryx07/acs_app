# Stocko — Gestion de magasin et de stock

Stocko est une petite application web de gestion de magasin avec boutique :
catalogue type marketplace, panier, achats, catégories, fournisseurs,
produits, quantités en stock et historique des entrées et sorties. Elle a
été réalisée comme projet d'examen académique, avec un code volontairement
simple à expliquer en classe. L'interface est en français et les prix sont
en dirhams (MAD).

## Comptes et rôles

L'application distingue deux rôles, appliqués côté serveur
(`[Authorize]` / `[Authorize(Roles = "Admin")]`), pas seulement dans
l'affichage :

| Rôle | Droits |
|---|---|
| **Admin** | Contrôle complet : tableau de bord, ajouter/modifier/archiver les produits, catégories, fournisseurs, mouvements de stock, gestion des utilisateurs (changer un rôle, supprimer un compte). |
| **User** | Voir le catalogue, voir le détail d'un produit, remplir un panier et acheter. Aucun accès à l'administration. |
| **Visiteur** (non connecté) | Voir le catalogue et le détail des produits. Acheter exige un compte. |

Comptes de démonstration créés par les scripts SQL (mots de passe hachés
PBKDF2 en base, jamais en clair) — **à changer avant tout usage réel** :

| E-mail | Mot de passe | Rôle |
|---|---|---|
| `admin@stocko.local` | `Admin123!` | Admin |
| `user@stocko.local` | `User123!` | User |

L'inscription libre crée toujours un compte **User**, jamais Admin.
Un administrateur peut ensuite promouvoir un compte depuis le menu
*Utilisateurs*.

## Technologies

- **ASP.NET Core MVC** (.NET 10), en C#
- **ADO.NET** connecté (`Microsoft.Data.SqlClient`) : `SqlConnection`,
  `SqlCommand`, `SqlDataReader`, paramètres SQL nommés — le SQL est écrit
  directement dans les actions des contrôleurs
- **Microsoft SQL Server** (LocalDB par défaut)
- **Aucun Entity Framework**, aucun ORM, **aucun scaffold** : les contrôleurs
  et les vues Razor sont écrits à la main

## Prérequis

- **.NET 10 SDK**
- **Visual Studio** (avec la charge de travail ASP.NET) **ou** simplement le
  **dotnet CLI** en ligne de commande
- **SQL Server LocalDB** (installé avec Visual Studio), ou un SQL Server
  classique — voir « Chaîne de connexion » plus bas

## Installation et lancement

### 1. Décompresser le projet

Décompressez l'archive du projet dans un dossier de votre choix, par exemple
`D:\Stocko`, puis ouvrez ce dossier.

### 2. Créer la base de données

Le script [`BaseDeDonnees/CreationBase.sql`](BaseDeDonnees/CreationBase.sql)
crée la base `StockoDB`, ses 5 tables et des données de démonstration. Il est
idempotent : le relancer ne crée ni doublons ni erreurs (les tables et les
données ne sont créées que si elles n'existent pas déjà).

**Avec SQL Server Object Explorer (dans Visual Studio) :**

1. Menu **Affichage → Explorateur d'objets SQL Server**.
2. Clic droit sur **(localdb)\MSSQLLocalDB** → **Nouvelle requête**
   (*New Query*).
3. Ouvrez `BaseDeDonnees/CreationBase.sql`, copiez tout son contenu et
   collez-le dans la fenêtre de requête.
4. Exécutez avec **Ctrl+Shift+E**.

**Avec SSMS (SQL Server Management Studio) :** connectez-vous à
`(localdb)\MSSQLLocalDB` (ou à votre instance SQL Server), ouvrez
`CreationBase.sql` et cliquez sur **Exécuter**.

À la fin, le script affiche deux résultats de contrôle : le nombre de lignes
par table (attendu à la première exécution : 5 catégories, 4 fournisseurs,
10 produits, 20 mouvements, 2 utilisateurs), puis la liste des produits avec leur catégorie
et leur fournisseur.

**Base déjà créée (mise à jour sécurité) :** si `StockoDB` existe déjà avec
les données de stock, n'exécutez que
[`BaseDeDonnees/MigrationSecurite.sql`](BaseDeDonnees/MigrationSecurite.sql),
de la même manière. Il crée la table `Utilisateur` et les deux comptes de
démonstration sans toucher aux données de stock. Il est idempotent.

**Base déjà créée (mise à jour photos) :** si `StockoDB` existe déjà,
exécutez aussi
[`BaseDeDonnees/MigrationImages.sql`](BaseDeDonnees/MigrationImages.sql) :
il ajoute la colonne `Produit.ImageUrl` et renseigne la photo locale des
10 produits de démonstration, sans toucher au stock. Idempotent lui aussi.

### Photos des produits

Chaque produit peut avoir une vraie photo, affichée dans le catalogue, la
fiche produit, le panier et l'administration. Les 10 produits de
démonstration ont leur photo dans `wwwroot/images/produits/` (fichiers
locaux : tout fonctionne hors ligne, aucune image externe). Un produit
sans photo affiche l'image par défaut `defaut.jpg`.

L'**Admin** peut téléverser une photo en créant ou modifiant un produit
(formulaire *Produits → Nouveau produit / Modifier*, champ « Photo du
produit ») : formats `.jpg`, `.jpeg`, `.png` ou `.webp`, 2 Mo maximum,
validés côté serveur. Le fichier est enregistré sous un nom aléatoire dans
`wwwroot/images/produits/uploads/` (jamais le nom d'origine) et son chemin
est conservé dans `Produit.ImageUrl`. Remplacer une photo supprime
l'ancien téléversement ; les photos de démonstration ne sont jamais
supprimées.

### 3. Lancer l'application

**Avec Visual Studio :** ouvrez `Stocko.csproj`, puis lancez le projet
(bouton ▶ ou F5).

**Avec le dotnet CLI :** depuis le dossier du projet :

```powershell
dotnet run
```

Dans les deux cas, ouvrez ensuite le navigateur à l'adresse :

**http://localhost:5123**

### 4. Tester la connexion à la base (optionnel)

Pour vérifier rapidement que l'application arrive à joindre la base, sans
démarrer le site :

```powershell
dotnet run -- --test-db
```

La commande affiche le résultat du test de connexion puis se termine.

## Chaîne de connexion

Par défaut, l'application utilise LocalDB, sans mot de passe. La chaîne de
connexion `DefaultConnection` (dans `appsettings.json`) est de la forme :

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=StockoDB;Trusted_Connection=True;TrustServerCertificate=True"
}
```

**Alternative : SQL Server classique** sur le port par défaut. Remplacez la
chaîne par, avec l'authentification Windows (*Integrated Security*) :

```text
Server=localhost,1433;Database=StockoDB;Integrated Security=True;TrustServerCertificate=True
```

Si votre SQL Server exige un identifiant et un mot de passe, ne les écrivez
**jamais** dans un fichier commité dans Git. Placez la chaîne complète dans
les **user secrets** .NET, par exemple :

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=StockoDB;User Id=MON_IDENTIFIANT;Password=MON_MOT_DE_PASSE;TrustServerCertificate=True"
```

Pensez alors à exécuter `CreationBase.sql` sur cette instance SQL Server
(étape 2, via SSMS).

## Scénario de démonstration pas à pas

Les données de démonstration décrivent un petit magasin marocain : 5
catégories (Épicerie, Boissons, Hygiène, Électronique, Papeterie),
4 fournisseurs, 10 produits — dont un en rupture de stock (Jus d'orange 1 L,
quantité 0), deux en stock faible (Thé vert 250 g : 5 ; Savon liquide 500 ml :
4) et un archivé (Cahier A4 96 pages).

1. **Tableau de bord** — Ouvrez http://localhost:5123 : la page d'accueil
   résume le stock (nombre de produits, ruptures, stocks faibles, derniers
   mouvements). Repérez le Jus d'orange en rupture et les deux stocks faibles.
2. **Créer une catégorie** — Menu *Catégories → Nouvelle catégorie*, saisissez
   par exemple « Surgelés », validez : elle apparaît dans la liste.
3. **Créer un fournisseur** — Menu *Fournisseurs → Nouveau fournisseur*,
   saisissez un nom, un téléphone (format 06…) et un e-mail, validez.
4. **Créer un produit** — Menu *Produits → Nouveau produit* : nom, prix en MAD,
   quantité initiale, catégorie et fournisseur (listes déroulantes). Validez :
   le produit apparaît dans la liste des produits actifs.
5. **Entrée de stock** — Sur un produit, enregistrez une *entrée* (par exemple
   +20 sur le Jus d'orange en rupture) : la quantité augmente et le mouvement
   est ajouté à l'historique.
6. **Sortie de stock** — Enregistrez une *sortie* (par exemple −3) : la
   quantité diminue d'autant.
7. **Sortie impossible refusée** — Tentez une sortie supérieure au stock
   disponible (par exemple sortir 999 unités) : l'application refuse avec un
   message d'erreur clair, et ni la quantité ni l'historique ne changent.
8. **Archivage refusé si stock > 0** — Essayez d'archiver un produit qui a
   encore du stock : l'archivage est refusé.
9. **Archivage autorisé à 0** — Faites sortir tout le stock restant d'un
   produit (quantité = 0), puis archivez-le : il disparaît de la liste des
   produits actifs mais reste visible dans les produits archivés, avec tout
   son historique. (Le Cahier A4 des données de démonstration est déjà dans
   cet état.)
10. **Restauration** — Depuis les produits archivés, restaurez le produit :
    il redevient actif et visible dans la liste principale.
11. **Suppression d'une catégorie référencée refusée** — Essayez de supprimer
    la catégorie « Épicerie », encore utilisée par des produits : la
    suppression est refusée (clé étrangère en `NO ACTION`). Supprimer une
    catégorie sans produit, comme « Surgelés » créée à l'étape 2, fonctionne.
12. **Historique des mouvements** — Menu *Mouvements* : toutes les entrées et
    sorties sont listées, de la plus récente à la plus ancienne, y compris
    celles des produits archivés.

## Structure du projet

```text
Stocko/
├── BaseDeDonnees/
│   ├── CreationBase.sql      Script de création de StockoDB + données démo
│   ├── MigrationSecurite.sql Ajoute les comptes Admin/User à une base existante
│   └── MigrationImages.sql   Ajoute les photos produits à une base existante
├── Controllers/              Contrôleurs MVC (SQL ADO.NET dans les actions)
├── Models/                   Modèles et validation (Data Annotations)
├── Views/
│   ├── Catalogue/            Boutique : catalogue et fiche produit
│   ├── Categories/           Vues des catégories
│   ├── Compte/               Connexion, inscription, accès refusé
│   ├── Panier/               Panier et confirmation d'achat
│   ├── Utilisateurs/         Gestion des comptes (Admin)
│   ├── Dashboard/            Tableau de bord
│   ├── Fournisseurs/         Vues des fournisseurs
│   ├── Mouvements/           Historique des mouvements de stock
│   ├── Produits/             Vues des produits (actifs et archivés)
│   └── Shared/               Gabarit commun (_Layout, etc.)
├── wwwroot/css/              Feuilles de style
├── wwwroot/images/produits/  Photos produits (démo, défaut, uploads admin)
├── Properties/               Paramètres de lancement (port 5123)
├── Stocko.csproj             Fichier projet .NET 10
└── README.md                 Ce fichier
```

## Base de données

**5 tables** : les 4 tables métier d'origine (18 colonnes) plus la table
`Utilisateur`, ajoutée à la demande explicite pour la sécurité
(login Admin / User). Chaque `Id` est une clé primaire `INT IDENTITY` :

| Table | Colonnes |
|---|---|
| `Categorie` | Id, Nom |
| `Fournisseur` | Id, Nom, Telephone, Email |
| `Produit` | Id, Nom, Prix, Quantite, CategorieId, FournisseurId, Actif |
| `MouvementStock` | Id, ProduitId, Type, Quantite, Date |
| `Utilisateur` | Id, Nom, Email, MotDePasseHash, Sel, Role, DateCreation |

> **Risque de conformité :** si l'énoncé de l'examen impose *exactement*
> 4 tables, la table `Utilisateur` fait passer le schéma à 5 tables.
> Validez ce point avec l'enseignant.

- `Produit.CategorieId` → `Categorie.Id`,
  `Produit.FournisseurId` → `Fournisseur.Id`,
  `MouvementStock.ProduitId` → `Produit.Id`, toutes en `ON DELETE NO ACTION` :
  on ne peut pas supprimer une catégorie, un fournisseur ou un produit encore
  référencé.
- Contraintes `CHECK` : `Prix >= 0`, `Produit.Quantite >= 0`,
  `MouvementStock.Quantite > 0`, `Type IN ('Entree', 'Sortie')`.
- `Produit.Actif` est un `BIT NOT NULL DEFAULT 1` ; `MouvementStock.Date` est
  un `DATETIME2 NOT NULL DEFAULT GETDATE()`.
- Index sur chaque clé étrangère et sur `MouvementStock.Date` (décroissant).

## Règles métier

- Un produit actif est affiché par défaut ; un produit archivé
  (`Actif = 0`) n'apparaît que dans la liste des archivés.
- **Stock faible** : quantité ≤ 5. **Rupture** : quantité = 0.
- Une **entrée** augmente le stock, une **sortie** le diminue ; une sortie
  supérieure au stock disponible est refusée, sans aucun changement.
- Tout mouvement est enregistré dans l'historique (`MouvementStock`) en même
  temps que la quantité du produit est mise à jour.
- Aucun mouvement n'est accepté sur un produit archivé ; son historique est
  conservé intégralement.
- L'**archivage** n'est autorisé que si le stock est à 0 ; la **restauration**
  réactive le produit. Archivage et restauration sont des actions POST
  dédiées, protégées contre la falsification de requête (anti-forgery) ;
  `Actif` n'est jamais modifiable depuis les formulaires ordinaires.
- Une catégorie ou un fournisseur encore référencé par un produit ne peut pas
  être supprimé.
- Les prix sont en MAD et ne peuvent pas être négatifs ; les quantités de
  mouvement sont toujours strictement positives (le sens est donné par le
  type : entrée ou sortie).

## Limites

- **Comptes de démonstration** : `admin@stocko.local` et
  `user@stocko.local` ont des mots de passe connus (voir plus haut) ; les
  changer avant tout usage réel. L'application reste prévue pour une
  démonstration locale en classe.
- **Pas de table Commande** : un achat débite le stock et écrit des
  mouvements `Sortie` dans `MouvementStock` ; il n'y a ni numéro de
  commande, ni facture, ni historique d'achat par client.
- **Données de démonstration** fictives (magasin, fournisseurs et prix
  inventés), insérées par le script SQL uniquement si les tables sont vides.
- **Un seul magasin** : pas de gestion multi-magasins, de caisse, de factures,
  de clients ni de commandes fournisseurs.
- Pas de pagination ni de recherche avancée : les listes affichent tous les
  éléments, ce qui convient au volume d'une démonstration.

## Scénario de test sécurité et achat

1. **Admin** — Connectez-vous avec `admin@stocko.local` / `Admin123!` :
   le tableau de bord s'affiche. Menu *Produits* → *+ Nouveau produit* :
   ajoutez un produit, il apparaît dans le catalogue.
2. **Déconnexion**, puis **User** — Connectez-vous avec
   `user@stocko.local` / `User123!` : le catalogue s'affiche, sans menu
   d'administration. Ajoutez des produits au panier (le compteur de
   l'en-tête augmente), ouvrez le panier, modifiez une quantité, puis
   **Valider l'achat** : page de confirmation avec le total.
3. **Vérification stock** — Reconnectez-vous en Admin : la quantité des
   produits achetés a diminué et le menu *Mouvements* montre les sorties
   correspondantes.
4. **Accès refusé** — Connecté en User, tapez `/Produits` ou `/Dashboard`
   dans la barre d'adresse : page « Accès refusé », aucune donnée
   d'administration. L'autorisation est vérifiée côté serveur.
5. **Inscription** — Déconnecté, créez un compte : c'est un compte User.
   En Admin, menu *Utilisateurs* : vous pouvez le promouvoir Admin ou le
   supprimer (jamais votre propre compte).
