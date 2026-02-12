using AITestWorker;
using AITestWorker.Services;

var builder = Host.CreateApplicationBuilder(args);
//builder.Services.AddSingleton<IAIService, OpenAIService>();
builder.Services.AddHttpClient<IAIService, OpenAIService>();

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
