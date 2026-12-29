using System.Reflection;
using DatabaseSOLID;
using ApplicationSOLID.Services;
using middleware.Services;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSingleton<SOLIDDatabase>();
builder.Services.AddSingleton<ISolidDiscoveryService, SolidDiscoveryService>();
builder.Services.AddSingleton<MqttService>();
builder.Services.AddHttpClient<NotificationService>();
builder.Services.AddSingleton<IDataRecordService, DataRecordService>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SOLID Middleware API",
        Version = "v1",
        Description = "Service-Oriented Layer for Interoperable Data (ESTG/IPLeiria - IS 2026/2027)."
    });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

var app = builder.Build();

await app.Services.GetRequiredService<SOLIDDatabase>().InitializeAsync();

app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

app.Run();
// using middleware.Services;
// using middleware.Models;
// var builder = WebApplication.CreateBuilder(args);

// // Add services to the container.
// // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
// builder.Services.AddOpenApi();
// builder.Services.AddControllers();

// builder.Services.AddSingleton<SolidDatabase>();// uma instância por aplicalção mas se fosse scoped seria um por requisição
// builder.Services.AddHttpClient<NotificationService>();
// builder.Services.AddHostedService<ExpirationService>();
// builder.Services.AddSingleton<MqttService>();//uma instância para toda a aplicalção


// var app = builder.Build();


// app.MapControllers();

// // Configure the HTTP request pipeline.
// if (app.Environment.IsDevelopment())
// {
//     app.MapOpenApi();
// }

// app.UseHttpsRedirection();


// app.Run();


