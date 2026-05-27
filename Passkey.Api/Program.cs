var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

//GET test
app.MapGet("/test", () => "GET test successful!");

// app.MapGet("/", () => "Hello World! hello");

app.Run();
