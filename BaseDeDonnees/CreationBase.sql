/* ============================================================================
   Stocko - Création de la base de données StockoDB
   ----------------------------------------------------------------------------
   Application de gestion de magasin et de stock (projet académique).
   Technologies : SQL Server (LocalDB ou SQL Server classique), ADO.NET côté
   application. Aucun Entity Framework, aucun scaffold.

   Ce script est idempotent autant que raisonnable :
   - la base n'est créée que si elle n'existe pas ;
   - chaque table n'est créée que si elle n'existe pas ;
   - chaque index n'est créé que s'il n'existe pas ;
   - les données de démonstration ne sont insérées que si la table
     correspondante est vide (relancer le script ne crée donc pas de doublons).

   Schéma : 5 tables. Les 4 tables métier d'origine (18 colonnes) plus la
   table Utilisateur, ajoutée à la demande explicite pour la sécurité
   (login Admin / User) :
   - Categorie      : Id, Nom                                                   (2)
   - Fournisseur    : Id, Nom, Telephone, Email                                 (4)
   - Produit        : Id, Nom, Prix, Quantite, CategorieId, FournisseurId, Actif,
                      ImageUrl (photo locale, NULL = image par défaut)        (8)
   - MouvementStock : Id, ProduitId, Type, Quantite, Date                       (5)
   - Utilisateur    : Id, Nom, Email, MotDePasseHash, Sel, Role, DateCreation   (7)

   Comptes de démonstration (hash PBKDF2, jamais en clair) :
   admin@stocko.local / Admin123! (Admin) et user@stocko.local / User123! (User).
   À changer avant tout usage réel.
   ============================================================================ */

-- ----------------------------------------------------------------------------
-- 1. Création de la base de données (si elle n'existe pas déjà)
-- ----------------------------------------------------------------------------
IF DB_ID(N'StockoDB') IS NULL
BEGIN
    CREATE DATABASE StockoDB;
END
GO

USE StockoDB;
GO

-- ----------------------------------------------------------------------------
-- 2. Table Categorie : les familles de produits (Épicerie, Boissons, ...)
-- ----------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.Categorie', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Categorie
    (
        Id  INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Categorie PRIMARY KEY,
        Nom NVARCHAR(100) NOT NULL
    );
END
GO

-- ----------------------------------------------------------------------------
-- 3. Table Fournisseur : les entreprises qui livrent le magasin
--    Telephone et Email sont facultatifs (NULL autorisé).
-- ----------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.Fournisseur', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Fournisseur
    (
        Id        INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Fournisseur PRIMARY KEY,
        Nom       NVARCHAR(100) NOT NULL,
        Telephone NVARCHAR(30)  NULL,
        Email     NVARCHAR(150) NULL
    );
END
GO

-- ----------------------------------------------------------------------------
-- 4. Table Produit : les articles vendus par le magasin
--    - Prix en dirhams (MAD), jamais négatif ;
--    - Quantite = stock actuel, jamais négatif ;
--    - Actif = 1 : produit visible et utilisable ;
--      Actif = 0 : produit archivé (autorisé uniquement si Quantite = 0,
--                  règle appliquée par l'application) ;
--    - clés étrangères en NO ACTION : impossible de supprimer une catégorie
--      ou un fournisseur encore référencé par un produit.
-- ----------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.Produit', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Produit
    (
        Id            INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Produit PRIMARY KEY,
        Nom           NVARCHAR(100)  NOT NULL,
        Prix          DECIMAL(18,2)  NOT NULL
            CONSTRAINT CK_Produit_Prix CHECK (Prix >= 0),
        Quantite      INT            NOT NULL
            CONSTRAINT CK_Produit_Quantite CHECK (Quantite >= 0),
        CategorieId   INT            NOT NULL
            CONSTRAINT FK_Produit_Categorie
                FOREIGN KEY REFERENCES dbo.Categorie (Id)
                ON DELETE NO ACTION
                ON UPDATE NO ACTION,
        FournisseurId INT            NOT NULL
            CONSTRAINT FK_Produit_Fournisseur
                FOREIGN KEY REFERENCES dbo.Fournisseur (Id)
                ON DELETE NO ACTION
                ON UPDATE NO ACTION,
        Actif         BIT            NOT NULL
            CONSTRAINT DF_Produit_Actif DEFAULT 1,
        ImageUrl      NVARCHAR(300)  NULL
    );
END
GO

-- Colonne ImageUrl ajoutée après coup (photos produits) : si la table
-- Produit existait déjà sans elle, on l'ajoute sans toucher aux données.
IF COL_LENGTH(N'dbo.Produit', N'ImageUrl') IS NULL
BEGIN
    ALTER TABLE dbo.Produit ADD ImageUrl NVARCHAR(300) NULL;
END
GO

-- ----------------------------------------------------------------------------
-- 5. Table MouvementStock : historique des entrées et sorties de stock
--    - Type vaut uniquement 'Entree' ou 'Sortie' (sans accent, valeur technique) ;
--    - Quantite est toujours strictement positive : le sens du mouvement est
--      donné par Type, pas par le signe ;
--    - Date est remplie automatiquement avec GETDATE() si elle n'est pas
--      fournie (cohérent avec l'application, qui utilise aussi l'heure locale) ;
--    - clé étrangère en NO ACTION : l'historique d'un produit ne peut pas
--      être supprimé en cascade.
-- ----------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.MouvementStock', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MouvementStock
    (
        Id        INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_MouvementStock PRIMARY KEY,
        ProduitId INT           NOT NULL
            CONSTRAINT FK_MouvementStock_Produit
                FOREIGN KEY REFERENCES dbo.Produit (Id)
                ON DELETE NO ACTION
                ON UPDATE NO ACTION,
        [Type]    NVARCHAR(10)  NOT NULL
            CONSTRAINT CK_MouvementStock_Type CHECK ([Type] IN ('Entree', 'Sortie')),
        Quantite  INT           NOT NULL
            CONSTRAINT CK_MouvementStock_Quantite CHECK (Quantite > 0),
        [Date]    DATETIME2     NOT NULL
            CONSTRAINT DF_MouvementStock_Date DEFAULT GETDATE()
    );
END
GO

-- ----------------------------------------------------------------------------
-- 6. Index : sur chaque clé étrangère (jointures et contrôles de suppression)
--    et sur la date des mouvements, du plus récent au plus ancien (historique).
-- ----------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_Produit_CategorieId'
                 AND object_id = OBJECT_ID(N'dbo.Produit'))
BEGIN
    CREATE INDEX IX_Produit_CategorieId
        ON dbo.Produit (CategorieId);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_Produit_FournisseurId'
                 AND object_id = OBJECT_ID(N'dbo.Produit'))
