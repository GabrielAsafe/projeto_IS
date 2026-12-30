using WaterValve;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();

var threshold = builder.Configuration
    .GetValue<int>("Valve:Threshold", 40);

if (threshold < 0 || threshold > 100)
{
    throw new InvalidOperationException(
        "Threshold must be between 0 and 100.");
}

builder.Services.AddSingleton<ValveService>(sp =>
    new ValveService { Threshold = threshold });

builder.Services.AddSingleton<XmlNotificationStorage>(sp =>
{
    var xmlPath = Path.Combine(AppContext.BaseDirectory, "notifications.xml");
    // XSD sijaitsee Schemas-kansiossa projektin juuressa
    var xsdPath = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory,
        "..", "..", "..", "..", "Schemas", "notifications.xsd"));
    return new XmlNotificationStorage(xmlPath, xsdPath);
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

// The middleware sends notifications to this endpoint.
app.MapPost("/notify", async (HttpContext ctx,
                               ValveService valve,
                               XmlNotificationStorage storage) =>
{
    await NotificationHandler.HandleAsync(ctx, valve, storage);
});

// Status endpoint for testing purposes
app.MapGet("/status", (ValveService valve) =>
    Results.Ok(new { valveOpen = valve.IsOpen, threshold = valve.Threshold }));

app.Run();