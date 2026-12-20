/* ============================================================================
   Stocko - Migration : photos des produits
   ----------------------------------------------------------------------------
   À exécuter UNE fois sur une base StockoDB déjà créée (par exemple celle
   de la démonstration), après avoir mis à jour les fichiers de l'application.
   Script idempotent : on peut le relancer sans risque.

   Ce qu'il fait, sans toucher au stock ni aux mouvements :
   1. ajoute la colonne Produit.ImageUrl si elle n'existe pas encore ;
   2. renseigne la photo locale des 10 produits de démonstration
      (fichiers dans wwwroot/images/produits/), uniquement si ImageUrl
      est encore NULL : une photo choisie par l'admin n'est jamais écrasée.

   Les produits sans photo affichent l'image par défaut
   /images/produits/defaut.jpg côté application.
   ============================================================================ */

USE StockoDB;
GO

-- 1. Colonne ImageUrl (chemin local de la photo, NULL = pas de photo)
IF COL_LENGTH(N'dbo.Produit', N'ImageUrl') IS NULL
BEGIN
    ALTER TABLE dbo.Produit ADD ImageUrl NVARCHAR(300) NULL;
END
GO

-- 2. Photos des produits de démonstration (par Nom, si pas encore renseignées)
UPDATE dbo.Produit SET ImageUrl = N'/images/produits/huile-olive.jpg'
WHERE Nom = N'Huile d''olive 1 L' AND ImageUrl IS NULL;

UPDATE dbo.Produit SET ImageUrl = N'/images/produits/sucre-blanc.jpg'
WHERE Nom = N'Sucre blanc 1 kg' AND ImageUrl IS NULL;

UPDATE dbo.Produit SET ImageUrl = N'/images/produits/the-vert.jpg'
WHERE Nom = N'Thé vert 250 g' AND ImageUrl IS NULL;

UPDATE dbo.Produit SET ImageUrl = N'/images/produits/eau-minerale.jpg'
WHERE Nom = N'Eau minérale 1,5 L (pack de 6)' AND ImageUrl IS NULL;

UPDATE dbo.Produit SET ImageUrl = N'/images/produits/jus-orange.jpg'
WHERE Nom = N'Jus d''orange 1 L' AND ImageUrl IS NULL;

UPDATE dbo.Produit SET ImageUrl = N'/images/produits/shampooing.jpg'
WHERE Nom = N'Shampooing 400 ml' AND ImageUrl IS NULL;

UPDATE dbo.Produit SET ImageUrl = N'/images/produits/savon-liquide.jpg'
WHERE Nom = N'Savon liquide 500 ml' AND ImageUrl IS NULL;

UPDATE dbo.Produit SET ImageUrl = N'/images/produits/ecouteurs-sans-fil.jpg'
WHERE Nom = N'Écouteurs sans fil' AND ImageUrl IS NULL;

UPDATE dbo.Produit SET ImageUrl = N'/images/produits/cle-usb.jpg'
WHERE Nom = N'Clé USB 64 Go' AND ImageUrl IS NULL;

UPDATE dbo.Produit SET ImageUrl = N'/images/produits/cahier-a4.jpg'
WHERE Nom = N'Cahier A4 96 pages' AND ImageUrl IS NULL;
GO

-- 3. Contrôle : produits et leur photo
SELECT Id, Nom, Quantite, Actif, ImageUrl
FROM dbo.Produit
ORDER BY Nom;
GO
