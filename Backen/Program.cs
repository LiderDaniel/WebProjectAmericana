using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// --------------------
// Configuración básica
// --------------------

// DbContext (ajusta "DefaultConnection" en appsettings.json)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// CORS: permitir frontend en 8081 y 5500 (ajusta según tu frontend)
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(
                "http://127.0.0.1:8081",
                "http://localhost:8081",
                "http://localhost:8082",
                "http://127.0.0.1:5500",
                "http://localhost:5500")
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

// Session
builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;

    // Para permitir cookies cross-site desde otro puerto en desarrollo:
    options.Cookie.SameSite = SameSiteMode.None;

    // En desarrollo local con HTTP:
    options.Cookie.SecurePolicy = CookieSecurePolicy.None;

    // En producción con HTTPS, cambia a:
    // options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

// --------------------
// Construir app
// --------------------
var app = builder.Build();

// 1. EL ORDEN IMPORTANTE: CORS debe ser de lo primero
app.UseCors();

// 2. MODIFICACIÓN DE CABECERAS (Solo las necesarias por ahora)
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    // Comenta la línea de CSP temporalmente para descartar bloqueos
    // context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; ...";
    await next();
});


app.UseSession();

// --- ENDPOINTS: CIUDADES ---
app.MapGet("/api/ciudades", async (AppDbContext db) => await db.Ciudades.ToListAsync());

app.MapPost("/api/ciudades", async (Ciudad c, AppDbContext db) =>
{
    if (string.IsNullOrEmpty(c.Descripcion)) return Results.BadRequest("Descripción obligatoria");
    db.Ciudades.Add(c);
    await db.SaveChangesAsync();
    return Results.Created($"/api/ciudades/{c.idCiudad}", c);
});

app.MapPut("/api/ciudades/{id}", async (int id, Ciudad c, AppDbContext db) =>
{
    var ciudad = await db.Ciudades.FindAsync(id);
    if (ciudad is null) return Results.NotFound();
    ciudad.Descripcion = c.Descripcion;
    await db.SaveChangesAsync();
    return Results.NoContent();
});

app.MapDelete("/api/ciudades/{id}", async (int id, AppDbContext db) =>
{
    if (await db.Ciudades.FindAsync(id) is Ciudad c)
    {
        db.Ciudades.Remove(c);
        await db.SaveChangesAsync();
        return Results.Ok(new { message = "Borrado con éxito" });
    }
    return Results.NotFound();
});

// --- ENDPOINTS: EVENTOS ---
app.MapGet("/api/eventos", async (AppDbContext db) => await db.Eventos.ToListAsync());

app.MapPost("/api/eventos", async (Evento e, AppDbContext db) =>
{
    db.Eventos.Add(e);
    await db.SaveChangesAsync();
    return Results.Created($"/api/eventos/{e.idEvento}", e);
});

app.MapPut("/api/eventos/{id}", async (int id, Evento e, AppDbContext db) =>
{
    var evento = await db.Eventos.FindAsync(id);
    if (evento is null) return Results.NotFound();
    evento.Descripcion = e.Descripcion;
    evento.FechaEvento = e.FechaEvento;
    evento.HoraEvento = e.HoraEvento;
    evento.EstadoEvento = e.EstadoEvento;
    await db.SaveChangesAsync();
    return Results.NoContent();
});

app.MapDelete("/api/eventos/{id}", async (int id, AppDbContext db) =>
{
    if (await db.Eventos.FindAsync(id) is Evento e)
    {
        db.Eventos.Remove(e);
        await db.SaveChangesAsync();
        return Results.Ok();
    }
    return Results.NotFound();
});

// --- ENDPOINTS: ASISTENCIAS ---
app.MapGet("/api/asistencias", async (AppDbContext db) => await db.Asistencias.ToListAsync());

app.MapPost("/api/asistencias", async (Asistencia a, AppDbContext db) =>
{
    try
    {
        db.Asistencias.Add(a);
        await db.SaveChangesAsync();
        return Results.Ok(a);
    }
    catch (Exception ex)
    {
        return Results.BadRequest($"Error en registro: {ex.Message}");
    }
});

// --- ENDPOINTS: PERSONAS (CON SESIÓN) ---
app.MapGet("/api/personas", async (AppDbContext db) => await db.Personas.ToListAsync());

app.MapGet("/api/personas/buscar/{cedula}", async (string cedula, AppDbContext db) =>
{
    var persona = await db.Personas.FirstOrDefaultAsync(p => p.Cedula == cedula);
    return persona is not null ? Results.Ok(persona) : Results.NotFound();
});

app.MapPost("/api/personas", async (Persona p, AppDbContext db, HttpContext context) =>
{
    db.Personas.Add(p);
    await db.SaveChangesAsync();

    // Guardar en sesión (activa cookie)
    context.Session.SetString("UsuarioNombre", p.Nombre);
    context.Session.SetString("RegistroFecha", DateTime.Now.ToString());

    return Results.Ok(p);
});

app.MapDelete("/api/personas/{id}", async (int id, AppDbContext db) =>
{
    if (await db.Personas.FindAsync(id) is Persona p)
    {
        db.Personas.Remove(p);
        await db.SaveChangesAsync();
        return Results.Ok();
    }
    return Results.NotFound();
});

app.MapGet("/api/personas/sesion", (HttpContext context) =>
{
    var nombre = context.Session.GetString("UsuarioNombre");

    if (string.IsNullOrEmpty(nombre))
    {
        return Results.NotFound(new { mensaje = "No hay sesión activa" });
    }

    return Results.Ok(new { nombre = nombre });
});

// Iniciar la app
app.Run();


// --------------------
// MODELOS Y CONTEXTO
// --------------------

public class Evento
{
    public int idEvento { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public DateOnly FechaEvento { get; set; }
    public TimeOnly HoraEvento { get; set; }
    public string EstadoEvento { get; set; } = string.Empty;
}

public class Persona
{
    public int IdPersona { get; set; }
    public int IdCiudad { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Cedula { get; set; } = string.Empty;
    public string? Sexo { get; set; }
    public string? Direccion { get; set; }
    public string? Telefono { get; set; }
    public string? Mail { get; set; }
}

public class Ciudad
{
    public int idCiudad { get; set; }
    public string Descripcion { get; set; } = string.Empty;
}

public class Asistencia
{
    public int idAsistencia { get; set; }
    public int idEvento { get; set; }
    public int idPersona { get; set; }
    public int idCiudad { get; set; }
    public bool Asistira { get; set; }
    public string Estado { get; set; } = string.Empty;
}

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Evento> Eventos => Set<Evento>();
    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<Ciudad> Ciudades => Set<Ciudad>();
    public DbSet<Asistencia> Asistencias => Set<Asistencia>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Evento>().ToTable("Evento").HasKey(e => e.idEvento);
        modelBuilder.Entity<Persona>().ToTable("Persona").HasKey(p => p.IdPersona);
        modelBuilder.Entity<Ciudad>().ToTable("Ciudad").HasKey(c => c.idCiudad);
        modelBuilder.Entity<Asistencia>().ToTable("Asistencia").HasKey(a => a.idAsistencia);

        // Converters para DateOnly y TimeOnly (EF Core)
        modelBuilder.Entity<Evento>()
            .Property(e => e.FechaEvento)
            .HasConversion(
                v => v.ToDateTime(TimeOnly.MinValue),
                v => DateOnly.FromDateTime(v));

        modelBuilder.Entity<Evento>()
            .Property(e => e.HoraEvento)
            .HasConversion(
                v => v.ToTimeSpan(),
                v => TimeOnly.FromTimeSpan(v));
    }
}
