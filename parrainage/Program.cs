using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

using parrainage;
using parrainage.interfaces;
using parrainage.services;

var builder = WebApplication.CreateBuilder(args);
// Configure CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend",
        policy =>
        {
            policy.WithOrigins("http://localhost:4200")
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        });
});

builder.Services.AddDbContext<ParrainageDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        b => b.MigrationsAssembly(typeof(ParrainageDbContext).Assembly.FullName)));
builder.Services.AddScoped<IEmailService, EmailService>();

// Add services to the container.
builder.Services.AddControllers();

builder.Services.AddHttpClient();
builder.Services.AddHttpClient("UtilisateurService", client =>
{
    client.BaseAddress = new Uri("http://localhost:5038");
});

builder.Services.AddHttpClient("CagnotteService", client =>
{
    client.BaseAddress = new Uri("http://localhost:5139"); // The base URL of the CagnotteService microservice
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});


// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "GestionCagnotte API", Version = "v1" });
    // Ajoutez ici des configurations supplémentaires si nécessaire
});

var app = builder.Build();
app.UseCors("AllowFrontend");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthorization();

app.MapControllers();

app.Run();
