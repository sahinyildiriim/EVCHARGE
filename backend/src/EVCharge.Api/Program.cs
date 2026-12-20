using EVCharge.Api.Infrastructure;
using EVCharge.Core.Stations;
using EVCharge.Infrastructure;
using EVCharge.Infrastructure.Data;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApi(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // The OpenAPI document and an interactive reference at /scalar.
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference(options => options.WithTitle("EVCharge API")).AllowAnonymous();
}
else
{
    // In development the phone talks to the API over plain HTTP on the local network.
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(ApiServiceCollectionExtensions.CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

await DataSeeder.InitializeAsync(app.Services);

// "dotnet run -- import-stations": import from Open Charge Map, print the summary and exit.
if (args.Contains("import-stations"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var result = await scope.ServiceProvider.GetRequiredService<IStationImporter>().ImportAsync(CancellationToken.None);
    Console.WriteLine(
        $"Open Charge Map: {result.Fetched} alındı, {result.Created} eklendi, {result.Updated} güncellendi, " +
        $"{result.Deactivated} pasifleştirildi, {result.Skipped} atlandı.");
    foreach (var warning in result.Warnings)
    {
        Console.WriteLine($"Uyarı: {warning}");
    }

    return;
}

// "dotnet run -- check-iyzico": try every payment call against the iyzico sandbox and exit.
if (args.Contains("check-iyzico"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var check = scope.ServiceProvider.GetService<EVCharge.Infrastructure.Payments.Iyzico.IyzicoSandboxCheck>();
    var passed = check is not null && await check.RunAsync(Console.Out, CancellationToken.None);
    if (check is null)
    {
        Console.WriteLine("iyzico kullanılmıyor (Payments:Provider 'Iyzico' değil).");
    }

    Environment.ExitCode = passed ? 0 : 1;
    return;
}

app.Run();

/// <summary>Exposed so integration tests can host the API with WebApplicationFactory.</summary>
public partial class Program;