BEGIN
    CREATE INDEX IX_Produit_FournisseurId
        ON dbo.Produit (FournisseurId);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_MouvementStock_ProduitId'
                 AND object_id = OBJECT_ID(N'dbo.MouvementStock'))
BEGIN
    CREATE INDEX IX_MouvementStock_ProduitId
        ON dbo.MouvementStock (ProduitId);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_MouvementStock_Date'
                 AND object_id = OBJECT_ID(N'dbo.MouvementStock'))
BEGIN
    CREATE INDEX IX_MouvementStock_Date
        ON dbo.MouvementStock ([Date] DESC);
END
GO

-- ============================================================================
-- 7. Données de démonstration (magasin marocain, prix en MAD)
--    Insérées uniquement si la table concernée est vide.
--    Les produits et les mouvements référencent les catégories, fournisseurs
--    et produits par sous-requête sur le Nom : le script reste ainsi correct
--    quelles que soient les valeurs d'identité générées.
-- ============================================================================

-- 7.1 Catégories (5)
IF NOT EXISTS (SELECT 1 FROM dbo.Categorie)
BEGIN
    INSERT INTO dbo.Categorie (Nom) VALUES
        (N'Épicerie'),
        (N'Boissons'),
        (N'Hygiène'),
        (N'Électronique'),
        (N'Papeterie');
END
GO

-- 7.2 Fournisseurs (4, entreprises marocaines fictives)
IF NOT EXISTS (SELECT 1 FROM dbo.Fournisseur)
BEGIN
    INSERT INTO dbo.Fournisseur (Nom, Telephone, Email) VALUES
        (N'Atlas Distribution',   N'0661234567', N'contact@atlas-distribution.ma'),
        (N'Maghreb Négoce',       N'0662345678', N'commandes@maghreb-negoce.ma'),
        (N'Casa Hygiène & Santé', N'0663456789', N'contact@casa-hygiene.ma'),
        (N'TechnoMaroc',          N'0664567890', N'ventes@technomaroc.ma');
END
GO

