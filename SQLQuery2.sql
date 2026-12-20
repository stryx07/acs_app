/* ============================================================================
   Stocko - Migration sécurité : comptes Admin / User
   ----------------------------------------------------------------------------
   À exécuter UNE FOIS sur la base StockoDB déjà existante.
   Ce script est idempotent : il crée la table Utilisateur si elle est
   absente et insère les comptes de démonstration s'ils sont absents.
   Il ne touche pas aux données de stock (catégories, produits, mouvements).

   Comptes de démonstration (mots de passe hachés PBKDF2 SHA-256,
   600 000 itérations, sel aléatoire ; jamais en clair dans la base) :
   - admin@stocko.local  /  Admin123!   (rôle Admin)
   - user@stocko.local   /  User123!    (rôle User)
   À changer avant tout usage réel.
   ============================================================================ */

USE StockoDB;
GO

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

-- Contrôle : les comptes présents (sans hash ni sel).
SELECT Id, Nom, Email, Role, DateCreation
FROM dbo.Utilisateur
ORDER BY Role ASC, Nom ASC;
GO
