# Stocko

Stocko is a small academic exam project for store and inventory management.
Keep the code simple enough to explain in class. Use French for all user-facing
text, including labels, navigation, validation messages and errors.

## Scope and workflow

- Phase 1 covers course review, environment checks, Git setup and documentation only.
  Wait for a later phase before creating application code or database objects.
- Obtain explicit confirmation before installing software or pushing to GitHub.
- The intended origin is https://github.com/Matboua/stocko.git.
- No SDK version was specified in the reviewed materials. .NET 10 LTS is
  recommended pending confirmation.

## Implementation rules for later phases

Prioritize the teacher's PDFs in `../ASP.NET + ADO.NET/`, especially
`Chap 2 - AspNet core CRUD ADO_NET.pdf` for data access and
`Chap 1 - AspNet core MVC-Hightech.pdf` for MVC, forms and Razor.

- Use C#, ASP.NET Core MVC, Microsoft SQL Server and connected ADO.NET
  with Microsoft.Data.SqlClient.
- Write controllers and Razor views by hand, including CRUD. Do not use
  automatic scaffolding, even where the slides demonstrate generated views.
- Write SQL directly in controller actions. Use SqlConnection and SqlCommand,
  open the connection for the operation and dispose resources with using.
  Read with SqlDataReader and use ExecuteNonQuery for writes.
- Bind input through named SQL parameters. Never concatenate input into SQL.
- Use Data Annotations on models and check ModelState.IsValid before writes.
- Avoid Entity Framework, repositories, additional frameworks and unnecessary layers.
- Read DefaultConnection from configuration. Keep credentials in environment
  variables or user secrets. Commit only non-sensitive configuration.

## Database

Originally exactly four tables and 18 columns. At the owner's explicit
request, a fifth table `Utilisateur` was added for security (Admin/User
login), so the schema is now five tables. If the exam statement imposes
exactly four tables, this addition is a compliance risk to validate with
the teacher. Each Id is a primary key.

| Table | Columns |
| --- | --- |
| Categorie | Id, Nom |
| Fournisseur | Id, Nom, Telephone, Email |
| Produit | Id, Nom, Prix, Quantite, CategorieId, FournisseurId, Actif, ImageUrl |
| MouvementStock | Id, ProduitId, Type, Quantite, Date |
| Utilisateur | Id, Nom, Email, MotDePasseHash, Sel, Role, DateCreation |

Produit.CategorieId references Categorie.Id and Produit.FournisseurId references
Fournisseur.Id. MouvementStock.ProduitId references Produit.Id.

Produit.Actif is BIT NOT NULL DEFAULT 1. Show active products by default.
Only archive products with zero stock. Archive and restore through dedicated
anti-forgery protected POST actions. Never bind Actif in ordinary forms.
Reject movements for archived products while retaining all movement history
and foreign key deletion restrictions.

## Security and roles (added at the owner's request)

- Cookie authentication, claims Nom/Email/Role. Passwords hashed with
  PBKDF2 SHA-256 (600,000 iterations, random salt, constant-time compare),
  never stored or logged in clear text. No ASP.NET Identity, no extra package.
- `Admin` controls everything: dashboard, CRUD, movements, user management.
  `User` sees the public catalogue, uses a session cart and buys; checkout
  is one SQL transaction (conditional stock debit + `Sortie` movements).
  There is no order table.
- Authorization is enforced server-side with `[Authorize]` /
  `[Authorize(Roles = "Admin")]`, not only by hiding buttons.
- Registration always creates a `User`, never an `Admin`.
- Demo accounts are seeded by the SQL scripts with precomputed hashes and
  documented in the README only; they must be changed before real use.
- Shop UI is marketplace-inspired (header search, category bar, product
  cards, yellow/orange add-to-cart) with hand-written CSS only: no
  external images, logos, Bootstrap, jQuery or CDN.
- Product photos are local files under `wwwroot/images/produits/`
  (demo photos + `defaut.jpg` fallback when `Produit.ImageUrl` is NULL).
  The Admin may upload a photo on product create/edit: server-side
  validation (.jpg/.jpeg/.png/.webp, 2 MB max), random GUID file name in
  `wwwroot/images/produits/uploads/`, path stored in `Produit.ImageUrl`
  via parameterized ADO.NET; replaced uploads are deleted, demo photos
  never are. `BaseDeDonnees/MigrationImages.sql` adds the column and demo
  photo paths to an existing database (idempotent).
