using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);

// Messages de validation du modèle en français.
builder.Services.AddControllersWithViews(options =>
{
    var messages = options.ModelBindingMessageProvider;
    messages.SetValueMustNotBeNullAccessor(_ => "Ce champ est obligatoire.");
    messages.SetAttemptedValueIsInvalidAccessor((_, champ) => $"Valeur invalide pour le champ « {champ} ».");
    messages.SetValueMustBeANumberAccessor(champ => $"Le champ « {champ} » doit être un nombre.");
});

// Authentification par cookie : les claims (nom, e-mail, rôle) voyagent
// dans un cookie signé par ASP.NET Core. Aucun package ajouté.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Compte/Connexion";
        options.AccessDeniedPath = "/Compte/AccesRefuse";
        options.Cookie.Name = "Stocko.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();

// Session : elle contient uniquement le panier (JSON), pas l'identité.
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "Stocko.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.IdleTimeout = TimeSpan.FromHours(2);
});

// Option --test-db : vérifie uniquement la connexion à la base, puis s'arrête.
if (args.Contains("--test-db"))
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("La connexion DefaultConnection est absente.");
    using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();
    Console.WriteLine($"Connexion réussie à {connection.Database}.");
    return;
}

var app = builder.Build();

// Culture française : dates et nombres (virgule décimale) au format fr-FR.
app.UseRequestLocalization("fr-FR");
app.UseStaticFiles();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// Route par défaut : Accueil redirige selon le rôle
// (Admin -> tableau de bord, User/visiteur -> catalogue).
app.MapControllerRoute("default", "{controller=Accueil}/{action=Index}/{id?}");
app.Run();
