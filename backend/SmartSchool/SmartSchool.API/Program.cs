using Scalar.AspNetCore;
using SmartSchool.API.Data;
using SmartSchool.API.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddSmartSchoolApi()
    .AddSmartSchoolServices(builder.Configuration)
    .AddSmartSchoolAuthentication(builder.Configuration);

var app = builder.Build();

// `dotnet run -- --seed` seeds roles and the platform admin, then exits without serving requests.
if (args.Contains(DbSeeder.CommandLineFlag))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
    return;
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