-- 7.3 Produits (10)
--     Cas de démonstration inclus :
--     - stock faible (Quantite <= 5) : Thé vert 250 g (5), Savon liquide 500 ml (4) ;
--     - rupture de stock (Quantite = 0, produit actif) : Jus d'orange 1 L ;
--     - produit archivé (Actif = 0, Quantite = 0) : Cahier A4 96 pages.
IF NOT EXISTS (SELECT 1 FROM dbo.Produit)
BEGIN
    INSERT INTO dbo.Produit (Nom, Prix, Quantite, CategorieId, FournisseurId, Actif, ImageUrl)
    VALUES
        (N'Huile d''olive 1 L',          89.90,  48,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Épicerie'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'Atlas Distribution'), 1, N'/images/produits/huile-olive.jpg'),
        (N'Sucre blanc 1 kg',             8.50, 120,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Épicerie'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'Maghreb Négoce'), 1, N'/images/produits/sucre-blanc.jpg'),
        (N'Thé vert 250 g',              32.00,   5,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Épicerie'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'Atlas Distribution'), 1, N'/images/produits/the-vert.jpg'),
        (N'Eau minérale 1,5 L (pack de 6)', 24.00, 80,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Boissons'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'Maghreb Négoce'), 1, N'/images/produits/eau-minerale.jpg'),
        (N'Jus d''orange 1 L',           14.90,   0,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Boissons'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'Atlas Distribution'), 1, N'/images/produits/jus-orange.jpg'),
        (N'Shampooing 400 ml',           39.90,  35,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Hygiène'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'Casa Hygiène & Santé'), 1, N'/images/produits/shampooing.jpg'),
        (N'Savon liquide 500 ml',        19.90,   4,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Hygiène'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'Casa Hygiène & Santé'), 1, N'/images/produits/savon-liquide.jpg'),
        (N'Écouteurs sans fil',         249.00,  18,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Électronique'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'TechnoMaroc'), 1, N'/images/produits/ecouteurs-sans-fil.jpg'),
        (N'Clé USB 64 Go',               79.00,  60,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Électronique'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'TechnoMaroc'), 1, N'/images/produits/cle-usb.jpg'),
        (N'Cahier A4 96 pages',          12.50,   0,
            (SELECT Id FROM dbo.Categorie   WHERE Nom = N'Papeterie'),
            (SELECT Id FROM dbo.Fournisseur WHERE Nom = N'Maghreb Négoce'), 0, N'/images/produits/cahier-a4.jpg');
END
GO

-- 7.4 Mouvements de stock (20 : une entrée puis une sortie par produit)
--     Dates récentes, calculées par rapport à GETDATE() pour que la
--     démonstration reste toujours d'actualité.
--     Cohérence : pour chaque produit, Entrée - Sortie = Quantite actuelle.
--     Exemple : Huile d'olive 60 - 12 = 48 ; Jus d'orange 50 - 50 = 0 (rupture) ;
--     Cahier A4 40 - 40 = 0, puis archivage (l'historique est conservé).
IF NOT EXISTS (SELECT 1 FROM dbo.MouvementStock)
BEGIN
    INSERT INTO dbo.MouvementStock (ProduitId, [Type], Quantite, [Date])
    VALUES
        -- Huile d'olive 1 L : 60 - 12 = 48
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Huile d''olive 1 L'),
            'Entree', 60, DATEADD(DAY, -21, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Huile d''olive 1 L'),
            'Sortie', 12, DATEADD(DAY, -3, GETDATE())),
        -- Sucre blanc 1 kg : 150 - 30 = 120
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Sucre blanc 1 kg'),
            'Entree', 150, DATEADD(DAY, -20, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Sucre blanc 1 kg'),
            'Sortie', 30, DATEADD(DAY, -2, GETDATE())),
        -- Thé vert 250 g : 40 - 35 = 5 (stock faible)
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Thé vert 250 g'),
            'Entree', 40, DATEADD(DAY, -18, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Thé vert 250 g'),
            'Sortie', 35, DATEADD(DAY, -1, GETDATE())),
        -- Eau minérale 1,5 L (pack de 6) : 100 - 20 = 80
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Eau minérale 1,5 L (pack de 6)'),
            'Entree', 100, DATEADD(DAY, -15, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Eau minérale 1,5 L (pack de 6)'),
            'Sortie', 20, DATEADD(DAY, -4, GETDATE())),
        -- Jus d'orange 1 L : 50 - 50 = 0 (rupture de stock)
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Jus d''orange 1 L'),
            'Entree', 50, DATEADD(DAY, -14, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Jus d''orange 1 L'),
            'Sortie', 50, DATEADD(DAY, -1, GETDATE())),
        -- Shampooing 400 ml : 50 - 15 = 35
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Shampooing 400 ml'),
            'Entree', 50, DATEADD(DAY, -12, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Shampooing 400 ml'),
            'Sortie', 15, DATEADD(DAY, -5, GETDATE())),
        -- Savon liquide 500 ml : 30 - 26 = 4 (stock faible)
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Savon liquide 500 ml'),
            'Entree', 30, DATEADD(DAY, -11, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Savon liquide 500 ml'),
            'Sortie', 26, DATEADD(DAY, -2, GETDATE())),
        -- Écouteurs sans fil : 25 - 7 = 18
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Écouteurs sans fil'),
            'Entree', 25, DATEADD(DAY, -10, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Écouteurs sans fil'),
            'Sortie', 7, DATEADD(DAY, -3, GETDATE())),
        -- Clé USB 64 Go : 80 - 20 = 60
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Clé USB 64 Go'),
            'Entree', 80, DATEADD(DAY, -9, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Clé USB 64 Go'),
            'Sortie', 20, DATEADD(DAY, -6, GETDATE())),
        -- Cahier A4 96 pages : 40 - 40 = 0, produit ensuite archivé
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Cahier A4 96 pages'),
            'Entree', 40, DATEADD(DAY, -30, GETDATE())),
        ((SELECT Id FROM dbo.Produit WHERE Nom = N'Cahier A4 96 pages'),
            'Sortie', 40, DATEADD(DAY, -8, GETDATE()));
END
GO

-- ----------------------------------------------------------------------------
-- 7.5 Table Utilisateur : comptes Admin / User (sécurité)
--     Ajoutée à la demande explicite : login qui distingue l'administrateur
--     (contrôle complet) du client User (catalogue et achats).
--     Mot de passe haché PBKDF2 SHA-256 (600 000 itérations) + sel,
--     jamais en clair. Comptes de démonstration à changer :
--     admin@stocko.local / Admin123! et user@stocko.local / User123!
-- ----------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.Utilisateur', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Utilisateur
    (
        Id             INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Utilisateur PRIMARY KEY,
        Nom            NVARCHAR(100) NOT NULL,
        Email          NVARCHAR(150) NOT NULL
            CONSTRAINT UQ_Utilisateur_Email UNIQUE,
        MotDePasseHash NVARCHAR(200) NOT NULL,
        Sel            NVARCHAR(100) NOT NULL,
        Role           NVARCHAR(20)  NOT NULL
            CONSTRAINT CK_Utilisateur_Role CHECK (Role IN (N'Admin', N'User')),
        DateCreation   DATETIME2     NOT NULL
            CONSTRAINT DF_Utilisateur_DateCreation DEFAULT SYSDATETIME()
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Utilisateur WHERE Email = N'admin@stocko.local')
BEGIN
    INSERT INTO dbo.Utilisateur (Nom, Email, MotDePasseHash, Sel, Role)
    VALUES (N'Administrateur', N'admin@stocko.local',
            N'1dVm0uVaYfM+7yZDIpAPuPU83LobmXDIxXVRqFZz8Mg=',
            N'n89eoxg7RNnUc4RFEQpS7A==', N'Admin');
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Utilisateur WHERE Email = N'user@stocko.local')
BEGIN
    INSERT INTO dbo.Utilisateur (Nom, Email, MotDePasseHash, Sel, Role)
    VALUES (N'Client Démo', N'user@stocko.local',
            N'VgRkzSr7N+VJikZ3IEaF5ncIiYmLmi5ofReQwQnphB4=',
            N'CLeWKDH429Gz2bwKM5cUyw==', N'User');
END
GO

-- ============================================================================
-- 8. Contrôles finaux : vérifier le contenu après exécution du script
-- ============================================================================

-- 8.1 Nombre de lignes par table
--     (attendu après une première exécution : 5, 4, 10, 20, 2)
SELECT N'Categorie'      AS TableNom, COUNT(*) AS NombreLignes FROM dbo.Categorie
UNION ALL
SELECT N'Fournisseur',    COUNT(*) FROM dbo.Fournisseur
UNION ALL
SELECT N'Produit',        COUNT(*) FROM dbo.Produit
UNION ALL
SELECT N'MouvementStock', COUNT(*) FROM dbo.MouvementStock
UNION ALL
SELECT N'Utilisateur',    COUNT(*) FROM dbo.Utilisateur;

-- 8.2 Produits avec leur catégorie et leur fournisseur
SELECT
    p.Id,
    p.Nom        AS Produit,
    p.Prix,
    p.Quantite,
    p.Actif,
    p.ImageUrl,
    c.Nom        AS Categorie,
    f.Nom        AS Fournisseur
FROM dbo.Produit AS p
INNER JOIN dbo.Categorie   AS c ON c.Id = p.CategorieId
INNER JOIN dbo.Fournisseur AS f ON f.Id = p.FournisseurId
ORDER BY c.Nom, p.Nom;
GO
