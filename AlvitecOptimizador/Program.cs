using AlvitecOptimizador.Models;
using AlvitecOptimizador.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSession();
builder.Services.AddRazorPages();
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AddPageRoute("/Optimizador", "");
});


builder.Services.AddSingleton<ServicioOptimizador>();
builder.Services.AddDbContext<AlvitecContext>(options =>
    options.UseMySQL(builder.Configuration.GetConnectionString("DefaultConnection")));



var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AlvitecContext>();
    try
    {
        dbContext.Database.OpenConnection();
        Console.WriteLine(" Conexión exitosa a la base de datos!");
        dbContext.Database.CloseConnection();
    }
    catch (Exception ex)
    {
        Console.WriteLine("Error al conectar: " + ex.Message);
    }
}


if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseSession(); 

app.UseRouting();
app.UseAuthorization();
app.MapRazorPages();



app.Run();